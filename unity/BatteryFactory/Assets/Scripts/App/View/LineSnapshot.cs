// 쉬는 설비의 속. 창의 첫 장면을 한 번 읽어 색별로 합친 메시로 바꾼다. 자리와 크기는 비출 때(LineMirror)와 같다.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BatteryFactory.App
{
    public sealed class LineSnapshot
    {
        // 화면용 값. 설비 한 대에 쓰는 삼각형과 부품의 최대 수.
        public const int MaxTriangles = 40000, MaxParts = 24;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Smoothness = Shader.PropertyToID("_Smoothness"),
            Metallic = Shader.PropertyToID("_Metallic"), BaseMap = Shader.PropertyToID("_BaseMap"), Cull = Shader.PropertyToID("_Cull");

        // 같은 재질과 색끼리 한 메시로 합친다.
        sealed class Skin
        {
            public Material Material;
            public Texture Map;
            public Color Color;
            public float Smooth, Metal;
            public int Order, Triangles;
            public readonly List<Shell> Pieces = new List<Shell>();

            public bool Like(Skin s) => Material == s.Material && Map == s.Map && Order == s.Order;
            public float Far(Skin s) => ((Vector4)(Color-s.Color)).sqrMagnitude +
                .1f*((Smooth-s.Smooth)*(Smooth-s.Smooth)+(Metal-s.Metal)*(Metal-s.Metal));
        }

        // 부품 하나에서 보이는 면만 설비 좌표로 옮긴 것
        sealed class Shell
        {
            public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
            public readonly List<Vector2> Uvs = new List<Vector2>();
            public readonly List<int> Faces = new List<int>();
        }

        struct Piece
        {
            public Skin Skin;
            public Shell Shell;
            public float Size;
            public int Triangles => Shell.Faces.Count/3;
        }

        // 카메라는 돌지 않고 조명 방향도 정해져 있다. 화면에는 카메라를 보는 면만, 그림자에는 빛을 받는 면만 있으면 된다.
        static readonly Vector3 ToCamera = Quaternion.Euler(CameraController.Pitch,CameraController.Yaw,0)*Vector3.back,
            ToSun = Quaternion.Euler(50,-30,0)*Vector3.back;
        // 화면용 값. 이보다 작은 부품은 그림자가 거의 안 보여 그림자를 만들지 않는다.
        const float Small = .45f;
        readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> faces = new List<int>();
        readonly List<Piece> shades = new List<Piece>();
        int[] remap = new int[0];
        Vector3 camera, sun;

        Shell Peel(Mesh mesh, Matrix4x4 m, bool twoSided, Vector3 toward)
        {
            mesh.GetVertices(points);
            mesh.GetNormals(normals);
            mesh.GetUVs(0,uvs);
            if (remap.Length < points.Count) remap = new int[points.Count];
            System.Array.Clear(remap,0,points.Count);
            var turn = m.inverse.transpose;
            bool mirrored = m.determinant < 0;
            var s = new Shell();
            for (int i=0;i<points.Count;i++) points[i] = m.MultiplyPoint3x4(points[i]);
            int Take(int i)
            {
                if (remap[i] > 0) return remap[i]-1;
                s.Points.Add(points[i]);
                s.Normals.Add(normals.Count > 0 ? turn.MultiplyVector(normals[i]).normalized : Vector3.up);
                s.Uvs.Add(uvs.Count > 0 ? uvs[i] : Vector2.zero);
                return (remap[i] = s.Points.Count)-1;
            }
            for (int k=0;k<mesh.subMeshCount;k++)
            {
                mesh.GetTriangles(faces,k);
                for (int i=0;i<faces.Count;i+=3)
                {
                    int a = faces[i], b = faces[i+1], c = faces[i+2];
                    if (mirrored) (b,c) = (c,b);
                    var out3 = Vector3.Cross(points[b]-points[a],points[c]-points[a]);
                    // Vector3의 == 는 작은 부품의 면을 0으로 본다
                    if (out3.x == 0 && out3.y == 0 && out3.z == 0 || !twoSided && Vector3.Dot(out3,toward) <= 0) continue;
                    s.Faces.Add(Take(a));
                    s.Faces.Add(Take(b));
                    s.Faces.Add(Take(c));
                }
            }
            return s;
        }

        readonly FactoryLine line;
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        readonly List<Mesh> meshes = new List<Mesh>();
        WorkpieceSpec spec;
        int next;

        /// <summary>테스트에서 합친 메시를 다시 읽을 때만 쓴다.</summary>
        public bool KeepReadable;
        /// <summary>마지막 설비에서 뺀 부품 중 가장 큰 것의 크기 (설비 좌표).</summary>
        public float Dropped { get; private set; }

        public string Key { get; private set; }
        public bool Ready => spec != null && next >= line.Nodes.Count;

        internal LineSnapshot(FactoryLine line) => this.line = line;

        /// <summary>형식이나 규격이 달라졌을 때만 다시 만들기 시작한다.</summary>
        internal bool Request(string key, WorkpieceSpec w)
        {
            if (Key == key) return false;
            Clear();
            Key = key;
            spec = w;
            return true;
        }

        internal void Clear()
        {
            foreach (var n in line.Nodes) if (n != null) n.SetRest(null);
            foreach (var m in meshes) if (m != null) FactoryLine.Kill(m);
            meshes.Clear();
            spec = null;
            Key = null;
            next = 0;
        }

        /// <summary>설비 한 대의 쉬는 모습을 만든다. 창에 장면이 보이는 동안에는 만들지 않는다.</summary>
        internal void Step(WorkpieceView view, Func<string,VisualParams> look)
        {
            if (spec == null || Ready || view == null || view.Visible) return;
            var node = line.Nodes[next++];
            var steps = ProcessCatalog.Steps(spec.Method);
            int i = steps.FindIndex(s => s.NodeId == node.StepId);
            if (i < 0) return;
            string id = steps[i].Key;
            int stage = DetailCatalog.RestStage(id);
            view.Show(WorkpieceTimeline.At(ProcessCatalog.Keys(spec.Method),i,stage,0),spec,id,DetailCatalog.For(id)[stage].Tag,0,look(steps[i].EngineId),0);
            var group = view.ShownGroup;
            var fit = LineMirror.Fit(node,id,spec);
            var move = Matrix4x4.TRS(fit.Position,fit.Rotation,Vector3.one*fit.Scale)*group.worldToLocalMatrix;
            camera = node.transform.InverseTransformDirection(ToCamera);
            sun = node.transform.InverseTransformDirection(ToSun);
            var pieces = new List<Piece>();
            shades.Clear();
            Read(group,move,pieces);
            node.SetRest(Join(node,Trim(pieces)));
        }

        void Read(Transform t, Matrix4x4 move, List<Piece> pieces)
        {
            if (LineMirror.IsBackgroundPart(t)) return;
            if (t.TryGetComponent<MeshRenderer>(out var r) && r.enabled && t.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh != null)
            {
                r.GetPropertyBlock(block);
                var mat = r.sharedMaterial;
                var mesh = f.sharedMesh;
                var m = move*t.localToWorldMatrix;
                var e = mesh.bounds.size;
                float size = Mathf.Max(m.MultiplyVector(new Vector3(e.x,0,0)).magnitude,
                    Mathf.Max(m.MultiplyVector(new Vector3(0,e.y,0)).magnitude,m.MultiplyVector(new Vector3(0,0,e.z)).magnitude));
                var skin = new Skin
                {
                    Material = mat, Order = r.sortingOrder, Map = block.GetTexture(BaseMap),
                    Color = block.HasColor(BaseColor) ? block.GetColor(BaseColor) : mat.GetColor(BaseColor),
                    Smooth = block.HasFloat(Smoothness) ? block.GetFloat(Smoothness) : mat.GetFloat(Smoothness),
                    Metal = block.HasFloat(Metallic) ? block.GetFloat(Metallic) : mat.GetFloat(Metallic)
                };
                if (skin.Color.a > .001f)
                {
                    bool twoSided = mat.GetFloat(Cull) < 1;
                    var shell = Peel(mesh,m,twoSided,camera);
                    if (shell.Faces.Count > 0) pieces.Add(new Piece { Skin = skin, Size = size, Shell = shell });
                    if (r.shadowCastingMode != ShadowCastingMode.Off && size > Small)
                        shades.Add(new Piece { Size = size, Shell = Peel(mesh,m,twoSided,sun) });
                }
            }
            for (int i=0;i<t.childCount;i++)
                if (t.GetChild(i).gameObject.activeSelf) Read(t.GetChild(i),move,pieces);
        }

        // 볼트처럼 작은 부품부터 빼서 삼각형 수를 맞추고, 비슷한 색을 합쳐 부품 수를 맞춘다.
        List<Skin> Trim(List<Piece> pieces)
        {
            int total = 0;
            foreach (var p in pieces) total += p.Triangles;
            foreach (var p in shades) total += p.Triangles;
            // 넘치면 작은 부품의 그림자부터 뺀다.
            shades.Sort((a,b) => b.Size.CompareTo(a.Size));
            while (total > MaxTriangles && shades.Count > 0)
            {
                total -= shades[shades.Count-1].Triangles;
                shades.RemoveAt(shades.Count-1);
            }
            pieces.Sort((a,b) => a.Size.CompareTo(b.Size));
            int from = 0;
            while (total > MaxTriangles) total -= pieces[from++].Triangles;
            Dropped = from > 0 ? pieces[from-1].Size : 0;
            var skins = new List<Skin>();
            for (int i=from;i<pieces.Count;i++)
            {
                var p = pieces[i];
                var s = skins.Find(x => x.Like(p.Skin) && x.Far(p.Skin) < .0004f);
                if (s == null) skins.Add(s = p.Skin.Pieces.Count == 0 ? p.Skin : Copy(p.Skin));
                s.Pieces.Add(p.Shell);
                s.Triangles += p.Triangles;
            }
            // 한 자리는 그림자가 쓴다.
            while (skins.Count > MaxParts-1)
            {
                int a = -1, b = -1;
                float best = float.MaxValue;
                for (int i=0;i<skins.Count;i++)
                    for (int j=0;j<i;j++)
                        if (skins[i].Like(skins[j]) && skins[i].Far(skins[j]) < best) { best = skins[i].Far(skins[j]); a = i; b = j; }
                if (a < 0) break;
                if (skins[a].Triangles > skins[b].Triangles) (a,b) = (b,a);
                skins[b].Pieces.AddRange(skins[a].Pieces);
                skins[b].Triangles += skins[a].Triangles;
                skins.RemoveAt(a);
            }
            return skins;
        }

        static Skin Copy(Skin s) => new Skin { Material = s.Material, Map = s.Map, Color = s.Color, Smooth = s.Smooth,
            Metal = s.Metal, Order = s.Order };

        MeshRenderer Add(Transform root, List<Shell> shells, Material material, bool uv)
        {
            var mesh = new Mesh { name = "rest", indexFormat = IndexFormat.UInt32 };
            points.Clear();
            normals.Clear();
            uvs.Clear();
            faces.Clear();
            foreach (var p in shells)
            {
                int from = points.Count;
                points.AddRange(p.Points);
                normals.AddRange(p.Normals);
                uvs.AddRange(p.Uvs);
                foreach (int f in p.Faces) faces.Add(from+f);
            }
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            if (uv) mesh.SetUVs(0,uvs);
            mesh.SetTriangles(faces,0);
            mesh.UploadMeshData(!KeepReadable);
            meshes.Add(mesh);
            var go = new GameObject("rest");
            go.transform.SetParent(root,false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            return r;
        }

        Transform Join(EquipmentNode node, List<Skin> skins)
        {
            var root = new GameObject("쉬는 모습").transform;
            root.SetParent(node.transform,false);
            foreach (var s in skins)
            {
                var r = Add(root,s.Pieces,s.Material,s.Map != null);
                r.sortingOrder = s.Order;
                r.shadowCastingMode = ShadowCastingMode.Off;
                block.Clear();
                block.SetFloat(Smoothness,s.Smooth);
                block.SetFloat(Metallic,s.Metal);
                if (s.Map != null) block.SetTexture(BaseMap,s.Map);
                r.SetPropertyBlock(block);
                node.Register(r,s.Color);
            }
            if (shades.Count > 0)
                Add(root,shades.ConvertAll(p => p.Shell),WorkpieceView.Solid,false).shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            return root;
        }
    }
}
