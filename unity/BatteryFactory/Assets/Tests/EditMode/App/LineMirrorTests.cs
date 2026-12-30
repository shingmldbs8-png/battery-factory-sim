// 설계 20. 라인 설비 속이 "지금 만드는 것" 창과 같은 장면인지 검사
using System;
using System.Collections.Generic;
using System.Linq;
using BatteryFactory.Sim;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BatteryFactory.App.Tests
{
    public class LineMirrorTests
    {
        const float Slack = .05f;
        static readonly float[] Times = { 0,.1f,.25f,.4f,.5f,.6f,.75f,.9f,1 };
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        WorkpieceView view;
        FactoryLine line;
        WorkpieceSpec spec;
        List<string> chain;
        SimulateRequest request;
        string cellType;
        bool primitives;

        [SetUp]
        public void Before()
        {
            GameSession.Backend.Initialize();
            request=GameSession.Request;
            cellType=GameSession.CellType;
            primitives=WorkModels.ForcePrimitives;
        }

        [TearDown]
        public void After()
        {
            GameSession.CellType=cellType;
            GameSession.Request=request;
            WorkModels.ForcePrimitives=primitives;
            if (line!=null) Object.DestroyImmediate(line.gameObject);
            if (view!=null) Object.DestroyImmediate(view.gameObject);
        }

        static string MethodOf(string size) => !char.IsDigit(size[0]) ? size :
            size.StartsWith("46") ? "winding_tabless" : "winding";

        // 파우치는 적층 방식, 원통형은 캔 규격으로 고른다.
        void Use(string size)
        {
            string method=MethodOf(size);
            bool pouch=method==size;
            GameSession.CellType=pouch ? "pouch" : "cylindrical";
            var r=new SimulateRequest { CellType=GameSession.CellType,StackingMethod=method };
            GameSession.Request=pouch ? r : r.With(method,"can_size",size);
            Read();
            if (view==null)
            {
                view=new GameObject("stage").AddComponent<WorkpieceView>();
                view.Resize(320,200);
                view.Visible=true;
                line=new GameObject("line").AddComponent<FactoryLine>();
            }
            line.Build(method);
        }

        void Read()
        {
            spec=WorkpieceSpec.From(GameSession.Backend.Simulate(GameSession.Request).Result,GameSession.Request);
            chain=ProcessCatalog.Keys(spec.Method);
        }

        EquipmentNode NodeOf(string id) => line.Find(ProcessCatalog.Find(id).NodeId);

        void Draw(string id,int stage,float t)
        {
            view.Show(WorkpieceTimeline.At(chain,chain.IndexOf(id),stage,t),spec,id,DetailCatalog.For(id)[stage].Tag,t,new VisualParams(),0);
            line.MirrorWorkpiece(view,spec,id);
        }

        void EachScene(float[] times,Action<string,int,float> check)
        {
            foreach (string id in chain)
                for (int k=0;k<DetailCatalog.For(id).Length;k++)
                    foreach (float t in times)
                    {
                        Draw(id,k,t);
                        check(id,k,t);
                    }
        }

        static IEnumerable<MeshRenderer> Live(Transform root) =>
            root.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled);

        // 회전한 부품은 상자의 꼭짓점이 실제보다 넓다. 벗어나 보일 때만 꼭짓점을 하나씩 본다.
        static Bounds Extent(MeshRenderer r,Matrix4x4 to,Bounds? room=null)
        {
            var mesh=r.GetComponent<MeshFilter>().sharedMesh;
            var m=to*r.transform.localToWorldMatrix;
            var c=mesh.bounds.center;
            var e=mesh.bounds.extents;
            var b=new Bounds(m.MultiplyPoint3x4(c),Vector3.zero);
            for (int i=0;i<8;i++)
                b.Encapsulate(m.MultiplyPoint3x4(c+Vector3.Scale(e,new Vector3((i&1)*2-1,(i&2)-1,(i&4)/2-1))));
            if (room is Bounds q && q.Contains(b.min) && q.Contains(b.max)) return b;
            var v=mesh.vertices;
            if (v.Length==0) return b;
            b=new Bounds(m.MultiplyPoint3x4(v[0]),Vector3.zero);
            foreach (var p in v) b.Encapsulate(m.MultiplyPoint3x4(p));
            return b;
        }

        // ── UT-150 넓은 부품은 배경 틀로 빠져 있다 ──
        [TestCase("lami_stack")]
        [TestCase("stack_fold")]
        [TestCase("azs")]
        [TestCase("21700")]
        [TestCase("4680")]
        public void UT150_WidePartsAreBackground(string size)
        {
            Use(size);
            var wide=new SortedSet<string>();
            EachScene(new[] { 0,.5f,1 },(id,k,t) =>
            {
                var to=view.ActiveGroup.worldToLocalMatrix;
                foreach (var r in Live(view.ActiveGroup))
                {
                    if (LineMirror.IsBackground(r.transform)) continue;
                    var b=Extent(r,to,new Bounds(Vector3.zero,new Vector3(6.4f,100,6.4f)));
                    if (b.size.x>=6.4f || b.size.z>=6.4f)
                        wide.Add($"{id}/{r.transform.parent.name}/{r.name} {b.size.x:0.0}x{b.size.z:0.0}");
                }
            });
            CollectionAssert.IsEmpty(wide);
        }

        // ── UT-151 모든 단계에서 설비 안쪽에 들어가고, 자리와 배율이 한결같다 ──
        [TestCase("lami_stack")]
        [TestCase("stack_fold")]
        [TestCase("azs")]
        [TestCase("18650")]
        [TestCase("21700")]
        [TestCase("4680")]
        [TestCase("4695")]
        [TestCase("46120")]
        public void UT151_FitsInside(string size)
        {
            Use(size);
            var union=new Dictionary<string,Bounds>();
            var place=new Dictionary<string,Matrix4x4>();
            var bad=new SortedSet<string>();
            EachScene(Times,(id,k,t) =>
            {
                var n=NodeOf(id);
                var root=line.Mirror.Root;
                Assert.AreSame(n.transform,root.parent,id);
                var pose=Matrix4x4.TRS(root.localPosition,root.localRotation,root.localScale);
                if (!place.TryGetValue(id,out var first)) place[id]=pose;
                else Assert.AreEqual(first,pose,id);
                var q=n.Interior;
                Assert.IsTrue(q.Contains(LineMirror.Fit(n,id,spec).Focus),id+" 카메라가 보는 자리");
                var room=new Bounds();
                // 건조기의 문과 에이징실의 문·트레이만 작업대 앞으로 나온다.
                bool door=id=="vacuum_dry" || id=="wetting" || id=="hot_aging" || id=="rt_aging" || id.StartsWith("cyl_dry");
                room.SetMinMax(new Vector3(q.min.x-Slack,q.min.y-Slack,door ? -99 : q.min.z-Slack),new Vector3(q.max.x+Slack,q.max.y+Slack,q.max.z+Slack));
                foreach (var r in Live(root))
                {
                    var b=Extent(r,n.transform.worldToLocalMatrix,room);
                    if (union.TryGetValue(id,out var u)) { u.Encapsulate(b); union[id]=u; }
                    else union[id]=b;
                    if (!room.Contains(b.min) || !room.Contains(b.max))
                    {
                        float over=Mathf.Max(Mathf.Max(q.min.x-b.min.x,b.max.x-q.max.x),
                            Mathf.Max(Mathf.Max(q.min.y-b.min.y,b.max.y-q.max.y),Mathf.Max(b.max.z-q.max.z,door ? 0 : q.min.z-b.min.z)));
                        bad.Add($"{id}/{DetailCatalog.For(id)[k].Tag}/{r.transform.parent.name}/{r.name} {over:0.00}");
                    }
                }
            });
            foreach (var kv in union)
            {
                var q=NodeOf(kv.Key).Interior;
                float fill=Mathf.Max(kv.Value.size.x/q.size.x,Mathf.Max(kv.Value.size.y/q.size.y,kv.Value.size.z/q.size.z));
                TestContext.WriteLine($"{kv.Key} 폭 {kv.Value.size.x/q.size.x:0.00} 높이 {kv.Value.size.y/q.size.y:0.00} 깊이 {kv.Value.size.z/q.size.z:0.00}");
                if (fill<.85f) bad.Add($"{kv.Key} 채움 {fill:0.00}");
            }
            CollectionAssert.IsEmpty(bad);
        }

        // ── IT-150, IT-153 창에 켜진 부품과 설비 속 부품이 하나씩 같다. 모델이 없어도 같다 ──
        [TestCase("lami_stack",false)]
        [TestCase("lami_stack",true)]
        [TestCase("stack_fold",false)]
        [TestCase("stack_fold",true)]
        [TestCase("azs",false)]
        [TestCase("azs",true)]
        [TestCase("21700",false)]
        [TestCase("21700",true)]
        [TestCase("4680",false)]
        [TestCase("4680",true)]
        public void IT150_SameAsWindow(string size,bool fallback)
        {
            WorkModels.ForcePrimitives=fallback;
            Use(size);
            var a=new MaterialPropertyBlock();
            var b=new MaterialPropertyBlock();
            EachScene(new[] { 0,.35f,.6f,1 },(id,k,t) =>
            {
                var group=view.ActiveGroup;
                var root=line.Mirror.Root;
                var move=root.localToWorldMatrix*group.worldToLocalMatrix;
                int count=0;
                foreach (var r in Live(group))
                {
                    if (LineMirror.IsBackground(r.transform)) continue;
                    count++;
                    string name=$"{id}/{k}/{t}/{r.transform.parent.name}/{r.name}";
                    var copy=line.Mirror.CopyOf(r.transform);
                    Assert.IsNotNull(copy,name);
                    Assert.IsTrue(copy.gameObject.activeInHierarchy,name);
                    var c=copy.GetComponent<MeshRenderer>();
                    Assert.AreSame(r.GetComponent<MeshFilter>().sharedMesh,copy.GetComponent<MeshFilter>().sharedMesh,name);
                    CollectionAssert.AreEqual(r.sharedMaterials,c.sharedMaterials,name);
                    r.GetPropertyBlock(a);
                    c.GetPropertyBlock(b);
                    Assert.AreEqual(a.GetColor(BaseColor),b.GetColor(BaseColor),name);
                    var want=move*r.transform.localToWorldMatrix;
                    var got=copy.localToWorldMatrix;
                    // 무대가 멀리(-500) 있어 자리의 끝자리는 부모끼리의 관계로 잰다.
                    for (int i=0;i<4;i++)
                        Assert.Less((want.GetColumn(i)-got.GetColumn(i)).magnitude,.001f,name);
                }
                Assert.Greater(count,0,id);
                Assert.AreEqual(count,Live(root).Count(),$"{id}/{k}/{t} 부품 수");
                Assert.AreEqual(0,root.GetComponentsInChildren<Light>(true).Length);
                Assert.AreEqual(0,root.GetComponentsInChildren<Collider>(true).Length);
            });
            line.StopMirror();
            Assert.IsFalse(line.Mirror.Root.gameObject.activeInHierarchy);
        }

        // 위아래로 가장 여러 번 내려온 부품의 횟수
        static int Falls(List<float> y)
        {
            float top=y.Max(),bottom=y.Min();
            if (top-bottom<.05f) return 0;
            float high=bottom+(top-bottom)*.7f,low=bottom+(top-bottom)*.3f;
            int n=0;
            bool up=y[0]>high;
            foreach (float v in y)
            {
                if (v>high) up=true;
                else if (up && v<low) { n++; up=false; }
            }
            return n;
        }

        // ── IT-151 도구가 내려오는 횟수가 창과 같고, 멈추면 같이 멈춘다 ──
        [TestCase("21700","cyl_fill","inject","cyf_socket",1)]
        [TestCase("21700","cyl_crimp","crimp","cyf_platen",1)]
        [TestCase("4680","cyl_fill_hole","inject","cyf_socket",1)]
        [TestCase("lami_stack","insert_seal","seal","sealFace0Lift",1)]
        [TestCase("lami_stack","insert_seal","seal","sealFace1Lift",1)]
        [TestCase("lami_stack","insert_seal","seal","sealFace2Lift",1)]
        // 네 칼날이 한 틀에 매달려 한 번만 내려온다.
        [TestCase("lami_stack","notching","cut","sliceLift",1)]
        // 첫 장은 집은 채로 시작하고, 나머지 세 장을 집으러 내려온다.
        [TestCase("lami_stack","notching","transfer","cyf_pzpad",3)]
        public void IT151_StrokeCount(string size,string id,string tag,string tool,int most)
        {
            Use(size);
            const int steps=120;
            int seen=0;
            {
                int k=Array.FindIndex(DetailCatalog.For(id),s => s.Tag==tag);
                var window=new Dictionary<Transform,List<float>>();
                var machine=new Dictionary<Transform,List<float>>();
                for (int i=0;i<=steps;i++)
                {
                    Draw(id,k,i/(float)steps);
                    var root=line.Mirror.Root;
                    foreach (var r in Live(view.ActiveGroup))
                    {
                        if (LineMirror.IsBackground(r.transform)) continue;
                        if (!window.TryGetValue(r.transform,out var w))
                        {
                            window[r.transform]=w=new List<float>();
                            machine[r.transform]=new List<float>();
                        }
                        w.Add(view.ActiveGroup.InverseTransformPoint(r.bounds.center).y);
                        machine[r.transform].Add(root.InverseTransformPoint(line.Mirror.CopyOf(r.transform).GetComponent<MeshRenderer>().bounds.center).y);
                    }
                }
                foreach (var kv in window)
                {
                    int n=Falls(kv.Value);
                    Assert.AreEqual(n,Falls(machine[kv.Key]),$"{id}/{k}/{kv.Key.name}");
                    if (kv.Key.parent.name==tool) seen=Mathf.Max(seen,n);
                }
            }
            Assert.AreEqual(most,seen,id+"/"+tool+" 내려온 횟수");
            Draw(id,0,.5f);
            var before=Live(line.Mirror.Root).Select(r => r.localToWorldMatrix).ToArray();
            line.AnimatorOf(ProcessCatalog.Find(id).NodeId)?.Advance(5);
            Draw(id,0,.5f);
            CollectionAssert.AreEqual(before,Live(line.Mirror.Root).Select(r => r.localToWorldMatrix).ToArray());
        }

        // ── IT-152 쉬는 설비의 도구는 멈추고 표시등만 켜졌다 꺼진다 ──
        [TestCase("lami_stack")]
        [TestCase("stack_fold")]
        [TestCase("azs")]
        [TestCase("21700")]
        [TestCase("4680")]
        public void IT152_IdleToolsRest(string size)
        {
            Use(size);
            foreach (var n in line.Nodes)
            {
                var parts=n.GetComponentsInChildren<Transform>(true);
                var before=parts.Select(p => p.localToWorldMatrix).ToArray();
                var on=parts.Select(p => p.gameObject.activeSelf).ToArray();
                var a=line.AnimatorOf(n.StepId);
                for (int i=0;i<100;i++) a.Advance(.1f);
                Assert.AreEqual(parts.Length,n.GetComponentsInChildren<Transform>(true).Length,n.StepId);
                for (int i=0;i<parts.Length;i++)
                {
                    Assert.AreEqual(before[i],parts[i].localToWorldMatrix,n.StepId+"/"+parts[i].name);
                    Assert.AreEqual(on[i],parts[i].gameObject.activeSelf,n.StepId+"/"+parts[i].name);
                }
            }
        }

        // ── IT-152 품질검사 카메라는 한 번만 훑는다 ──
        [TestCase("21700")]
        [TestCase("4680")]
        [TestCase("lami_stack")]
        public void IT152_CameraScansOnce(string size)
        {
            Use(size);
            var path=new Dictionary<Transform,List<Vector3>>();
            for (int i=0;i<=200;i++)
            {
                Draw("inspection",0,i/200f);
                // 셀과 함께 도는 부품은 빼고, 세로나 앞뒤로 곧게 가는 부품만 본다.
                foreach (var r in Live(view.ActiveGroup))
                {
                    if (LineMirror.IsBackground(r.transform)) continue;
                    if (!path.TryGetValue(r.transform,out var p)) path[r.transform]=p=new List<Vector3>();
                    p.Add(view.ActiveGroup.InverseTransformPoint(r.transform.position));
                }
            }
            int moving=0;
            foreach (var kv in path)
            {
                int axis=spec.IsCylinder ? 1 : 2;
                float range=kv.Value.Max(p => p[axis])-kv.Value.Min(p => p[axis]);
                if (range<.8f) continue;
                moving++;
                int turns=0,last=0;
                for (int i=1;i<kv.Value.Count;i++)
                {
                    float d=kv.Value[i][axis]-kv.Value[i-1][axis];
                    if (Mathf.Abs(d)<.0005f) continue;
                    int sign=d>0 ? 1 : -1;
                    if (last!=0 && sign!=last) turns++;
                    last=sign;
                }
                Assert.AreEqual(0,turns,kv.Key.parent.name+"/"+kv.Key.name);
            }
            Assert.Greater(moving,0);
        }

        // ── IT-153 다시 그려도 늘지 않고, 형식을 오가도 앞의 모습이 남지 않는다 ──
        [Test]
        public void IT153_NoGrowthAndNoLeftovers()
        {
            foreach (string size in new[] { "lami_stack","21700","lami_stack","4680","azs","21700" })
            {
                Use(size);
                EachScene(new[] { .5f },(id,k,t) => { });
            }
            int objects=Resources.FindObjectsOfTypeAll<GameObject>().Length;
            int meshes=Resources.FindObjectsOfTypeAll<Mesh>().Length;
            for (int i=0;i<3;i++) EachScene(new[] { .2f,.8f },(id,k,t) =>
            {
                int here=Live(line.Mirror.Root).Count();
                int window=Live(view.ActiveGroup).Count(r => !LineMirror.IsBackground(r.transform));
                Assert.AreEqual(window,here,id);
            });
            Assert.AreEqual(objects,Resources.FindObjectsOfTypeAll<GameObject>().Length,"GameObject");
            Assert.AreEqual(meshes,Resources.FindObjectsOfTypeAll<Mesh>().Length,"Mesh");
            // 비추는 설비만 속을 숨기고, 끝나면 모두 되돌린다.
            line.StopMirror();
            foreach (var n in line.Nodes) Assert.IsFalse(n.Opened,n.StepId);
            view.ShowFinished(spec,0,0,0,0);
            line.MirrorWorkpiece(view,spec,chain[0]);
            Assert.IsFalse(line.Mirror.Root.gameObject.activeInHierarchy,"완성품은 비추지 않는다");
        }
    }
}
