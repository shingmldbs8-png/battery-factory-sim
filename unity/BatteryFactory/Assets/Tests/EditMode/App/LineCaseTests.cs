// 설계 20. 라인 설비의 겉틀: 부품 수, 색 등록, 유리, 신호등과 이웃 설비 간격
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BatteryFactory.App.Tests
{
    public class LineCaseTests
    {
        FactoryLine line;
        bool primitives;

        [SetUp]
        public void Before()
        {
            primitives=WorkModels.ForcePrimitives;
            line=new GameObject("line").AddComponent<FactoryLine>();
        }

        [TearDown]
        public void After()
        {
            WorkModels.ForcePrimitives=primitives;
            Object.DestroyImmediate(line.gameObject);
        }

        static Color Paint(Renderer r)
        {
            var block=new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            return block.GetColor("_BaseColor");
        }

        [TestCase("lami_stack",false)]
        [TestCase("lami_stack",true)]
        [TestCase("stack_fold",false)]
        [TestCase("stack_fold",true)]
        [TestCase("azs",false)]
        [TestCase("azs",true)]
        [TestCase("winding",false)]
        [TestCase("winding",true)]
        [TestCase("winding_tabless",false)]
        [TestCase("winding_tabless",true)]
        public void UT153_Case(string method,bool fallback)
        {
            WorkModels.ForcePrimitives=fallback;
            line.Build(method);
            foreach (var n in line.Nodes)
            {
                string id=n.StepId;
                var parts=n.GetComponentsInChildren<Renderer>(true);
                Assert.LessOrEqual(parts.Length,30,id);
                long triangles=0;
                foreach (var r in parts)
                {
                    Assert.IsTrue(r.sharedMaterial==WorkpieceView.Solid || r.sharedMaterial==WorkpieceView.Glass,id+"/"+r.name);
                    var mesh=r.GetComponent<MeshFilter>().sharedMesh;
                    for (int i=0;i<mesh.subMeshCount;i++) triangles+=(long)mesh.GetIndexCount(i)/3;
                    if (!mesh.name.StartsWith("cyf_line_")) continue;
                    Assert.IsFalse(fallback,mesh.name);
                    Assert.AreSame(mesh,WorkModels.Find(mesh.name));
                    Assert.Less((r.transform.lossyScale-Vector3.one).magnitude,.0001f,mesh.name);
                }
                Assert.LessOrEqual(triangles,6000,id);
                Assert.IsTrue(parts.Any(r => r.name.StartsWith("cyf_line_") && r.name.EndsWith("_white")),id);
                Assert.IsTrue(parts.Any(r => r.name.EndsWith("_glass") && r.sharedMaterial==WorkpieceView.Glass),id);
                foreach (var key in new[] { "tower_red","tower_gold","tower_green","console_blue" })
                    Assert.IsTrue(parts.Any(r => r.name=="cyf_line_"+key),id+"/"+key);
                Assert.AreEqual("cyf_line_tower_green",n.GetComponent<EquipmentAnimator>().Lamp.name,id);
                Assert.Greater(n.Interior.size.x,1,id);
                Assert.Greater(n.Interior.size.y,1,id);
                var box=n.LocalBox;
                box.center+=n.transform.localPosition;
                foreach (var other in line.Nodes)
                {
                    if (n==other) continue;
                    var neighbor=other.LocalBox;
                    neighbor.center+=other.transform.localPosition;
                    Assert.IsFalse(box.Intersects(neighbor),id+"/"+other.StepId);
                }
                Registration(n,parts);
            }
        }

        // 등록이 빠진 부품은 선택과 흐리게 처리에 반응하지 않는다.
        static void Registration(EquipmentNode n,Renderer[] parts)
        {
            var colors=parts.Select(Paint).ToArray();
            var materials=parts.Select(r => r.sharedMaterial).ToArray();
            foreach (System.Action<bool> set in new System.Action<bool>[] { n.SetSelected,n.SetDimmed })
            {
                set(true);
                for (int i=0;i<parts.Length;i++)
                {
                    var c=Paint(parts[i]);
                    Assert.AreNotEqual(colors[i],c,parts[i].name);
                    Assert.AreEqual(colors[i].a,c.a,1e-5f,parts[i].name+" 투명도");
                }
                set(false);
                CollectionAssert.AreEqual(colors,parts.Select(Paint).ToArray());
            }
            n.SetOpened(true);
            int changed=parts.Where((r,i) => r.sharedMaterial!=materials[i]).Count();
            Assert.AreEqual(n.CoverCount,changed,n.StepId);
            n.SetOpened(false);
            CollectionAssert.AreEqual(colors,parts.Select(Paint).ToArray());
            CollectionAssert.AreEqual(materials,parts.Select(r => r.sharedMaterial).ToArray());
        }
    }
}
