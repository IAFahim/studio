using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Studio.PyDemo
{
    sealed class StampedePark
    {
        readonly StudioStampedeSettings style;
        readonly Transform root, van, bench;
        readonly List<Object> assets = new List<Object>();
        readonly MaterialPropertyBlock paint = new MaterialPropertyBlock();
        readonly Matrix4x4[] poses = new Matrix4x4[500];
        readonly Mesh coat, details, shade;
        readonly Material[] colors;
        readonly Material dark, shadow;

        public StampedePark(Transform parent, StudioStampedeSettings settings)
        {
            style = settings;
            root = Group(parent, "Sundae Common");
            var timber = new Color(0.59f, 0.27f, 0.13f);
            Box(root, 0,-0.55f,-40, 440,1,440, style.Grass);
            Box(root, 0,-0.05f,10, 26,0.1f,100, style.Path);
            Box(root, 0,-0.05f,3, 180,0.1f,10, style.Path);
            for (int i = 0; i < StampedeRun.Steps; i++)
            {
                float h = (i + 1) * style.Park.Rise;
                Box(root, 0,h/2,StampedeRun.StairLine + i + 18, 18,h,36, i % 2 == 0 ? Color.white : style.Path);
            }
            Box(root, 14,1,16, 0.6f,2,14, style.Mint);
            Box(root, 14,2,16, 0.8f,0.2f,14, Color.white);
            for (int end = -1; end <= 1; end += 2)
            {
                var log = Part(root, PrimitiveType.Cylinder, -7,0.55f,StampedeRun.LogLine, 1.1f,3,1.1f,timber);
                log.localRotation = Quaternion.Euler(0,0,90);
                var ring = Part(root, PrimitiveType.Cylinder, -7 + end * 3,0.55f,StampedeRun.LogLine, 0.87f,0.03f,0.87f,style.Path);
                ring.localRotation = log.localRotation;
                for (int i = 0; i < 14; i++)
                {
                    float x = end * (20 + i * 7);
                    float z = 21 + i % 3 * 6;
                    Box(root,x,2,z,1,4,1,timber);
                    Scoop(root,x,5,z,6 + i % 3, i % 4 == 1 ? style.Berry : style.Mint);
                    Scoop(root,x + 1,7,z,4,i % 4 == 1 ? style.Lemon : style.Grass);
                    Box(root,end * 17,0.02f,-25 + 6*i,0.6f,0.04f,3, Color.white);
                }
            }
            bench = Group(root, "Loose bench");
            Box(bench,0,0,0,3.6f,0.2f,1.1f,timber);
            Box(bench,0,0.4f,-0.45f,3.6f,0.32f,0.18f,style.Berry);
            for (int side = -1; side <= 1; side += 2)
                Box(bench,side * 1.45f,-0.3f,0,0.18f,0.5f,1,style.Ink);

            van = Group(root, "Cherry on Wheels");
            Box(van,0,1,0,4,1.65f,7,style.Berry);
            Box(van,0,2.5f,0,4,1.8f,6.9f,Color.white);
            Box(van,0,2.5f,3.48f,3.6f,1.35f,0.08f,style.Ink);
            Box(van,0,0.55f,3.6f,4.2f,0.3f,0.35f,style.Mint);
            Box(van,0,3.45f,0,4.25f,0.25f,7.2f,style.Mint);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(van,side*2,2.5f,0,0.1f,1.35f,6,style.Ink);
                Box(van,side*2,2.5f,1,0.15f,1.4f,0.24f,Color.white);
                for (int i = 0; i < 7; i++)
                    Box(van,side*2.25f,3.1f,-2.6f+i*0.55f,1,0.45f,0.55f,i%2==0 ? style.Berry : Color.white);
                Scoop(van,side*1.4f,1.25f,3.5f,0.55f,style.Lemon);
                foreach (int axle in new[] { -2, 2 })
                {
                    Scoop(van,side*2,0.7f,axle,1.45f,style.Ink);
                    Scoop(van,side*2.47f,0.7f,axle,0.75f,Color.white);
                }
            }
            for (int i = 0; i < 6; i++)
                Box(van,0,3.6f+i*0.28f,0,0.6f+i*0.34f,0.3f,0.6f+i*0.34f,style.Path);
            Scoop(van,0,5.9f,0,3,style.Berry);
            Scoop(van,-0.5f,6.9f,0,2.2f,Color.white);
            Scoop(van,-0.7f,8,0,0.95f,style.Berry);

            colors = new[] { Tint(style.Mint), Tint(style.Lemon), Tint(style.Berry), Tint(style.Sky) };
            dark = Tint(style.Ink);
            shadow = Tint(style.Grass * 0.58f);
            var sample = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var cube = sample.GetComponent<MeshFilter>().sharedMesh;
            sample.SetActive(false);
            Object.Destroy(sample);
            coat = Combine(cube, Piece(0,1,0,0.82f,1.29f,0.78f), Piece(0,1.7f,-0.1f,0.26f,0.32f,0.26f),
                Piece(-0.47f,0.92f,0,0.16f,0.43f,0.3f),Piece(0.47f,0.92f,0,0.16f,0.43f,0.3f));
            details = Combine(cube, Piece(-0.17f,1.24f,0.4f,0.1f,0.23f,0.07f), Piece(0.17f,1.24f,0.4f,0.1f,0.23f,0.07f),
                Piece(-0.21f,0.2f,0.08f,0.26f,0.4f,0.38f),Piece(0.21f,0.2f,-0.08f,0.26f,0.4f,0.38f));
            shade = Combine(cube, Piece(0,0,0,0.92f,0.012f,0.72f));
        }

        static CombineInstance Piece(float x,float y,float z,float w,float h,float d) =>
            new CombineInstance { transform = Matrix4x4.TRS(new Vector3(x,y,z),Quaternion.identity,new Vector3(w,h,d)) };

        Mesh Combine(Mesh cube, params CombineInstance[] parts)
        {
            for (int i = 0; i < parts.Length; i++) parts[i].mesh = cube;
            var mesh = new Mesh { name = "Pip batch" };
            mesh.CombineMeshes(parts);
            assets.Add(mesh);
            return mesh;
        }

        Material Tint(Color color)
        {
            var material = new Material(style.Paint) { color = color, enableInstancing = true };
            assets.Add(material);
            return material;
        }

        static Transform Group(Transform parent, string title)
        {
            var child = new GameObject(title).transform;
            child.SetParent(parent, false);
            return child;
        }

        Transform Part(Transform parent, PrimitiveType shape, float x,float y,float z,float w,float h,float d,Color color)
        {
            var item = GameObject.CreatePrimitive(shape);
            Object.Destroy(item.GetComponent<Collider>());
            item.transform.SetParent(parent,false);
            item.transform.localPosition = new Vector3(x,y,z);
            item.transform.localScale = new Vector3(w,h,d);
            var renderer = item.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = style.Paint;
            paint.SetColor("_BaseColor",color);
            paint.SetColor("_Color",color);
            renderer.SetPropertyBlock(paint);
            return item.transform;
        }

        void Box(Transform parent,float x,float y,float z,float w,float h,float d,Color color) =>
            Part(parent,PrimitiveType.Cube,x,y,z,w,h,d,color);

        void Scoop(Transform parent,float x,float y,float z,float size,Color color) =>
            Part(parent,PrimitiveType.Sphere,x,y,z,size,size,size,color);

        public void Draw(StampedeRun run, Vector3 target, Camera camera)
        {
            van.position = target;
            var pose = run.Bench;
            bench.SetPositionAndRotation(new Vector3(pose.pos.x,pose.pos.y,pose.pos.z),
                new Quaternion(pose.rot.x,pose.rot.y,pose.rot.z,pose.rot.w));
            if (!SystemInfo.supportsInstancing) return;
            for (int group = 0; group < colors.Length; group++)
            {
                int count = 0;
                for (int i = group; i < run.Count; i += colors.Length)
                {
                    var state = run.Fan(i);
                    var p = state.Pose.pos;
                    var v = state.Velocity;
                    float lean = Mathf.Sin(run.Tick * 0.35f + i) * Mathf.Min(9, Mathf.Abs(v.z) + Mathf.Abs(v.x));
                    var turn = Quaternion.Euler(lean,Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg,lean);
                    poses[count++] = Matrix4x4.TRS(new Vector3(p.x,p.y,p.z),turn,Vector3.one);
                    if (count == poses.Length || i + colors.Length >= run.Count)
                    {
                        Batch(camera,coat,colors[group],count);
                        Batch(camera,details,dark,count);
                        for (int k = 0; k < count; k++)
                        {
                            var point = poses[k].GetColumn(3);
                            point.y = Mathf.Min(point.y,0.015f);
                            poses[k] = Matrix4x4.Translate(point);
                        }
                        Batch(camera,shade,shadow,count);
                        count = 0;
                    }
                }
            }
        }

        void Batch(Camera camera, Mesh mesh, Material material, int count)
        {
            var draw = new RenderParams(material) { camera = camera, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
            Graphics.RenderMeshInstanced(draw,mesh,0,poses,count);
        }

        public void Dispose()
        {
            if (root) Object.Destroy(root.gameObject);
            foreach (var asset in assets) Object.Destroy(asset);
        }
    }
}
