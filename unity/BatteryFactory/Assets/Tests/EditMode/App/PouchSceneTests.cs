// 설계 18.5. 일하는 동안 무대에 보이는 모델과 도구의 위치를 검사한다.
using System;
using System.Collections.Generic;
using System.Linq;
using BatteryFactory.Sim;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BatteryFactory.App.Tests
{
    public class PouchSceneTests
    {
        WorkpieceView view;
        bool previous;
        static readonly string[] Methods = { "lami_stack","stack_fold","azs" };
        static readonly float[] Samples = { 0,.124f,.13f,.3f,.47f,.60f,.755f,.83f,.94f,1 };

        static string[] Chain(string method) => new[] { "notching","vacuum_dry",
            method=="azs" ? "zfold" : "lami",
            method=="azs" ? "hotpress" : method=="stack_fold" ? "fold" : "stack","tab_weld" };

        [SetUp]
        public void Before()
        {
            GameSession.Backend.Initialize();
            previous = WorkModels.ForcePrimitives;
        }

        [TearDown]
        public void After()
        {
            WorkModels.ForcePrimitives = previous;
            if (view!=null) Object.DestroyImmediate(view.gameObject);
        }

        void Build(bool fallback)
        {
            WorkModels.ForcePrimitives = fallback;
            view = new GameObject("stage").AddComponent<WorkpieceView>();
            view.Resize(480,300);
            view.Visible = true;
        }

        static WorkpieceSpec Spec(string method,string size)
        {
            var req = new SimulateRequest { StackingMethod = method }.With("nd","sheet_size",size);
            return WorkpieceSpec.From(GameSession.Backend.Simulate(req).Result,req);
        }

        void Show(WorkpieceSpec spec,string id,string tag,float t,VisualParams visual=null)
        {
            var chain = Chain(spec.Method);
            int step = Array.IndexOf(chain,id);
            int k = Array.FindIndex(DetailCatalog.For(id),x=>x.Tag==tag);
            Assert.That(step,Is.GreaterThanOrEqualTo(0),id);
            Assert.That(k,Is.GreaterThanOrEqualTo(0),tag);
            view.Show(WorkpieceTimeline.At(chain,step,k,t),spec,id,tag,t,visual ?? new VisualParams(),.016f);
        }

        MeshFilter[] Active => view.GetComponentsInChildren<MeshFilter>();
        MeshFilter Part(string name) => Active.First(f=>f.name==name);

        static IEnumerable<(string id,string tag)> Stages(string method)
        {
            foreach (string id in Chain(method))
                foreach (var stage in DetailCatalog.For(id)) yield return (id,stage.Tag);
        }

        [Test]
        public void UT130_UniqueModelsInUse()
        {
            Build(false);
            var all = Resources.LoadAll<Mesh>("Models");
            var models = Resources.LoadAll<Mesh>("Models/pouch_frames");
            Assert.IsNotEmpty(models);
            var used = new HashSet<Mesh>();
            foreach (var method in Methods)
            {
                var w = new WorkpieceSpec { Method=method };
                foreach (var (id,tag) in Stages(method))
                {
                    Show(w,id,tag,.6f);
                    foreach (var f in Active) used.Add(f.sharedMesh);
                }
            }
            foreach (var model in models)
            {
                StringAssert.StartsWith("cyf_p",model.name);
                Assert.IsFalse(model.name.StartsWith("cyf_line_"));
                Assert.AreEqual(1,all.Count(m=>m.name==model.name),model.name);
                Assert.IsTrue(used.Contains(model),model.name);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void UT131_StageTriangles(bool fallback)
        {
            Build(fallback);
            foreach (string method in Methods)
            {
                var w = Spec(method,"L");
                w.Layers = 60;
                foreach (var (id,tag) in Stages(method))
                foreach (float t in Samples)
                {
                    Show(w,id,tag,t,new VisualParams { Laser=t<.5f });
                    long count = 0;
                    foreach (var f in Active)
                    {
                        var mesh = f.sharedMesh;
                        for (int j=0;j<mesh.subMeshCount;j++) count += (long)mesh.GetIndexCount(j)/3;
                    }
                    Assert.That(count,Is.InRange(1L,120000L),method+"/"+id+"/"+tag+"/"+t);
                }
            }
        }

        static void RodContact(Transform rod)
        {
            var guide = rod.parent.Find("cyf_pzram/cyf_pzram_black");
            Assert.IsNotNull(guide,rod.parent.name);
            var end = rod.TransformPoint(Vector3.up);
            var housing = guide.GetComponentInChildren<Renderer>();
            Assert.LessOrEqual(Vector3.Distance(end,housing.bounds.ClosestPoint(end)),.01f,rod.parent.name);
            Assert.LessOrEqual(Vector3.Distance(end,guide.position),.01f,rod.parent.name);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void IT130_MountsAndMaterials(bool fallback)
        {
            Build(fallback);
            var steel = Resources.Load<Material>("Materials/StageSteel");
            var paint = Resources.Load<Material>("Materials/StagePaint");
            foreach (string method in Methods)
            foreach (string size in new[] { "S","L" })
            {
                var w = Spec(method,size);
                foreach (var (id,tag) in Stages(method))
                foreach (float t in Samples)
                {
                    Show(w,id,tag,t,new VisualParams { Laser=t>=.4f });
                    Assert.AreEqual(18,view.Cam.farClipPlane,.001f);
                    int frames=0, rods=0;
                    foreach (var f in Active)
                    {
                        if (f.name=="piston") { RodContact(f.transform); rods++; }
                        bool model = f.name.StartsWith("cyf_") || f.transform.parent.name.StartsWith("cyf_") &&
                            f.GetComponent<Renderer>().sharedMaterial!=WorkpieceView.Glass;
                        if (model || IsTool(f.name))
                        {
                            var mat = f.GetComponent<Renderer>().sharedMaterial;
                            Assert.IsTrue(mat==steel || mat==paint,f.transform.parent.name+"/"+f.name);
                            frames++;
                        }
                    }
                    Assert.Greater(frames,0,id);
                    if (tag!="feed" && tag!="dry" && (tag!="notch" || t<.4f))
                        Assert.Greater(rods,0,id+"/"+tag);
                }
            }
        }

        static bool IsTool(string name)
        {
            switch (name)
            {
                case "bar": case "shoe": case "shaft": case "piston": case "hornTip": case "anvil":
                case "shear": case "upperHeat": case "lowerHeat": case "upperRoll": case "lowerRoll":
                case "insulator": case "blade": case "sheetTray": case "ovenSide": case "beltFrame":
                case "leaf": case "finger": return true;
                default: return false;
            }
        }

        //  눈에서 검사점에 이르는 선분이 불투명 삼각형을 지나가는지 본다.
        static bool Blocks(MeshFilter f,Vector3 eye,Vector3 point)
        {
            var r = f.GetComponent<Renderer>();
            if (r.sharedMaterial==WorkpieceView.Glass ||
                !r.bounds.IntersectRay(new Ray(eye,point-eye),out float near) ||
                near>=Vector3.Distance(eye,point)) return false;
            var origin = f.transform.InverseTransformPoint(eye);
            var delta = f.transform.InverseTransformPoint(point)-origin;
            var vertices = f.sharedMesh.vertices;
            var indices = f.sharedMesh.triangles;
            for (int i=0;i<indices.Length;i+=3)
            {
                var a = vertices[indices[i]];
                var ab = vertices[indices[i+1]]-a;
                var ac = vertices[indices[i+2]]-a;
                var p = Vector3.Cross(delta,ac);
                float det = Vector3.Dot(ab,p);
                if (Mathf.Abs(det)<1e-8f) continue;
                var offset = origin-a;
                float u = Vector3.Dot(offset,p)/det;
                if (u<0 || u>1) continue;
                var q = Vector3.Cross(offset,ab);
                float v = Vector3.Dot(delta,q)/det;
                if (v<0 || u+v>1) continue;
                float t = Vector3.Dot(ac,q)/det;
                if (t>0 && t<1) return true;
            }
            return false;
        }

        void Visible(string name,string stage,int side=0)
        {
            var all = Active;
            var eye = view.Cam.transform.position;
            foreach (var f in all.Where(f=>f.name==name && (side==0 || side*f.transform.localPosition.z>0)))
            {
                var points = f.sharedMesh.vertices;
                var triangles = f.sharedMesh.triangles;
                for (int j=0;j<triangles.Length;j+=3)
                {
                    var a = f.transform.TransformPoint(points[triangles[j]]);
                    var b = f.transform.TransformPoint(points[triangles[j+1]]);
                    var c = f.transform.TransformPoint(points[triangles[j+2]]);
                    var center = (a+b+c)/3;
                    if (Vector3.Dot(Vector3.Cross(b-a,c-a),eye-center)<=0) continue;
                    var uv = view.Cam.WorldToViewportPoint(center);
                    if (uv.z<.1f || uv.z>18 || uv.x<.015f || uv.x>.985f || uv.y<.015f || uv.y>.985f) continue;
                    if (!all.Any(o=>o!=f && Blocks(o,eye,center))) return;
                }
            }
            Assert.Fail(stage+"/"+name+"/"+side+" 가림");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void IT131_ExposedFaces(bool fallback)
        {
            Build(fallback);
            foreach (var method in Methods)
            foreach (var size in new[] { "S","L" })
            {
                var w = Spec(method,size);
                foreach (var (id,tag) in Stages(method))
                {
                    // 다른 묶음을 거쳐 새 단계의 카메라 자세를 바로 적용한다.
                    if (id=="notching" || id=="vacuum_dry") Show(w,"tab_weld","lead",1);
                    else Show(w,"notching","feed",1);
                    Show(w,id,tag,.6f);
                    string stage = method+"/"+size+"/"+id+"/"+tag;
                    if (id=="notching" || id=="vacuum_dry")
                    {
                        Visible("sheetFace",stage);
                        if (tag=="notch")
                        {
                            Visible("sheetTab",stage);
                            Show(w,id,tag,.6f,new VisualParams { Laser=false });
                            Visible("sheetTab",stage);
                        }
                    }
                    else if (id=="fold") Visible("unitLayer",stage);
                    else
                    {
                        Visible("layer",stage);
                        if (id=="zfold") Visible("foldWeb",stage);
                        if (id=="lami") Visible("upperRoll",stage);
                        if (id=="tab_weld")
                            foreach (int sign in new[] { -1,1 }) Visible(tag=="lead" ? "lead" : "tab",stage,sign);
                    }
                }
            }
        }

        static Color Tint(MeshFilter f)
        {
            var block = new MaterialPropertyBlock();
            f.GetComponent<Renderer>().GetPropertyBlock(block);
            return block.GetColor("_BaseColor");
        }

        static void Near(Color actual,Color expected)
        {
            for (int i=0;i<4;i++) Assert.AreEqual(expected[i],actual[i],.001f);
        }

        [Test]
        public void IT132_ContactAndConditions()
        {
            Build(false);
            var w = Spec("lami_stack","M");
            var v = new VisualParams { Laser=false,Heat=0 };
            Show(w,"notching","notch",0,v);
            float start = Part("sheetFace").transform.localScale.x;
            Show(w,"notching","notch",.125f,v);
            Assert.AreEqual(start,Part("sheetFace").transform.localScale.x,.0001f);
            Assert.IsTrue(Active.Any(f=>f.name=="piston"));
            Show(w,"notching","notch",.145f,v);
            Assert.Less(Part("sheetFace").transform.localScale.x,start);
            v.Laser = true;
            Show(w,"notching","notch",.125f,v);
            Assert.IsTrue(Active.Any(f=>f.name=="cyf_pzlaser_steel"));
            Assert.IsFalse(Active.Any(f=>f.name=="piston"));
            Show(w,"lami","lami",.64f,v);
            float initial = Part("sepTail").transform.localPosition.z;
            var cool = Tint(Part("upperRoll"));
            v.Heat = 1;
            Show(w,"lami","lami",.75f,v);
            Assert.AreEqual(initial,Part("sepTail").transform.localPosition.z,.0001f);
            Assert.AreEqual(Part("sepTail").GetComponent<Renderer>().bounds.max.y,
                Part("blade").GetComponent<Renderer>().bounds.min.y,.001f);
            Assert.Greater(cool.g,Tint(Part("upperRoll")).g+.001f);
            Show(w,"lami","lami",.79f,v);
            Assert.Less(Part("sepTail").transform.localPosition.z,initial);
            w.Layers = 5;
            w.TolMm = 0;
            Show(w,"stack","stack",1);
            int layers = Active.Count(f=>f.name=="layer");
            Assert.AreEqual(0,Part("layer").transform.localPosition.x,.0001f);
            w.Layers = 60;
            w.TolMm = 1;
            w.Risks[w.Method] = ("misalignment",.8);
            Show(w,"stack","stack",1);
            Assert.Greater(Active.Count(f=>f.name=="layer"),layers);
            Assert.IsTrue(Active.Any(f=>f.name=="layer" && Mathf.Abs(f.transform.localPosition.x)>.01f));
            Assert.IsNotNull(Part("offsetMark"));
            w.Method = "azs";
            v.Heat = 0;
            Show(w,"hotpress","press",.4f,v);
            cool = Tint(Part("upperHeat"));
            v.Heat = 1;
            Show(w,"hotpress","press",.4f,v);
            Assert.Greater(cool.g,Tint(Part("upperHeat")).g+.001f);
            Show(w,"tab_weld","lead",.29f,v);
            Assert.IsFalse(Active.Any(f=>f.name=="spark" || f.name=="weldMark"));
            w.WeldArea = 0;
            Show(w,"tab_weld","lead",.47f,v);
            Assert.IsNotNull(Part("spark"));
            Assert.AreEqual(Part("lead").GetComponent<Renderer>().bounds.max.y,
                Part("hornTip").GetComponent<Renderer>().bounds.min.y,.001f);
            float narrow = Part("weldMark").transform.localScale.x;
            w.WeldArea = 1;
            w.Risks["tab_weld"] = ("weld_damage",.8);
            Show(w,"tab_weld","lead",.47f,v);
            Assert.Greater(Part("weldMark").transform.localScale.x,narrow);
            Near(Tint(Part("weldMark")),new Color(1,.75f,.15f));
            Show(w,"tab_weld","lead",.8f,v);
            Assert.IsFalse(Active.Any(f=>f.name=="spark"));
            Assert.AreEqual(Part("lead").GetComponent<Renderer>().bounds.max.y,
                Part("shear").GetComponent<Renderer>().bounds.min.y,.001f);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void IT133_Redraw(bool fallback)
        {
            Build(fallback);
            var shots = new List<(WorkpieceSpec w,string id,string tag)>();
            foreach (var method in Methods)
            {
                var w = Spec(method,"M");
                foreach (var (id,tag) in Stages(method))
                {
                    Show(w,id,tag,1);
                    shots.Add((w,id,tag));
                }
            }
            var nodes = view.GetComponentsInChildren<Transform>(true);
            var meshes = view.GetComponentsInChildren<MeshFilter>(true).Select(f=>f.sharedMesh).ToArray();
            int count = Resources.FindObjectsOfTypeAll<Mesh>().Length;
            for (int i=0;i<100;i++)
            {
                var shot = shots[i%shots.Count];
                Show(shot.w,shot.id,shot.tag,(i%19)/18f,new VisualParams { Laser=i%2==0 });
            }
            CollectionAssert.AreEqual(nodes,view.GetComponentsInChildren<Transform>(true));
            CollectionAssert.AreEqual(meshes,view.GetComponentsInChildren<MeshFilter>(true).Select(f=>f.sharedMesh).ToArray());
            Assert.AreEqual(count,Resources.FindObjectsOfTypeAll<Mesh>().Length);
        }
    }
}
