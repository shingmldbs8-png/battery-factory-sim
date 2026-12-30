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

        void Show(WorkpieceSpec spec,string id,string tag,float t,VisualParams visual=null,float dt=.016f,string poseTag=null)
        {
            IList<string> chain = Chain(spec.Method);
            if (!chain.Contains(id)) chain = ProcessCatalog.Keys(spec.Method);
            int step = chain.IndexOf(id);
            int k = Array.FindIndex(DetailCatalog.For(id),x=>x.Tag==tag);
            Assert.That(step,Is.GreaterThanOrEqualTo(0),id);
            Assert.That(k,Is.GreaterThanOrEqualTo(0),tag);
            view.Show(WorkpieceTimeline.At(chain,step,k,t),spec,id,tag,t,visual ?? new VisualParams(),dt,poseTag);
        }

        MeshFilter[] Active => view.GetComponentsInChildren<MeshFilter>();
        MeshFilter Part(string name) => Active.First(f=>f.name==name);

        static IEnumerable<(string id,string tag)> Stages(string method)
        {
            foreach (string id in Chain(method).Concat(CellSteps(method)))
                foreach (var stage in DetailCatalog.For(id)) yield return (id,stage.Tag);
        }

        static IEnumerable<string> CellSteps(string method) =>
            ProcessCatalog.Keys(method).SkipWhile(id=>id!=(ProcessCatalog.IsCylinder(method) ? "wetting":"forming"));

        static bool HasDrive(string tag) => tag=="form" || tag=="insert" || tag=="seal" ||
            tag=="vacuum" || tag=="inject" || tag=="evacuate" || tag=="close" || tag=="degas" ||
            tag=="reseal" || tag=="trim" || tag=="grade";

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
                if (w.Discharge.Count==0) w.Discharge.Add(Vector2.one);
                foreach (var (id,tag) in Stages(method))
                foreach (float t in Samples)
                {
                    Show(w,id,tag,t,new VisualParams { Laser=t<.5f });
                    long count = 0, equipment = 0;
                    Transform shell=null, rack=null;
                    if(id=="cycling")
                    {
                        shell=RootNamed("cellBase");
                        rack=RootNamed("charger");
                    }
                    foreach (var f in Active)
                    {
                        var mesh = f.sharedMesh;
                        long faces=0;
                        for (int j=0;j<mesh.subMeshCount;j++) faces += (long)mesh.GetIndexCount(j)/3;
                        count+=faces;
                        if(id=="cycling" && (f.transform.IsChildOf(shell) || f.transform.IsChildOf(rack) || IsTool(f.name)))
                            equipment+=faces;
                    }
                    if(id=="cycling") Assert.That(equipment,Is.InRange(1L,15000L));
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
                    Assert.AreEqual(30,view.Cam.farClipPlane,.001f);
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
                    if (CellSteps(method).Contains(id))
                    {
                        if (HasDrive(tag)) Assert.Greater(rods,0,id+"/"+tag);
                    }
                    else if (tag!="feed" && tag!="dry" && (tag!="notch" || t<.4f))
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
                case "leaf": case "finger": case "sealFace0": case "sealFace1": case "sealFace2":
                case "lastFace": case "resealFace": case "cupPunch": case "trimKnife": case "gasNeedle":
                case "fillTip": case "temperature": case "level": case "leftHem": case "rightHem":
                case "cellTray": case "insulation": case "chargeLight": case "spring": case "canopy":
                case "labelPad": case "lidPad": case "cable": return true;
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
                    if (uv.z<.1f || uv.z>30 || uv.x<.015f || uv.x>.985f || uv.y<.015f || uv.y>.985f) continue;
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
                    if (CellSteps(method).Contains(id))
                    {
                        CellFaces(w,id,tag,stage);
                    }
                    else if (id=="notching" || id=="vacuum_dry")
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

        // 필름을 통해 보는 전극과 전해액은 불투명한 면만 가림으로 센다.
        void CellVisible(IEnumerable<MeshFilter> targets,string message)
        {
            var glass=Resources.Load<Material>("Materials/WorkFilmGlass");
            var all=Active.Where(f=>f.GetComponent<Renderer>().sharedMaterial!=glass).ToArray();
            var eye=view.Cam.transform.position;
            foreach(var f in targets)
            {
                var points=f.sharedMesh.vertices;
                var triangles=f.sharedMesh.triangles;
                for(int i=0;i<triangles.Length;i+=3)
                {
                    var a=f.transform.TransformPoint(points[triangles[i]]);
                    var b=f.transform.TransformPoint(points[triangles[i+1]]);
                    var c=f.transform.TransformPoint(points[triangles[i+2]]);
                    var center=(a+b+c)/3;
                    if (Vector3.Dot(Vector3.Cross(b-a,c-a),eye-center)<=0) continue;
                    var uv=view.Cam.WorldToViewportPoint(center);
                    if(uv.z<.1f || uv.z>30 || uv.x<.015f || uv.x>.985f || uv.y<.015f || uv.y>.985f) continue;
                    if(!all.Any(o=>o!=f && Blocks(o,eye,center))) return;
                }
            }
            Assert.Fail(message+" 가림");
        }

        void CellFaces(WorkpieceSpec w,string id,string tag,string stage)
        {
            void See(string name) => CellVisible(Active.Where(f=>f.name==name),stage+"/"+name);
            if (tag=="form")
            {
                Show(w,id,tag,1);
                See("아래 필름");
                return;
            }
            if (tag=="insert") { See("packLayer"); return; }
            if (tag=="seal") { See("주머니 위"); See("위 필름"); return; }
            if (tag=="vacuum" || tag=="inject" || tag=="evacuate" || tag=="close")
            {
                See("packLayer");
                if (tag=="inject" || tag=="vacuum") See("fillTip");
                if (tag!="vacuum") CellVisible(Active.Where(f=>f.GetComponent<Renderer>().sortingOrder==3),stage);
                return;
            }
            if (tag=="wet") { See("wetTile"); return; }
            if (tag=="shut" || tag=="pump" || tag=="open") See("주머니 위");
            if (tag=="charge" || id=="cycling")
            {
                CellVisible(Active.Where(f=>f.transform.parent.name=="확대" && f.transform.localScale.x<.09f &&
                    f.transform.localScale.y<.09f),stage);
                See("위 필름");
                return;
            }
            if (tag=="load") foreach(int sign in new[] {-1,1}) Visible("cellLead",stage,sign);
            if (tag=="hot" || tag=="age") See("주머니 위");
            if (tag=="degas") See("gasNeedle");
            if (tag=="reseal") { Show(w,id,tag,1); See("seam3"); }
            if (tag=="trim") See("trimKnife");
            if (tag=="edge") { See("seam2"); See("seam3"); }
            if (tag=="grade" || tag=="check")
            {
                Show(w,id,tag,1);
                var extras=Active.Where(f=>f.transform.parent.name=="그래프·검사 부품").ToList();
                CellVisible(extras.Where(f=>Mathf.Abs(f.transform.localScale.y-.016f)<.0001f),stage);
                if (tag=="check")
                {
                    var lights=extras.Where(f=>Mathf.Abs(f.transform.localScale.y-.12f)<.0001f).ToList();
                    Assert.AreEqual(5,lights.Count);
                    foreach(var f in lights) CellVisible(new[] { f },stage);
                }
            }
            See("위 필름");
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
            Assert.AreEqual(start,Part("sheetFace").transform.localScale.x,.0001f);   // 탭을 딸 때는 아직 이어져 있다
            Show(w,"notching","cut",MachineCycle.Of("notching").Tools[0].Touch-.02f,v);
            Assert.AreEqual(start,Part("sheetFace").transform.localScale.x,.0001f);
            Show(w,"notching","cut",MachineCycle.Of("notching").Tools[0].Hold,v);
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

        [Test]
        public void IT132_PouchContactAndConditions()
        {
            Build(false);
            foreach(string size in new[] {"S","L"})
            {
                var w=Spec("lami_stack",size);
                float mid=Mathf.Clamp(w.CellT*WorkpieceView.CellScale*2.2f,.07f,.62f)*.5f+.02f;
                Show(w,"forming","form",.19f);
                Assert.AreEqual(0,Part("아래 필름").sharedMesh.bounds.size.y,.0001f);
                Show(w,"forming","form",.52f);
                Assert.Greater(Part("아래 필름").sharedMesh.bounds.size.y,.01f);
                Assert.AreEqual(.02f,Part("cupPunch").GetComponent<Renderer>().bounds.min.y,.001f);

                var contact=new bool[3];
                var sequence=new List<int>();
                for(int j=0;j<=120;j++)
                {
                    float t=j/120f;
                    Show(w,"insert_seal","seal",t);
                    int touching=0;
                    for(int i=0;i<3;i++)
                    {
                        float phase=t*3-i;
                        var face=Part("sealFace"+i);
                        float gap=face.GetComponent<Renderer>().bounds.min.y-mid;
                        bool down=gap<=.0201f;
                        if (down && !contact[i]) sequence.Add(i);
                        contact[i]=down;
                        if (down) touching++;
                        if (phase<.3f-.0001f) Assert.IsFalse(Active.Any(f=>f.name=="seam"+i));
                        if (phase>.45f) Assert.IsNotNull(Part("seam"+i));
                        Assert.AreEqual(.02f+.55f*(1-(phase>=0 && phase<1 ? MachineCycle.Tool01("insert_seal",phase):0)),gap,.0002f);
                    }
                    Assert.LessOrEqual(touching,1);
                }
                CollectionAssert.AreEqual(new[] {0,1,2},sequence);
                Show(w,"notching","feed",1);
                float previousThickness=w.CellT;
                w.CellT=24;  // 화면용 값. 두께가 가장 크게 보일 때
                Show(w,"formation","load",1);
                foreach(int sign in new[] {-1,1}) Visible("cellLead",size,sign);
                w.CellT=previousThickness;
                var insertion=RootNamed("insertion");
                var pad=RootNamed("packPad");
                var lidDrive=RootNamed("lidDrive");
                for(int j=1;j<=40;j++)
                {
                    Show(w,"insert_seal","insert",.6f+.01f*j);
                    var lid=Part("위 필름").GetComponent<Renderer>().bounds;
                    foreach(var f in Active.Where(f=>f.transform.IsChildOf(insertion) &&
                        !f.transform.IsChildOf(lidDrive) &&
                        (f.name=="piston" || f.transform.IsChildOf(pad) || f.name=="shoe")))
                        Assert.IsFalse(lid.Intersects(f.GetComponent<Renderer>().bounds),f.name);
                }
                for(int j=0;j<=20;j++)
                {
                    Show(w,"trimming","edge",j/20f);
                    foreach(bool left in new[] {true,false})
                    {
                        var strip=Part(left ? "seam2":"seam3").transform;
                        var roll=Part(left ? "leftHem":"rightHem").transform;
                        var offset=strip.InverseTransformPoint(roll.position);
                        Assert.AreEqual(0,offset.x*strip.localScale.x,.0002f);
                        Assert.AreEqual(-(roll.localScale.x+strip.localScale.y)*.5f,offset.y*strip.localScale.y,.0002f);
                        Assert.AreEqual(0,offset.z,.0002f);
                    }
                }
                var visual=new VisualParams { Heat=0,HotHeat=0 };
                Show(w,"insert_seal","seal",.2f,visual);
                var cool=Tint(Part("sealFace0"));
                visual.Heat=1;
                w.Risks["pkg"]=("leak",.8);
                Show(w,"insert_seal","seal",1,visual);
                Assert.Greater(cool.g,Tint(Part("sealFace0")).g+.001f);
                Near(Tint(Part("seam2")),new Color(1,.75f,.15f));
                w.HotDays=0;
                Show(w,"hot_aging","hot",.6f,visual);
                var cold=Tint(Part("cyf_heater_red"));
                visual.HotHeat=1;
                Show(w,"hot_aging","hot",.6f,visual);
                Near(Tint(Part("cyf_heater_red")),cold);
                w.HotDays=1;
                Show(w,"hot_aging","hot",0,visual);
                Near(Tint(Part("cyf_heater_red")),cold);
                Show(w,"hot_aging","hot",.6f,visual);
                var hot=Tint(Part("cyf_heater_red"));
                Assert.Greater(hot.r,cold.r+.001f);
                visual.HotHeat=0;
                Show(w,"hot_aging","hot",.6f,visual);
                Assert.Greater(Tint(Part("cyf_heater_red")).g,hot.g+.001f);
                Show(w,"vacuum_seal","close",.29f);
                Assert.AreEqual(0,view.State[Ce.Close],.0001f);
                Show(w,"vacuum_seal","close",.49f);
                Assert.AreEqual(1,view.State[Ce.Close],.0001f);
                Show(w,"trimming","trim",.52f);
                Assert.AreEqual(0,view.State[Ce.Trim],.0001f);
                Show(w,"trimming","trim",.65f);
                Assert.Greater(view.State[Ce.Trim],0);
                w.Risks["filling"]=("poor_wetting",.8);
                Show(w,"wetting","wet",1);
                Assert.IsTrue(Active.Any(f=>f.name=="wetTile" && Tint(f).r>.95f));
                w.Grade=2;
                w.Qc[2]=false;
                Show(w,"inspection","check",1);
                var extras=RootNamed("그래프·검사 부품").GetComponentsInChildren<MeshFilter>();
                Near(Tint(extras.Single(f=>Mathf.Abs(f.transform.localScale.y-.016f)<.0001f)),new Color(1,.75f,.15f));
                Near(Tint(extras.Single(f=>Mathf.Abs(f.transform.localPosition.z)<.0001f)),new Color(1,.75f,.15f));
            }
        }

        Transform RootNamed(string name) => view.GetComponentsInChildren<Transform>(true).Single(t=>t.name==name);

        [Test]
        public void FirstView()
        {
            foreach(string method in new[] {"winding","winding_tabless","lami_stack"})
            {
                var w=new WorkpieceSpec {Method=method};
                foreach(string id in CellSteps(method))
                foreach(var stage in DetailCatalog.For(id))
                {
                    Build(false);
                    Show(w,id,stage.Tag,.6f,null,0);
                    Assert.IsNotEmpty(Active);
                    Object.DestroyImmediate(view.gameObject);
                }
                Build(false);
                view.ShowFinished(w,0,0,15,1);
                Assert.IsNotEmpty(Active);
                Assert.IsFalse(view.GetComponentsInChildren<Transform>(true).Any(t=>t.name=="그래프·검사 부품"));
                Object.DestroyImmediate(view.gameObject);
            }
        }

        [TestCase("winding")]
        [TestCase("winding_tabless")]
        public void CylinderAfterPouch(string method)
        {
            Build(false);
            var cylinder=new WorkpieceSpec { Method=method };
            cylinder.Discharge.Add(Vector2.one);
            var pouch=Spec("lami_stack","M");
            Show(cylinder,"wetting","wet",.6f,null,0);
            var shared=new[] {RootNamed("확대"),RootNamed("그래프·검사 부품")};
            var original=shared.SelectMany(t=>t.GetComponentsInChildren<MeshFilter>(true))
                .ToDictionary(f=>f,f=>(mesh:f.sharedMesh,mat:f.GetComponent<Renderer>().sharedMaterial));
            Assert.AreEqual(85+66,original.Count);
            var frames=new Dictionary<string,Dictionary<MeshFilter,(Vector3,Quaternion,Vector3,Mesh,Material,Color,Transform)>>();
            var labels=new Dictionary<string,(string,Vector3)[]>();
            for(int pass=0;pass<3;pass++)
            {
                if (pass>0)
                {
                    foreach(string key in CellSteps(pouch.Method))
                    foreach(var stage in DetailCatalog.For(key)) Show(pouch,key,stage.Tag,.6f,null,0);
                    Show(pouch,"stack","stack",.6f,null,0);
                }
                foreach(string key in CellSteps(method))
                foreach(var stage in DetailCatalog.For(key))
                {
                    string id=key+"/"+stage.Tag;
                    Show(cylinder,key,stage.Tag,.6f,null,0);
                    var snapshot=Active.ToDictionary(f=>f,f=>(f.transform.position,f.transform.rotation,f.transform.lossyScale,
                        f.sharedMesh,f.GetComponent<Renderer>().sharedMaterial,Tint(f),f.GetComponent<Renderer>().probeAnchor));
                    if(pass==0)
                    {
                        frames[id]=snapshot;
                        labels[id]=view.Labels.ToArray();
                    }
                    else
                    {
                        CollectionAssert.AreEquivalent(frames[id].Keys,snapshot.Keys,id);
                        CollectionAssert.AreEqual(labels[id],view.Labels,id);
                        foreach(var pair in snapshot)
                        {
                            var before=frames[id][pair.Key];
                            var after=pair.Value;
                            Assert.AreEqual(before.Item1,after.Item1,id);
                            Assert.AreEqual(before.Item2,after.Item2,id);
                            Assert.AreEqual(before.Item3,after.Item3,id);
                            Assert.AreSame(before.Item4,after.Item4,id);
                            Assert.AreSame(before.Item5,after.Item5,id);
                            Near(after.Item6,before.Item6);
                            Assert.AreSame(before.Item7,after.Item7,id);
                        }
                    }
                    foreach(var root in shared)
                    {
                        Assert.AreSame(root,RootNamed(root.name));
                        Assert.AreEqual(root==shared[0] ? 85:66,root.childCount);
                        foreach(var f in root.GetComponentsInChildren<MeshFilter>(true))
                        {
                            Assert.AreSame(original[f].mesh,f.sharedMesh);
                            Assert.AreSame(original[f].mat,f.GetComponent<Renderer>().sharedMaterial);
                            Assert.IsNull(f.GetComponent<Renderer>().probeAnchor);
                        }
                    }
                }
            }
        }

        /// <summary>게임 속 작업물 창(제작 992x944, 작동 과정 보기 494x559)에서 옆으로 긴 장면이 잘리지 않는다.</summary>
        [TestCase(992,944)]
        [TestCase(494,559)]
        public void GameWindowFits(int width,int height)
        {
            Build(false);
            view.Resize(width,height);
            foreach(string size in new[] {"S","M","L"})
            {
                var w=Spec("lami_stack",size);
                if (w.Discharge.Count==0) w.Discharge.Add(Vector2.one);
                foreach(var (id,tag) in new[] {("formation","charge"),("cycling","discharge"),("cycling","recharge")})
                {
                    Show(w,"notching","feed",0,null,0);
                    Show(w,id,tag,1,null,0);
                    foreach(var f in Active.Where(f=>f.transform.parent.name=="확대" || f.transform.parent.name=="그래프·검사 부품" ||
                        f.name=="insulation" || f.name=="cellLead"))
                        Inside(f,size+"/"+id+"/"+tag);
                }
                Show(w,"tab_weld","lead",0,null,0);   // 다른 묶음을 거쳐야 카메라가 바로 제자리로 간다
                Show(w,"notching","transfer",1,null,0);
                var trays=Active.Where(f=>f.name=="sheetTray").ToList();   // 옮긴 낱장이 쌓이는 곳
                Assert.IsNotEmpty(trays);
                foreach(var f in trays) Inside(f,size+"/transfer");
            }
        }

        void Inside(MeshFilter f,string message)
        {
            var b=f.sharedMesh.bounds;
            for(int i=0;i<8;i++)
            {
                var corner=b.center+Vector3.Scale(b.extents,new Vector3((i&1)*2-1,(i&2)-1,(i&4)/2-1));
                var uv=view.Cam.WorldToViewportPoint(f.transform.TransformPoint(corner));
                Assert.That(uv.x,Is.InRange(0f,1f),message+"/"+f.name+" 좌우 잘림");
                Assert.That(uv.y,Is.InRange(0f,1f),message+"/"+f.name+" 위아래 잘림");
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void OtherStagePose(bool fallback)
        {
            Build(fallback);
            view.Resize(360,400);
            foreach(string size in new[] {"S","L"})
            {
                var w=Spec("lami_stack",size);
                foreach(var id in CellSteps(w.Method))
                foreach(var pose in DetailCatalog.For(id))
                foreach(var stage in DetailCatalog.For(id))
                {
                    Show(w,"notching","feed",0);
                    Show(w,id,stage.Tag,.6f,null,0,pose.Tag);
                    var cam=view.Cam;
                    var back=RootNamed("cellBase").Find("cyf_pzbase");
                    Assert.Less(cam.WorldToViewportPoint(back.TransformPoint(new Vector3(0,0,3.31f))).z,30,id);
                    if (stage.Tag=="insert" || stage.Tag=="load" || stage.Tag=="vacuum" ||
                        stage.Tag=="evacuate" || stage.Tag=="degas" || stage.Tag=="trim")
                    {
                        string name=stage.Tag=="insert" || stage.Tag=="vacuum" || stage.Tag=="evacuate" ? "packLayer":"위 필름";
                        CellVisible(Active.Where(f=>f.name==name),id+"/"+pose.Tag);
                    }
                }
            }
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
