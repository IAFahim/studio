namespace Py.Timeline
{
    public struct ColliderPreset
    {
        public int Shape;
        public Filter Filter;
        public ushort Surface;
        public ushort Solid;
        public ushort Events;
        public ushort Trigger;
        public ushort Ghost;

        public static bool TryCreate(ref World world, int shape, in Filter filter, Material surface, out ColliderPreset value)
        {
            value = default;
            if ((uint)shape >= (uint)world.Shapes.Shapes.Length || (uint)surface.Response > 3) return false;
            if (world.Materials.Length > ushort.MaxValue - 3)
                return TryCreateNearLimit(ref world, shape, filter, surface, out value);
            var response = surface.Response;
            value.Shape = shape;
            value.Filter = filter;
            surface.Response = CollisionResponse.Collide;
            value.Solid = FindOrAdd(ref world, surface);
            surface.Response = CollisionResponse.CollideRaiseEvents;
            value.Events = FindOrAdd(ref world, surface);
            surface.Response = CollisionResponse.RaiseTriggerEvents;
            value.Trigger = FindOrAdd(ref world, surface);
            surface.Response = CollisionResponse.None;
            value.Ghost = FindOrAdd(ref world, surface);
            value.Surface = value.WithResponse(response);
            return true;
        }

        static bool TryCreateNearLimit(ref World world, int shape, in Filter filter, Material surface, out ColliderPreset value)
        {
            value = default;
            const int capacity = ushort.MaxValue + 1;
            int count = world.Materials.Length;
            if (count > capacity) return false;
            int missing = 4, solid = -1, events = -1, trigger = -1, ghost = -1;
            var match = surface;
            for (int i = 0; i < count && missing != 0; i++)
            {
                ref readonly var existing = ref world.Materials[i];
                match.Response = existing.Response;
                if (!existing.Equals(match)) continue;
                switch (existing.Response)
                {
                    case CollisionResponse.Collide when solid < 0: solid = i; missing--; break;
                    case CollisionResponse.CollideRaiseEvents when events < 0: events = i; missing--; break;
                    case CollisionResponse.RaiseTriggerEvents when trigger < 0: trigger = i; missing--; break;
                    case CollisionResponse.None when ghost < 0: ghost = i; missing--; break;
                }
            }
            if (missing > capacity - count) return false;
            var response = surface.Response;
            value.Shape = shape;
            value.Filter = filter;
            surface.Response = CollisionResponse.Collide;
            value.Solid = solid < 0 ? world.AddMaterial(surface) : (ushort)solid;
            surface.Response = CollisionResponse.CollideRaiseEvents;
            value.Events = events < 0 ? world.AddMaterial(surface) : (ushort)events;
            surface.Response = CollisionResponse.RaiseTriggerEvents;
            value.Trigger = trigger < 0 ? world.AddMaterial(surface) : (ushort)trigger;
            surface.Response = CollisionResponse.None;
            value.Ghost = ghost < 0 ? world.AddMaterial(surface) : (ushort)ghost;
            value.Surface = value.WithResponse(response);
            return true;
        }

        static ushort FindOrAdd(ref World world, in Material surface)
        {
            for (int i = 0; i < world.Materials.Length; i++)
                if (world.Materials[i].Equals(surface)) return (ushort)i;
            return world.AddMaterial(surface);
        }

        public readonly ushort WithResponse(CollisionResponse response)
        {
            switch (response)
            {
                case CollisionResponse.Collide: return Solid;
                case CollisionResponse.CollideRaiseEvents: return Events;
                case CollisionResponse.RaiseTriggerEvents: return Trigger;
                case CollisionResponse.None: return Ghost;
                default: return Surface;
            }
        }
    }

    public struct BodyCommands
    {
        public ColliderPreset Original;
        public BodyChannel Active;
        public int CurrentShape;
        float gravity;
        float linear;
        float angular;
        BodyFlags reporting;
        const BodyFlags Reports = BodyFlags.ReportContacts | BodyFlags.ReportTriggers;

        public bool Capture(ref World world, int body)
        {
            if ((uint)body >= (uint)world.BodyCount) return false;
            ref var b = ref world.Bodies[body];
            if (!b.IsAlive || !ColliderPreset.TryCreate(ref world, b.Shape, b.BaseFilter, world.Materials[b.Material], out var original)) return false;
            Original = original;
            Original.Surface = b.Material;
            ref var motion = ref world.MotionRef(body);
            gravity = motion.GravityFactor;
            linear = motion.LinearDamping;
            angular = motion.AngularDamping;
            reporting = b.Flags & Reports;
            CurrentShape = b.Shape;
            Active = 0;
            return true;
        }

        public bool Apply(ref World world, int body, in Options next, in ColliderPreset shape,
            in ColliderPreset surface, in ColliderPreset layers, out bool broadphaseChanged)
        {
            broadphaseChanged = false;
            if ((uint)body >= (uint)world.BodyCount || !world.Bodies[body].IsAlive) return false;
            var set = next.Channels;
            var owned = Active | set;
            if (owned == 0) return true;
            ref var b = ref world.Bodies[body];
            if ((owned & (BodyChannel.Collider | BodyChannel.Response)) != 0)
            {
                int chosen = (set & BodyChannel.Shape) != 0 ? shape.Shape :
                    (owned & BodyChannel.Shape) != 0 ? Original.Shape : b.Shape;
                var filter = (set & BodyChannel.Layers) != 0 ? layers.Filter :
                    (owned & BodyChannel.Layers) != 0 ? Original.Filter : b.BaseFilter;
                var material = b.Material;
                if ((owned & (BodyChannel.Surface | BodyChannel.Response)) != 0)
                {
                    var source = (set & BodyChannel.Surface) != 0 ? surface : Original;
                    material = (set & BodyChannel.Response) != 0 ? source.WithResponse(next.Response) : source.Surface;
                }
                bool geometry = b.Shape != chosen || !b.BaseFilter.Equals(filter);
                if (!world.TrySetCollider(body, chosen, material, filter)) return false;
                if ((owned & (BodyChannel.Surface | BodyChannel.Response)) != 0)
                {
                    var reports = reporting;
                    var response = world.Materials[material].Response;
                    if (response == CollisionResponse.CollideRaiseEvents) reports |= BodyFlags.ReportContacts;
                    if (response == CollisionResponse.RaiseTriggerEvents) reports |= BodyFlags.ReportTriggers;
                    b.Flags = (b.Flags & ~Reports) | reports;
                }
                CurrentShape = chosen;
                broadphaseChanged = geometry;
            }
            if (b.IsDynamic && (b.Flags & BodyFlags.Kinematic) == 0)
            {
                ref var motion = ref world.MotionRef(body);
                bool changed = false;
                if ((owned & BodyChannel.Gravity) != 0)
                {
                    float value = (set & BodyChannel.Gravity) != 0 && float.IsFinite(next.Gravity) ? next.Gravity : gravity;
                    changed = motion.GravityFactor != value;
                    motion.GravityFactor = value;
                }
                if ((owned & BodyChannel.Damping) != 0)
                {
                    float drag = (set & BodyChannel.Damping) != 0 && next.Linear >= 0f && float.IsFinite(next.Linear) ? next.Linear : linear;
                    float spin = (set & BodyChannel.Damping) != 0 && next.Angular >= 0f && float.IsFinite(next.Angular) ? next.Angular : angular;
                    changed |= motion.LinearDamping != drag || motion.AngularDamping != spin;
                    motion.LinearDamping = drag;
                    motion.AngularDamping = spin;
                }
                if (changed) world.Wake(body);
            }
            Active = set;
            return true;
        }
    }
}
