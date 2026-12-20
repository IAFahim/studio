using System;
using System.Collections.Generic;
using SA;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace Studio.AnimationLab
{
    public sealed class CrowdView : IDisposable
    {
        struct Vertex
        {
            public Vector3 Position;
            public uint Bones;
            public Vector3 Normal;
            public uint Weights;

            static uint Octets(int a, int b, int c, int d) => (uint)(a | b << 8 | c << 16 | d << 24);
            static int Weight(float value) => Mathf.Clamp(Mathf.RoundToInt(value * 255), 0, 255);

            public Vertex(Vector3 point, Vector3 normal, BoneWeight skin)
            {
                Position = point;
                Normal = normal;
                Bones = Octets(skin.boneIndex0, skin.boneIndex1, skin.boneIndex2, skin.boneIndex3);
                Weights = Octets(Weight(skin.weight0), Weight(skin.weight1), Weight(skin.weight2), Weight(skin.weight3));
            }
        }

        sealed class Batch : IDisposable
        {
            public readonly Mesh Geometry;
            public readonly List<Vector4> Actors = new List<Vector4>();
            public readonly Material Material;
            public GraphicsBuffer Source;
            public GraphicsBuffer Surface;
            public GraphicsBuffer Addresses;
            public int PoseCount { get; private set; }
            GraphicsBuffer positions;
            GraphicsBuffer animated;
            public bool HasFrames;
            int[] remap = Array.Empty<int>();
            int[] poses = Array.Empty<int>();
            uint[] bases = Array.Empty<uint>();

            public Batch(Mesh geometry, Material template)
            {
                Geometry = geometry;
                Material = new Material(template) { enableInstancing = true };
            }

            public void Clear()
            {
                Actors.Clear();
                PoseCount = 0;
            }

            public void Upload(int count, AnimationStageSettings settings, bool skin, bool atlas, bool cached)
            {
                if (Actors.Count == 0 && !atlas) return;
                if (skin)
                {
                    if (!cached && remap.Length < count)
                    {
                        remap = new int[count];
                        poses = new int[count];
                        bases = new uint[count];
                    }
                    if (cached) PoseCount = count;
                    else if (atlas)
                    {
                        PoseCount = count;
                        for (int i = 0; i < count; i++) poses[i] = i;
                    }
                    else
                    {
                        Array.Fill(remap, -1, 0, count);
                        for (int i = 0; i < Actors.Count; i++)
                        {
                            var actor = Actors[i];
                            int source = (int)actor.w;
                            if (remap[source] == -1)
                            {
                                poses[PoseCount] = source;
                                remap[source] = PoseCount++;
                            }
                            actor.w = remap[source];
                            Actors[i] = actor;
                        }
                    }
                    if (Source == null)
                    {
                        var points = Geometry.vertices;
                        var normals = Geometry.normals;
                        var weights = Geometry.boneWeights;
                        using var data = new NativeArray<Vertex>(points.Length, Allocator.Temp);
                        var write = data.AsSpan();
                        for (int i = 0; i < points.Length; i++)
                            write[i] = new Vertex(points[i], normals[i], weights[i]);
                        Source = new GraphicsBuffer(GraphicsBuffer.Target.Structured, points.Length, 32);
                        Source.SetData(data);
                    }
                    if (!cached)
                    {
                        HasFrames = false;
                        Resize(ref Addresses, PoseCount, 4);
                    }
                    Resize(ref Surface, PoseCount * Geometry.vertexCount, 8);
                    Material.SetBuffer("_Surface", Surface);
                    Material.SetInt("_Stride", Geometry.vertexCount);
                }
                Resize(ref positions, Mathf.Max(1, Actors.Count), 16);
                if (Actors.Count > 0) positions.SetData(Actors);
                if (cached && Actors.Count > 0)
                    Resize(ref animated, Actors.Count, 16);
                Material.SetBuffer("_Placement", cached && Actors.Count > 0 ? animated : positions);
                Material.SetInteger("_Interpolate", cached ? 1 : 0);
                Material.SetColor("_NearTint", settings.Near);
                Material.SetColor("_FarTint", settings.Far);
                Material.SetColor("_Trim", settings.Accent);
            }

            public void Animate(CommandBuffer commands, ComputeShader shader, int animate)
            {
                if (Actors.Count == 0) return;
                commands.SetComputeIntParam(shader, "_Visible", Actors.Count);
                commands.SetComputeBufferParam(shader, animate, "_Actors", positions);
                commands.SetComputeBufferParam(shader, animate, "_Animated", animated);
                commands.DispatchCompute(shader, animate, (Actors.Count + 63) / 64, 1, 1);
            }

            public void UpdateAddresses(NativeArray<uint> palette)
            {
                for (int i = 0; i < PoseCount; i++) bases[i] = palette[poses[i]];
                Addresses.SetData(bases, 0, 0, PoseCount);
            }

            public void Dispose()
            {
                Source?.Dispose();
                Surface?.Dispose();
                Addresses?.Dispose();
                positions?.Dispose();
                animated?.Dispose();
                UnityEngine.Object.Destroy(Material);
            }
        }

        readonly World world;
        readonly CrowdCast cast;
        readonly AnimationStageSettings settings;
        readonly Camera camera;
        readonly Batch[] geometry;
        readonly Batch distant;
        readonly ComputeShader deform;
        readonly int kernel;
        readonly int localKernel = -1;
        readonly int animate;
        ClipFrames cache;
        double clock;
        readonly CommandBuffer commands;
        RenderTexture atlas;
        Bounds bounds;
        Vector4 sheet;
        Vector4 view;
        bool prepared;
        uint version;
        int frame;

        public int IndependentLimit { get; }
        public int Visible { get; private set; }
        public int Distant => distant.Actors.Count;
        public int LivePoses => cast.Count;
        public int CachedFrames => cache?.Length ?? 0;
        public float PlaybackTime => (float)clock;
        public int DrawVertices { get; private set; }
        public int SkinnedVertices { get; private set; }
        public bool Shadows { get; set; } = true;
        public bool Ready => prepared;
        public int Frame => frame;

        public CrowdView(World world, CrowdCast cast, AnimationStageSettings settings, Camera camera)
        {
            this.world = world;
            this.cast = cast;
            this.settings = settings;
            this.camera = camera;
            int cap = Application.isMobilePlatform || Application.platform == RuntimePlatform.WebGLPlayer
                ? settings.IndependentLimit : settings.DesktopIndependentLimit;
            long stride = 64L * Math.Max(1, cast.MatrixCount);
            long maxActors = SystemInfo.maxGraphicsBufferSize / stride;
            long memory = SystemInfo.graphicsMemorySize * 1024L * 1024L;
            long budget = memory > 0 ? memory / 4 / (stride * 3 + 4096) : settings.IndependentLimit;
            IndependentLimit = (int)Math.Max(0, Math.Min(cap, Math.Min(budget, maxActors - 1)));
            geometry = new Batch[settings.Geometry.Length + 1];
            geometry[0] = new Batch(settings.FullGeometry ? settings.FullGeometry : settings.Geometry[0], settings.Crowd);
            for (int i = 0; i < settings.Geometry.Length; i++)
                geometry[i + 1] = new Batch(settings.Geometry[i], settings.Crowd);
            distant = new Batch(settings.Quad, settings.Impostors);
            deform = settings.Deform;
            kernel = deform.FindKernel("Deform");
            if (cast.SkinBones <= 128 && deform.HasKernel("DeformLocal"))
            {
                int local = deform.FindKernel("DeformLocal");
                if (deform.IsSupported(local)) localKernel = local;
            }
            animate = deform.FindKernel("Animate");
            commands = new CommandBuffer { name = "SA stage poses" };
            RenderPipelineManager.beginCameraRendering += Prepare;
        }

        public static int Columns(int count, float aspect) =>
            Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(count * Mathf.Clamp(aspect * 0.78f, 0.6f, 2.8f))));

        public static Vector3 Position(int index, int columns, float spacing)
        {
            var x = index % columns - (columns - 1) * 0.5f;
            return new Vector3(x * spacing, 0, -(index / columns + 2f) * spacing);
        }

        int DetailLevel(int count)
        {
            int level = 0;
            while (level < geometry.Length - 1 && (long)geometry[level].Geometry.vertexCount * count > settings.HighDetailVertices)
                level++;
            return level;
        }

        public bool HasHigherDetail(int count) => DetailLevel(count) < geometry.Length - 1;

        public void Layout(int count, CrowdPlayback mode, bool allGeometry, bool highDetail = false)
        {
            bool independent = mode is CrowdPlayback.Burst or CrowdPlayback.Individual;
            bool cached = mode == CrowdPlayback.Cached;
            if (count < 0 || independent && count > IndependentLimit)
                throw new ArgumentOutOfRangeException(nameof(count));
            prepared = false;
            cache = null;
            Visible = 0;
            DrawVertices = 0;
            SkinnedVertices = 0;
            foreach (var batch in geometry) batch.Clear();
            distant.Clear();
            var columns = Columns(count, camera.aspect);
            int detail = highDetail ? DetailLevel(count) : geometry.Length - 1;
            var pitch = camera.transform.eulerAngles.x * Mathf.Deg2Rad;
            var scale = settings.ActorHeight * camera.pixelHeight * 0.5f / Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f);
            var matrix = camera.projectionMatrix * camera.worldToCameraMatrix;
            var poses = independent ? count : Mathf.Min(count, settings.SharedPoses);
            var extent = new Vector3(1, settings.ActorHeight * .6f, 1);
            var planes = GeometryUtility.CalculateFrustumPlanes(matrix);
            for (int i = 0; i < count; i++)
            {
                var position = Position(i, columns, settings.Spacing);
                var box = new Bounds(position + Vector3.up * extent.y, extent * 2f);
                if (!GeometryUtility.TestPlanesAABB(planes, box)) continue;
                if (Visible == 0) bounds = box;
                else bounds.Encapsulate(box);
                var depth = Vector3.Dot(box.center - camera.transform.position, camera.transform.forward);
                var height = scale / Mathf.Max(depth, camera.nearClipPlane);
                var index = 1;
                while (index < geometry.Length - 1 && height < settings.MinimumHeights[index - 1]) index++;
                if (highDetail) index = Mathf.Min(detail, index);
                bool useAtlas = !allGeometry && !highDetail && !independent && height < settings.AtlasHeight;
                var batch = useAtlas ? distant : geometry[index];
                var wave = (position.x + position.z) / Mathf.Max(settings.WaveLength, .1f);
                int pose = cached ? i : independent ? Visible : Mathf.FloorToInt(Mathf.Repeat(wave + i * .017f, 1f) * poses) % poses;
                batch.Actors.Add(new Vector4(position.x, position.y, position.z, pose));
                Visible++;
            }
            if (independent) poses = Mathf.Min(Visible, poses);
            if (Visible == 0) poses = 0;
            cast.Resize(cached ? 0 : poses, mode == CrowdPlayback.Burst);
            if (Visible == 0) return;
            if (cached)
            {
                cache = cast.Frames;
                poses = cache.Length;
            }
            if (Distant > 0)
            {
                int side = Mathf.CeilToInt(Mathf.Sqrt(poses));
                sheet = new Vector4(side, side, 1f / side, 1f / side);
                view = new Vector4(Mathf.Cos(pitch), -Mathf.Sin(pitch), 1f / (settings.ActorHeight * 1.42f), settings.ActorHeight * .5f);
                int resolution = side * 64;
                if (atlas == null || atlas.width != resolution)
                {
                    ReleaseAtlas();
                    atlas = new RenderTexture(resolution, resolution, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
                    {
                        name = "SA live crowd poses", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp,
                        useMipMap = true, autoGenerateMips = false
                    };
                    atlas.Create();
                }
                distant.Actors.Reverse();
                distant.Upload(poses, settings, false, false, cached);
                distant.Material.SetTexture("_Poses", atlas);
                distant.Material.SetVector("_Sheet", sheet);
                distant.Material.SetVector("_View", view);
                DrawVertices += Distant * distant.Geometry.vertexCount;
            }
            for (int i = 0; i < geometry.Length; i++)
            {
                var batch = geometry[i];
                bool paintSheet = Distant > 0 && i == geometry.Length - 2;
                if (batch.Actors.Count == 0 && !paintSheet) continue;
                int actual = batch.Actors.Count;
                batch.Upload(poses, settings, true, paintSheet, cached);
                if (paintSheet)
                {
                    batch.Material.SetVector("_Sheet", sheet);
                    batch.Material.SetVector("_View", view);
                }
                DrawVertices += actual * batch.Geometry.vertexCount;
                if (!cached) SkinnedVertices += batch.PoseCount * batch.Geometry.vertexCount;
            }
        }

        static void Resize(ref GraphicsBuffer buffer, int count, int stride)
        {
            if (buffer != null && buffer.count >= count) return;
            buffer?.Dispose();
            buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, count, stride);
        }

        void Prepare(ScriptableRenderContext context, Camera current)
        {
            if (current != camera || Visible == 0 || !world.IsCreated || !world.EntityManager.Exists(cast.Group)) return;
            commands.Clear();
            if (cache != null)
            {
                var sequence = cast.Sequence;
                if (!prepared)
                {
                    Skin(cache.Palette, cache.Addresses);
                    DrawSheet(cache.Length);
                }
                commands.SetComputeVectorArrayParam(deform, "_Tracks", cache.Tracks);
                commands.SetComputeVectorParam(deform, "_TimeParams", new Vector4(PlaybackTime, settings.SpeedSpread, sequence.Dance ? 1 : 0, 0));
                foreach (var batch in geometry) batch.Animate(commands, deform, animate);
                distant.Animate(commands, deform, animate);
            }
            else
            {
                var palette = world.GetExistingSystemManaged<SkinningSystem>()?.SkinMatrixBuffer;
                if (palette == null || !palette.IsValid()) return;
                var bases = world.EntityManager.GetBuffer<CrowdAddress>(cast.Group, true).AsNativeArray().Reinterpret<uint>();
                if (cast.Count == 0 || bases.Length != cast.Count || bases[0] == 0) return;
                var layout = world.EntityManager.GetComponentData<CrowdLayout>(cast.Group);
                if (version != layout.Version || !prepared)
                {
                    foreach (var batch in geometry)
                        if (batch.PoseCount > 0) batch.UpdateAddresses(bases);
                    version = layout.Version;
                }
                Skin(palette, null);
                DrawSheet(cast.Count);
            }
            Graphics.ExecuteCommandBuffer(commands);
            prepared = true;
            frame++;
        }

        void Skin(GraphicsBuffer palette, GraphicsBuffer addresses)
        {
            commands.SetComputeIntParam(deform, "_BoneCount", cast.SkinBones);
            commands.SetComputeVectorParam(deform, "_Key", settings.KeyLight.normalized);
            foreach (var batch in geometry)
            {
                if (batch.PoseCount == 0 || cache != null && batch.HasFrames) continue;
                int vertices = batch.Geometry.vertexCount;
                bool local = localKernel >= 0 && vertices >= 512;
                int deformKernel = local ? localKernel : kernel;
                int width = local ? 512 : 64;
                commands.SetComputeIntParam(deform, "_Stride", vertices);
                commands.SetComputeBufferParam(deform, deformKernel, "_Palette", palette);
                commands.SetComputeBufferParam(deform, deformKernel, "_Address", addresses ?? batch.Addresses);
                commands.SetComputeBufferParam(deform, deformKernel, "_Source", batch.Source);
                commands.SetComputeBufferParam(deform, deformKernel, "_Surface", batch.Surface);
                commands.DispatchCompute(deform, deformKernel, (vertices + width - 1) / width, batch.PoseCount, 1);
                batch.HasFrames = cache != null;
            }
        }

        void DrawSheet(int count)
        {
            if (Distant == 0) return;
            var batch = geometry[geometry.Length - 2];
            commands.SetRenderTarget(atlas);
            commands.ClearRenderTarget(true, true, Color.clear);
            commands.DrawMeshInstancedProcedural(batch.Geometry, 0, batch.Material, 2, count);
            commands.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
            commands.GenerateMips(atlas);
        }

        public void Draw(float deltaTime, float speed)
        {
            if (cache != null) clock += deltaTime * speed;
            if (!prepared || Visible == 0) return;
            foreach (var batch in geometry)
                if (batch.Actors.Count != 0)
                    Draw(batch, Shadows ? ShadowCastingMode.On : ShadowCastingMode.Off);
            if (Distant > 0) Draw(distant, ShadowCastingMode.Off);
        }

        void Draw(Batch batch, ShadowCastingMode shadows)
        {
            var draw = new RenderParams(batch.Material)
            {
                camera = Application.isEditor || camera.targetTexture != null ? null : camera,
                worldBounds = bounds, shadowCastingMode = shadows
            };
            Graphics.RenderMeshPrimitives(draw, batch.Geometry, 0, batch.Actors.Count);
        }

        void ReleaseAtlas()
        {
            if (!atlas) return;
            atlas.Release();
            UnityEngine.Object.Destroy(atlas);
            atlas = null;
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= Prepare;
            commands.Dispose();
            foreach (var batch in geometry) batch.Dispose();
            distant.Dispose();
            ReleaseAtlas();
        }
    }
}
