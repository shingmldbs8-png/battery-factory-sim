// 설계 20. 쉬는 설비의 속과 벨트 위 제품
using System.Collections.Generic;
using System.Linq;
using BatteryFactory.Sim;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BatteryFactory.App.Tests
{
    public class LineRestTests
    {
        static readonly string[] Sizes = { "lami_stack","stack_fold","azs","18650","21700","4680","4695","46120" };
        WorkpieceView view;
        FactoryLine line;
        WorkpieceSpec spec;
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
            view=new GameObject("stage").AddComponent<WorkpieceView>();
            line=new GameObject("line").AddComponent<FactoryLine>();
        }

        [TearDown]
        public void After()
        {
            GameSession.CellType=cellType;
            GameSession.Request=request;
            WorkModels.ForcePrimitives=primitives;
            Object.DestroyImmediate(line.gameObject);
            Object.DestroyImmediate(view.gameObject);
        }

        void Use(string size)
        {
            bool pouch=!char.IsDigit(size[0]);
            string method=pouch ? size : size.StartsWith("46") ? "winding_tabless" : "winding";
            GameSession.CellType=pouch ? "pouch" : "cylindrical";
            var r=new SimulateRequest { CellType=GameSession.CellType,StackingMethod=method };
            GameSession.Request=pouch ? r : r.With(method,"can_size",size);
            spec=WorkpieceSpec.From(GameSession.Backend.Simulate(GameSession.Request).Result,GameSession.Request);
            line.Build(method);
            line.SetProduct(size,spec);
        }

        static bool Shade(Renderer r) => r.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;

        static VisualParams Look(string id) => new VisualParams();

        void Fill()
        {
            for (int i=0;i<line.Nodes.Count;i++) line.PrepareRest(view,Look);
            Assert.IsTrue(line.Resting.Ready);
        }

        static long Triangles(IEnumerable<Mesh> meshes) =>
            meshes.Sum(m => Enumerable.Range(0,m.subMeshCount).Sum(i => (long)m.GetIndexCount(i)/3));

        // ── UT-152 설비 한 대의 삼각형과 부품 수, 벨트 제품의 삼각형 ──
        [Test]
        public void UT152_Budget([ValueSource(nameof(Sizes))] string size,[Values(false,true)] bool fallback)
        {
            WorkModels.ForcePrimitives=fallback;
            Use(size);
            long total=0;
            foreach (var n in line.Nodes)
            {
                line.PrepareRest(view,Look);
                Assert.IsNotNull(n.Rest,n.StepId);
                var parts=n.Rest.GetComponentsInChildren<MeshFilter>(true);
                long count=Triangles(parts.Select(p => p.sharedMesh));
                total+=count;
                TestContext.WriteLine($"{n.StepId} 삼각형 {count} 부품 {parts.Length} 뺀 크기 {line.Resting.Dropped:0.00}");
                Assert.Greater(count,100,n.StepId);
                Assert.LessOrEqual(count,LineSnapshot.MaxTriangles,n.StepId);
                Assert.LessOrEqual(parts.Length,LineSnapshot.MaxParts,n.StepId);
            }
            TestContext.WriteLine("모두 "+total);
            var belts=line.GetComponentsInChildren<ItemMover>();
            Assert.IsNotEmpty(belts);
            foreach (var m in belts)
                for (int i=0;i<m.transform.childCount;i++)
                {
                    long count=Triangles(m.transform.GetChild(i).GetComponentsInChildren<MeshFilter>().Select(f => f.sharedMesh));
                    Assert.Greater(count,0,m.Kind.ToString());
                    Assert.LessOrEqual(count,3000,m.Kind.ToString());
                }
        }

        // ── 실행 파일에서도 합칠 수 있는 모델인지 ──
        [Test]
        public void UT152_WindowModelsAreReadable()
        {
            foreach (string size in Sizes)
            {
                Use(size);
                var chain=ProcessCatalog.Keys(spec.Method);
                foreach (var id in chain)
                {
                    int rest=DetailCatalog.RestStage(id);
                    view.Show(WorkpieceTimeline.At(chain,chain.IndexOf(id),rest,0),spec,id,DetailCatalog.For(id)[rest].Tag,0,Look(id),0);
                    foreach (var f in view.ShownGroup.GetComponentsInChildren<MeshFilter>())
                        if (f.sharedMesh!=null) Assert.IsTrue(f.sharedMesh.isReadable,id+"/"+f.sharedMesh.name);
                }
            }
        }

        // ── IT-154 제작 중에는 만들지 않고, 쉴 때 한 번에 한 대씩 만든다 ──
        [Test]
        public void IT154_OneAtATimeAndNotWhileProducing()
        {
            Use("lami_stack");
            view.Visible=true;
            for (int i=0;i<30;i++) line.PrepareRest(view,Look);
            Assert.IsTrue(line.Nodes.All(n => n.Rest==null));
            view.Visible=false;
            for (int i=1;i<=line.Nodes.Count;i++)
            {
                line.PrepareRest(view,Look);
                Assert.AreEqual(i,line.Nodes.Count(n => n.Rest!=null));
            }
            // 같은 규격이면 다시 만들지 않는다.
            var before=line.Nodes.Select(n => n.Rest).ToArray();
            line.SetProduct("lami_stack",spec);
            line.PrepareRest(view,Look);
            CollectionAssert.AreEqual(before,line.Nodes.Select(n => n.Rest).ToArray());
        }

        // ── IT-154 형식을 열 번 바꿔도 메시와 물체가 늘지 않는다 ──
        [Test]
        public void IT154_SwitchingDoesNotGrow()
        {
            string[] order={ "lami_stack","21700","18650","4680","46120","azs","stack_fold" };
            foreach (var s in order) { Use(s); Fill(); }
            Use("lami_stack");
            Fill();
            string[] Names() => Resources.FindObjectsOfTypeAll<Mesh>().Select(m => m.name).OrderBy(x => x).ToArray();
            var names=Names();
            int meshes=names.Length;
            int objects=Resources.FindObjectsOfTypeAll<GameObject>().Length;
            for (int i=0;i<10;i++)
            {
                Use(order[(i+1)%order.Length]);
                Fill();
            }
            Use("lami_stack");
            Fill();
            var left=Names().ToList();
            foreach (var x in names) left.Remove(x);
            TestContext.WriteLine("늘어난 메시: "+string.Join(", ",left));
            Assert.AreEqual(meshes,Resources.FindObjectsOfTypeAll<Mesh>().Length,"Mesh");
            Assert.AreEqual(objects,Resources.FindObjectsOfTypeAll<GameObject>().Length,"GameObject");
        }

        // 등진 면은 빠지므로, 남은 꼭짓점이 모두 비춘 장면에도 있는지와 보이는 꼭짓점이 빠짐없는지를 잰다.
        static void Points(IEnumerable<MeshRenderer> parts,Matrix4x4 to,HashSet<Vector3Int> cells,System.Action<Vector3> each)
        {
            foreach (var r in parts)
            {
                var mesh=r.GetComponent<MeshFilter>().sharedMesh;
                var m=to*r.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices)
                {
                    var p=m.MultiplyPoint3x4(v);
                    cells?.Add(Cell(p));
                    each?.Invoke(p);
                }
            }
        }

        // 카메라를 보는 면이 하나라도 통째로 빠진 부품
        static List<string> Missing(Transform root,Matrix4x4 to,HashSet<Vector3Int> rest)
        {
            var eye=Quaternion.Euler(CameraController.Pitch,CameraController.Yaw,0)*Vector3.back;
            var lost=new List<string>();
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled) continue;
                var block=new MaterialPropertyBlock();
                r.GetPropertyBlock(block);
                if (block.HasColor("_BaseColor") && block.GetColor("_BaseColor").a<=.001f) continue;
                var mesh=r.GetComponent<MeshFilter>().sharedMesh;
                var m=r.transform.localToWorldMatrix;
                var v=mesh.vertices.Select(p => m.MultiplyPoint3x4(p)).ToArray();
                var f=mesh.triangles;
                for (int i=0;i<f.Length;i+=3)
                {
                    var out3=Vector3.Cross(v[f[i+1]]-v[f[i]],v[f[i+2]]-v[f[i]]);
                    if (Vector3.Dot(out3.normalized,eye)<.05f) continue;
                    if (Near(rest,to.MultiplyPoint3x4(v[f[i]])) && Near(rest,to.MultiplyPoint3x4(v[f[i+1]])) && Near(rest,to.MultiplyPoint3x4(v[f[i+2]]))) continue;
                    lost.Add(r.transform.parent.name+"/"+r.name);
                    break;
                }
            }
            return lost;
        }

        const float Grid=.005f;
        static Vector3Int Cell(Vector3 p) => Vector3Int.RoundToInt(p/Grid);
        static bool Near(HashSet<Vector3Int> cells,Vector3 p)
        {
            var c=Cell(p);
            for (int x=-1;x<=1;x++) for (int y=-1;y<=1;y++) for (int z=-1;z<=1;z++)
                if (cells.Contains(c+new Vector3Int(x,y,z))) return true;
            return false;
        }

        // ── IT-154 쉬는 모습과 비춘 첫 순간의 자리가 같아 바뀔 때 튀지 않는다 (0.01 이내) ──
        [Test]
        public void IT154_RestMatchesFirstMoment([ValueSource(nameof(Sizes))] string size)
        {
            Use(size);
            line.Resting.KeepReadable=true;
            Fill();
            view.Resize(320,200);
            view.Visible=true;
            var chain=ProcessCatalog.Keys(spec.Method);
            foreach (var n in line.Nodes)
            {
                string id=chain.First(k => ProcessCatalog.Find(k).NodeId==n.StepId);
                var to=n.transform.worldToLocalMatrix;
                Assert.IsTrue(n.Rest.gameObject.activeInHierarchy);
                int rest0=DetailCatalog.RestStage(id);   // 에이징실은 함침 중인 모습으로 쉰다
                view.Show(WorkpieceTimeline.At(chain,chain.IndexOf(id),rest0,0),spec,id,DetailCatalog.For(id)[rest0].Tag,0,Look(id),0);
                line.MirrorWorkpiece(view,spec,id);
                Assert.IsFalse(n.Rest.gameObject.activeInHierarchy,id+" 비추는 동안에는 숨긴다");
                var live=new HashSet<Vector3Int>();
                Points(line.Mirror.Root.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled),to,live,null);
                int off=0,all=0;
                Points(n.Rest.GetComponentsInChildren<MeshRenderer>(true),to,null,p => { all++; if (!Near(live,p)) off++; });
                Assert.Greater(all,100,id);
                Assert.AreEqual(0,off,id+" 다른 자리에 있는 점");
                if (line.Resting.Dropped>.05f) Assert.Fail($"{id} 크기 {line.Resting.Dropped:0.00}인 부품까지 뺌");
                var rest=new HashSet<Vector3Int>();
                Points(n.Rest.GetComponentsInChildren<MeshRenderer>(true).Where(r => !Shade(r)),to,rest,null);
                CollectionAssert.IsEmpty(Missing(line.Mirror.Root,to,rest),id+" 빠진 면");
                line.StopMirror();
                Assert.IsTrue(n.Rest.gameObject.activeInHierarchy,id);
            }
        }

        // ── 쉬는 속도 선택하면 노랗게, 다른 공정을 만들 때는 흐려진다 ──
        [Test]
        public void IT154_RestIsRegistered()
        {
            Use("21700");
            Fill();
            var block=new MaterialPropertyBlock();
            Color Paint(Renderer r) { r.GetPropertyBlock(block); return block.GetColor("_BaseColor"); }
            foreach (var n in line.Nodes)
            {
                Assert.AreEqual(1,n.Rest.GetComponentsInChildren<Renderer>().Count(Shade),n.StepId+" 그림자");
                var parts=n.Rest.GetComponentsInChildren<Renderer>().Where(r => !Shade(r)).ToArray();
                var colors=parts.Select(Paint).ToArray();
                n.SetDimmed(true);
                for (int i=0;i<parts.Length;i++)
                {
                    Assert.AreNotEqual(colors[i],Paint(parts[i]),n.StepId);
                    Assert.AreEqual(colors[i].a,Paint(parts[i]).a,1e-5f);
                }
                n.SetDimmed(false);
                CollectionAssert.AreEqual(colors,parts.Select(Paint).ToArray());
            }
        }
    }
}
