// 창의 무대는 그대로 두고 같은 부품을 설비 좌표로 한 번 더 그린다.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BatteryFactory.App
{
    public sealed class LineMirror
    {
        // 화면용 값. 윗뒤판도 뒤판과 함께 움직인다. 도구용 기둥과 레일은 남긴다.
        static bool Frame(string name) => name == "cyf_station" || name == "cyf_wind" ||
            name == "cyf_bead" || name == "cyf_pzbase" || name == "cyf_header";

        static bool FloorBar(Transform t) => t.name == "bar" && t.parent != null &&
            (t.parent.name == "roundBase" || t.parent.name == "cellBase");
        const float FloorWidth = 10f;

        internal static bool IsBackgroundPart(Transform t) => Frame(t.name) || (FloorBar(t) && t.localScale.x > FloorWidth);

        public static bool IsBackground(Transform t)
        {
            for (; t != null; t = t.parent) if (IsBackgroundPart(t)) return true;
            return false;
        }

        // 화면용 값. 모든 단계에서 차지하는 범위의 왼쪽, 오른쪽, 바닥, 위, 앞, 뒤.
        // 덮개가 앞으로 열려도 작업대는 움직이지 않는다.
        public readonly struct Placement
        {
            public readonly Vector3 Position, Focus;
            public readonly Quaternion Rotation;
            public readonly float Scale;

            internal Placement(Bounds room, Bounds scene, bool side, bool door, float rack)
            {
                Rotation = Quaternion.Euler(0,side ? 90 : 0,0);
                float width = side ? scene.size.z : scene.size.x;
                float depth = side ? scene.size.x : scene.size.z;
                Scale = Mathf.Min(room.size.x/width, room.size.y/scene.size.y);
                // 문이 앞으로 열리거나 트레이가 앞에서 들어오는 장면만 작업대 앞으로 나올 수 있다.
                // 앞으로 나온 트레이와 문을 뺀 선반 자체는 작업대 안에 들어간다.
                if (!door) Scale = Mathf.Min(Scale, room.size.z/depth);
                else if (rack > 0) Scale = Mathf.Min(Scale, room.size.z/rack);
                Focus = new Vector3(room.center.x,room.min.y+scene.extents.y*Scale,
                    Mathf.Min(room.center.z,room.max.z-depth*Scale*.5f));
                Position = Focus - Rotation*(scene.center*Scale);
                // 앞으로 나온 문과 트레이는 빼고 작업대 가운데를 본다.
                if (door) Focus.z = room.center.z;
            }
        }

        public static Placement Fit(EquipmentNode node, string stepId, WorkpieceSpec w)
        {
            Placement Box(float left,float right,float floor,float top,float front,float back,bool side=false,bool door=false,float rack=0)
            {
                var b = new Bounds();
                b.SetMinMax(new Vector3(left,floor,front),new Vector3(right,top,back));
                return new Placement(node.Interior,b,side,door,rack);
            }

            // 화면용 값. 캔 회전판은 여섯 자리, 보관실은 세 자리 또는 다섯 자리다.
            float r = w.DiaMm * WorkpieceView.CanScale(w) * .5f;
            float rack = Mathf.Max(2.7f*r,.64f)*(w.Tabless ? 1 : 2)+r+.55f;
            // 셀이 앞 받침대에서 선반으로 들어오는 자리까지.
            float dockCan = -1.62f-2*r-.23f, warmCan = 2*r+.62f;
            const float deck = -.85f;
            switch (stepId)
            {
                case "cathode.mixing":
                case "anode.mixing": return Box(-1.96f,3.12f,0,3.56f,-1.14f,1.85f);
                case "cathode.coating":
                case "anode.coating": return Box(-3.38f,3.38f,0,2.94f,-1.18f,1.46f);
                case "cathode.press":
                case "anode.press": return Box(-3.36f,2.84f,0,3.02f,-1.42f,1.45f);
                case "cathode.slit":
                case "anode.slit": return Box(-3.33f,3.16f,0,3.02f,-1.42f,1.45f);
                case "cyl_tab":
                case "cyl_notch": return Box(-2.14f,2.14f,-.42f,1.67f,-1.17f,1.45f);
                case "cyl_wind": return Box(-2.40f,2.02f,0,2.70f,-1.16f,1.05f);
                case "cyl_move": return Box(-2.43f,2.49f,-.40f,2.61f,-.60f,.61f);
                case "cyl_disc": return Box(-2.43f,2.49f,-1.02f,2.61f,-.61f,1.46f);
                case "cyl_insert":
                    float wheel = (3*r+.26f)*Mathf.Sqrt(2);
                    float span = Mathf.Max(1.94f,wheel);
                    return Box(-span,span,-.39f,4.06f,2*r+.17f-wheel,Mathf.Max(1.91f,2*r+.17f+wheel));
                case "cyl_bottom": return Box(-1.45f,1.45f,-.39f,4.16f,-r,1.45f);
                case "cyl_terminal": return Box(-1.45f,1.45f,-1.28f,1.61f,-r,1.45f);
                case "cyl_bead": return Box(-3.17f,3.17f,-.24f,2.01f,-.65f,1.59f);
                case "cyl_dry":
                case "cyl_dry_hole": return Box(-2.31f,1.25f,-.43f,2.34f,-2.72f,1.4f,door:true);
                case "cyl_fill":
                case "cyl_fill_hole": return Box(-2.43f,2.43f,-.44f,2.63f,-.63f,1.46f);
                case "cyl_crimp":
                case "cyl_crimp_hole": return Box(-1.46f,1.46f,-.42f,3.02f,-.75f,1.46f);
                case "cyl_sleeve": return Box(-2.01f,3.24f,-.70f,3.61f,-1.06f,1.47f);
                case "cyl_plug": return Box(-2.43f,3.34f,-.70f,2.79f,-1.64f,1.64f);
            }
            if (w.IsCylinder)
            {
                switch (stepId)
                {
                    case "wetting": return Box(-1.47f,1.47f,deck,1.84f,dockCan,1.37f,door:true,rack:2.04f);
                    case "formation":
                    case "cycling": return Box(-3.09f,2.81f,deck,3.65f,-1.73f,2.29f);
                    case "hot_aging": return Box(-1.28f*rack-.18f,rack+.08f,deck,2.1f,-2*rack-.89f,1.21f,door:true);
                    case "rt_aging": return Box(-rack-2*r-.30f,rack+warmCan+.09f,deck,3.36f,Mathf.Min(dockCan,-.86f-warmCan),1.38f,door:true,rack:2.37f);
                    case "grading": return Box(-1.76f,1.87f,deck,2.80f,-1.74f,1.55f);
                    case "inspection": return Box(-1.76f,1.87f,deck,2.61f,-.81f,1.55f);
                }
            }

            // 화면용 값. 낱장과 셀의 가로, 세로, 쌓은 높이를 창과 같은 단위로 바꾼다.
            float sw = .0085f*w.SheetW, sh = .0085f*w.SheetH;
            float width = w.CellW*WorkpieceView.CellScale, length = w.CellL*WorkpieceView.CellScale;
            float h = Mathf.Clamp(w.CellT*WorkpieceView.CellScale*2.2f,.07f,.62f);
            float pile = .136f*w.ShownCathodes;
            float strip = Mathf.Clamp(.0055f*w.SheetH,.5f,1.6f);
            float half = length*.5f;
            // 에이징실. 왼쪽 칸의 쉬는 셀부터 오른쪽 문까지, 앞은 받침대, 위는 윗 선반의 셀까지.
            float shelfLeft = -2*width-.55f, shelfTop = WorkpieceView.StorageTop(h)+.06f;
            float dock = -1.5f*length-1.27f, shelfDepth = length+1.11f;
            switch (stepId)
            {
                case "notching": return Box(-2.08f-2*Mathf.Max(.36f,.0066f*w.SheetW),2.97f,deck,2.16f,-strip-1.05f,strip+1.23f);
                case "vacuum_dry": return Box(-.25f,4.19f,deck,2.3f,-strip-2.42f,strip+1.01f,door:true);
                case "lami": return Box(-.90f-sw/2,.87f+sw/2,deck,2.44f,-1.74f-sh/2,.75f+sh/2,true);
                case "stack": return Box(-2.79f,2.79f,deck,2.05f+pile,-sh/2-.33f,sh/2+.81f);
                case "zfold": return Box(-2.79f,2.79f,deck,3.27f,-sh/2-.58f,sh/2+.81f);
                case "fold":
                    float reach = (Mathf.Clamp(w.ShownCathodes,2,5)-1)*(sw+.16f);
                    return Box(-reach-sw/2-1.15f,sw/2+.66f,deck,2.78f,-sh/2-.74f,sh/2+.81f);
                case "hotpress": return Box(-sw/2-.72f,sw/2+.72f,deck,2.05f+pile,-sh/2-.58f,sh/2+.58f);
                case "tab_weld": return Box(-sw/2-.63f,sw/2+.14f,deck,2.60f+pile/2,-sh/2-1.75f,sh/2+1.75f,true);
                case "forming": return Box(-width/2-1.73f,width+.38f,deck,2.27f+h/2,-half-.46f,half+.46f);
                case "insert_seal": return Box(-width/2-1.03f,width+.61f,deck,2.63f+h,-half-.37f,half+.66f);
                case "filling": return Box(-width/2-.5f,width+1.47f,deck,Mathf.Max(2.56f,2.07f+h),-half-.66f,half+.67f);
                case "vacuum_seal": return Box(-width/2-.5f,width+.86f,deck,2.63f+h,-half-.66f,half+.67f);
                case "wetting": return Box(shelfLeft,width+.40f,deck,shelfTop,dock,half+.6f,door:true,rack:shelfDepth);
                case "formation": return Box(-3.08f,2.81f,deck,3.56f,-half-1.28f,Mathf.Max(2.31f,half+1.31f));
                case "cycling": return Box(-3.08f,2.81f,deck,3.56f,-1.31f,2.31f);
                case "hot_aging": return Box(shelfLeft,width+.42f,deck,shelfTop,Mathf.Min(dock,-half-1.5f*width-1.1f),half+.6f,door:true,rack:shelfDepth);
                case "rt_aging": return Box(Mathf.Min(shelfLeft,width*.2f-1.56f),2.5f*width+1.06f,deck,shelfTop+1.24f,Mathf.Min(dock,-half-1.5f*width-1.1f),half+.61f,door:true,rack:shelfDepth);
                case "degassing": return Box(-width/2-.6f,width+1.08f,deck,3.65f+h/2,-half-.55f,half+.6f);
                case "trimming": return Box(-1.5f*width-.42f,width+1.87f,deck,1.99f+h/2,-half-.37f,half+.49f);
                case "grading": return Box(-width/2-.79f,width/2+.62f,deck,2.04f+h,-half-.6f,half+.89f);
                case "inspection": return Box(-width/2-.79f,width/2+.65f,deck,1.84f+h,-half-.6f,half+.89f);
                default: throw new System.ArgumentOutOfRangeException(nameof(stepId),stepId,null);
            }
        }

        sealed class Pair
        {
            public readonly Transform Source, Copy;
            public Transform Parent;
            public int Children, End;
            public bool WideBar;
            readonly MeshFilter filter, target;
            readonly MeshRenderer renderer, output;
            Vector3 position, size = Vector3.one;
            Quaternion rotation = Quaternion.identity;
            Mesh mesh;
            Material material;
            Transform anchor;
            ShadowCastingMode cast = ShadowCastingMode.On;
            bool receive = true, enabled = true;
            int order, layer;

            public Pair(Transform source)
            {
                Source = source;
                Copy = new GameObject(source.name).transform;
                if (!source.TryGetComponent(out filter) || !source.TryGetComponent(out renderer)) return;
                target = Copy.gameObject.AddComponent<MeshFilter>();
                output = Copy.gameObject.AddComponent<MeshRenderer>();
            }

            public bool Update(MaterialPropertyBlock block)
            {
                bool active = Source.gameObject.activeSelf && !(WideBar && Source.localScale.x > FloorWidth);
                if (Copy.gameObject.activeSelf != active) Copy.gameObject.SetActive(active);
                if (!active) return false;
                Source.GetLocalPositionAndRotation(out var p,out var q);
                if (!position.Equals(p) || !rotation.Equals(q))
                {
                    Copy.SetLocalPositionAndRotation(p,q);
                    position = p;
                    rotation = q;
                }
                var s = Source.localScale;
                if (!size.Equals(s)) Copy.localScale = size = s;
                if (renderer == null) return true;

                // 무대 부품은 색별로 나뉘어 재질이 하나다. 변형 메시는 같은 것을 가리킨다.
                var m = filter.sharedMesh;
                if (mesh != m) target.sharedMesh = mesh = m;
                var mat = renderer.sharedMaterial;
                if (material != mat) output.sharedMaterial = material = mat;
                var probe = renderer.probeAnchor;
                if (anchor != probe) output.probeAnchor = anchor = probe;
                if (enabled != renderer.enabled) output.enabled = enabled = renderer.enabled;
                if (layer != renderer.sortingLayerID) output.sortingLayerID = layer = renderer.sortingLayerID;
                if (order != renderer.sortingOrder) output.sortingOrder = order = renderer.sortingOrder;
                if (cast != renderer.shadowCastingMode) output.shadowCastingMode = cast = renderer.shadowCastingMode;
                if (receive != renderer.receiveShadows) output.receiveShadows = receive = renderer.receiveShadows;
                // 무늬와 투명도까지 옮긴다. 속성 묶음에는 변경 번호가 없다.
                renderer.GetPropertyBlock(block);
                output.SetPropertyBlock(block.isEmpty ? null : block);
                return true;
            }
        }

        readonly Dictionary<Transform,Pair> pairs = new Dictionary<Transform,Pair>();
        readonly List<Pair> tree = new List<Pair>();
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        readonly Transform home;
        Transform group;
        EquipmentNode machine;
        public Transform Root { get; }
        public Transform CopyOf(Transform source) => pairs.TryGetValue(source,out var p) ? p.Copy : null;

        internal LineMirror(Transform owner)
        {
            home = owner;
            Root = new GameObject("LineMirror").transform;
            Root.SetParent(home,false);
            Root.gameObject.SetActive(false);
        }

        // 공용 부품은 파우치와 원통형 사이에서 부모가 바뀐다. 원본 하나에 짝도 하나만 둔다.
        void Link(Transform source, Transform parent)
        {
            if (Frame(source.name) || source.TryGetComponent<Light>(out _) ||
                source.TryGetComponent<Volume>(out _) || source.TryGetComponent<ReflectionProbe>(out _) ||
                source.TryGetComponent<Camera>(out _)) return;
            if (!pairs.TryGetValue(source,out var p))
                pairs.Add(source,p = new Pair(source));
            p.Parent = source.parent;
            p.Children = source.childCount;
            p.WideBar = FloorBar(source);
            if (p.Copy.parent != parent) p.Copy.SetParent(parent,false);
            tree.Add(p);
            for (int i=0;i<p.Children;i++) Link(source.GetChild(i),p.Copy);
            p.End = tree.Count;
        }

        bool Changed(Transform source)
        {
            if (group != source) return true;
            foreach (var p in tree)
                if (p.Source == null || p.Source.parent != p.Parent || p.Source.childCount != p.Children) return true;
            return false;
        }

        internal void Show(Transform source, EquipmentNode node, Placement fit)
        {
            if (machine != node)
            {
                Hide();
                machine = node;
                machine.SetOpened(true);
                machine.ShowRest(false);
                Root.SetParent(node.transform,false);
            }
            if (!Root.localPosition.Equals(fit.Position) || !Root.localRotation.Equals(fit.Rotation))
                Root.SetLocalPositionAndRotation(fit.Position,fit.Rotation);
            if (Root.localScale.x != fit.Scale) Root.localScale = Vector3.one*fit.Scale;
            if (Changed(source))
            {
                // 사라진 가지는 끄고 나중에 다시 들어오면 같은 짝을 쓴다.
                foreach (var p in tree)
                    if (p.Source == null || p.Source == group || p.Source.parent != p.Parent)
                        p.Copy.gameObject.SetActive(false);
                tree.Clear();
                group = source;
                Link(source,Root);
            }
            for (int i=0;i<tree.Count;)
            {
                var p = tree[i];
                i = p.Update(block) ? i+1 : p.End;
            }
            if (!Root.gameObject.activeSelf) Root.gameObject.SetActive(true);
        }

        internal void Hide()
        {
            if (machine == null) return;
            Root.gameObject.SetActive(false);
            Root.SetParent(home,false);
            machine.ShowRest(true);
            machine.SetOpened(false);
            machine = null;
        }
    }
}
