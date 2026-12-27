// 벨트 위 제품. 창의 셀과 같은 색과 가로세로 비율로 만든다. 크기는 벨트에 맞춘 화면용 값이다.
using System.Collections.Generic;
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed class LineGoods
    {
        public enum Kind
        {
            /// <summary>전극 구간.</summary>
            CathodeFoil, AnodeFoil, Sheet,
            /// <summary>파우치: 노칭한 전극 → 스택 → 탭 달린 스택 → 가스 주머니가 달린 파우치 → 완성 셀.</summary>
            Electrode, Stack, TabStack, GasPouch, Cell,
            /// <summary>원통형: 젤리롤 → 집전판을 붙인 젤리롤 → 열린 캔 → 홈 판 캔 → 완성 셀.</summary>
            Roll, DiscRoll, OpenCan, BeadCan, DoneCan
        }

        // 화면용 값. 벨트 위에 세운 셀의 높이와 눕힌 셀의 길이.
        const float Tall = .52f, Long = .56f;

        sealed class Part
        {
            public Mesh Mesh;
            public Color Color;
            public float Smooth, Metal;
            public readonly List<CombineInstance> Boxes = new List<CombineInstance>();
        }

        readonly Dictionary<Kind,List<Part>> made = new Dictionary<Kind,List<Part>>();
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        readonly WorkpieceSpec w;
        static Mesh cube, tube;

        internal LineGoods(WorkpieceSpec spec) => w = spec;

        static Mesh Shape(PrimitiveType type)
        {
            var go = GameObject.CreatePrimitive(type);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            FactoryLine.Kill(go);
            return mesh;
        }

        internal void Put(Kind kind, Transform parent)
        {
            if (!made.TryGetValue(kind,out var parts)) made[kind] = parts = Make(kind);
            foreach (var p in parts)
            {
                var go = new GameObject("제품");
                go.transform.SetParent(parent,false);
                go.AddComponent<MeshFilter>().sharedMesh = p.Mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = WorkpieceView.Solid;
                block.SetColor("_BaseColor",p.Color);
                block.SetColor("_Color",p.Color);
                block.SetFloat("_Smoothness",p.Smooth);
                block.SetFloat("_Metallic",p.Metal);
                r.SetPropertyBlock(block);
            }
        }

        internal void Dispose()
        {
            foreach (var parts in made.Values)
                foreach (var p in parts) FactoryLine.Kill(p.Mesh);
            made.Clear();
        }

        List<Part> Make(Kind kind)
        {
            if (cube == null) cube = Shape(PrimitiveType.Cube);
            if (tube == null) tube = Shape(PrimitiveType.Cylinder);
            var parts = new List<Part>();
            void Add(Mesh mesh,Vector3 at,Vector3 size,Color c,float smooth,float metal)
            {
                var p = parts.Find(x => x.Color == c);
                if (p == null) parts.Add(p = new Part { Color = c, Smooth = smooth, Metal = metal });
                p.Boxes.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(at,Quaternion.identity,size) });
            }
            // 바닥 높이 y에서 위로 h만큼
            void Box(float x,float y,float z,float sx,float h,float sz,Color c,float smooth=.3f,float metal=0) =>
                Add(cube,new Vector3(x,y+h/2,z),new Vector3(sx,h,sz),c,smooth,metal);
            void Round(float y,float dia,float h,Color c,float smooth=.62f,float metal=0) =>
                Add(tube,new Vector3(0,y+h/2,0),new Vector3(dia,h/2,dia),c,smooth,metal);

            switch (kind)
            {
                case Kind.CathodeFoil:
                case Kind.AnodeFoil: Box(0,0,0,.45f,.12f,.6f,FoilLook.Metal(kind == Kind.CathodeFoil)); break;
                case Kind.Sheet: Box(0,.03f,0,.5f,.04f,.6f,new Color(.18f,.18f,.20f)); break;
                case Kind.Electrode:
                case Kind.Stack:
                case Kind.TabStack: Pack(); break;
                case Kind.GasPouch:
                case Kind.Cell: Pouch(); break;
                default: Can(); break;
            }

            void Pack()
            {
                float s = Long/Mathf.Max(w.SheetH,w.SheetW), x = w.SheetW*s, z = w.SheetH*s;
                if (kind == Kind.Electrode)
                {
                    Box(0,.02f,0,x,.016f,z,WorkpieceView.CathodeBlack);
                    Box(x*.2f,.02f,z/2+.03f,x*.3f,.012f,.06f,WorkpieceView.Alu,.7f,.6f);
                    return;
                }
                // 화면용 값. 창처럼 분리막과 전극이 번갈아 보인다.
                const int layers = 4;
                const float white = .014f, black = .020f;
                for (int i=0;i<layers;i++)
                {
                    float y = .02f+i*(white+black);
                    Box(0,y,0,x,white,z,WorkpieceView.Separator);
                    Box(0,y+white,0,x*.95f,black,z*.95f,i%2 == 0 ? WorkpieceView.AnodeGray : WorkpieceView.CathodeBlack);
                }
                if (kind == Kind.TabStack) Tabs(x,z,.06f);
            }

            void Tabs(float x,float z,float y)
            {
                Box(0,y,-z/2-.04f,x*.36f,.014f,.09f,WorkpieceView.Alu,.7f,.6f);
                Box(0,y,z/2+.04f,x*.36f,.014f,.09f,WorkpieceView.Copper,.7f,.6f);
            }

            void Pouch()
            {
                float s = Long/Mathf.Max(1,w.CellL), x = w.CellW*s, high = Mathf.Clamp(w.CellT*s*2.2f,.05f,.16f);
                bool gas = kind == Kind.GasPouch;
                float bag = gas ? x*.7f : 0, at = -bag/2;
                float seam = .02f+high*.3f;
                // 실링한 가장자리는 얇고 셀 자리는 볼록하다. 가스 주머니는 창처럼 오른쪽에 달린다.
                Box(at+bag/2,seam,0,x+bag,.012f,Long,WorkpieceView.PouchSilver,.62f,.5f);
                Box(at,.02f,0,x*.88f,high,Long*.86f,WorkpieceView.PouchSilver,.62f,.5f);
                if (gas) Box(at+x/2+bag*.48f,.02f,0,bag*.66f,high*.55f,Long*.72f,WorkpieceView.PouchSilver,.62f,.5f);
                Box(at,seam,-Long/2-.04f,x*.34f,.014f,.09f,WorkpieceView.Alu,.7f,.6f);
                Box(at,seam,Long/2+.04f,x*.34f,.014f,.09f,WorkpieceView.Copper,.7f,.6f);
            }

            void Can()
            {
                float d = Mathf.Min(.36f,w.DiaMm*Tall/Mathf.Max(1,w.HeightMm));
                var steel = WorkpieceView.CanSteel;
                var dark = WorkpieceView.AnodeGray;
                if (kind == Kind.Roll || kind == Kind.DiscRoll)
                {
                    float r = d*.94f, h = Tall*.92f;
                    Round(0,r,h,WorkpieceView.Separator,.15f);
                    if (w.Tabless)
                    {
                        // 위아래 파란 띠와 접힌 구리, 집전판
                        Round(h*.03f,r*1.01f,h*.09f,new Color(.07f,.33f,.73f),.4f);
                        Round(h*.88f,r*1.01f,h*.09f,new Color(.07f,.33f,.73f),.4f);
                        Round(h,r*(kind == Kind.DiscRoll ? .94f : .82f),kind == Kind.DiscRoll ? .016f : .008f,WorkpieceView.Copper,.7f,.6f);
                    }
                    else
                    {
                        Box(0,h,0,r*.22f,.06f,.008f,WorkpieceView.Alu,.7f,.6f);
                        Round(h,r*.2f,.002f,dark);
                    }
                    return;
                }
                if (kind == Kind.OpenCan)
                {
                    Round(0,d,Tall,steel,.72f,.85f);
                    Round(Tall,d*.92f,.002f,dark);
                    Round(Tall+.002f,d*.80f,.002f,WorkpieceView.Separator,.15f);
                    return;
                }
                bool sleeve = kind == Kind.DoneCan && !w.Tabless;
                var body = sleeve ? WorkpieceView.SleeveColor : steel;
                float metal = sleeve ? 0 : .85f;
                Round(0,d,Tall*.86f,body,.62f,metal);
                Round(Tall*.86f,d*.90f,Tall*.035f,body,.62f,metal);
                Round(Tall*.895f,d,Tall*.105f,body,.62f,metal);
                if (kind == Kind.BeadCan && !w.Tabless)
                {
                    Round(Tall,d*.92f,.002f,dark);
                    return;
                }
                Round(Tall,d*.90f,.003f,dark);
                Round(Tall+.003f,d*.74f,.010f,WorkpieceView.Alu,.78f,.85f);
                if (kind == Kind.DoneCan && w.Tabless) Round(Tall+.013f,d*.16f,.006f,WorkpieceView.Copper,.7f,.6f);
            }

            foreach (var p in parts)
            {
                p.Mesh = new Mesh { name = "goods" };
                p.Mesh.CombineMeshes(p.Boxes.ToArray());
                p.Boxes.Clear();
            }
            return parts;
        }
    }
}
