// 설계 17.4, 17.5. 파우치 조립과 활성화, 세 가지 적층 방식.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BatteryFactory.App.Tests
{
    public class PouchLineTests
    {
        FactoryLine line;
        bool oldFallback;

        [SetUp]
        public void SetUp()
        {
            oldFallback = WorkModels.ForcePrimitives;
            GameSession.Backend.Initialize();
            line = new GameObject("line").AddComponent<FactoryLine>();
        }

        [TearDown]
        public void TearDown()
        {
            WorkModels.ForcePrimitives = oldFallback;
            Object.DestroyImmediate(line.gameObject);
        }

        EquipmentNode[] Build(string method, bool fallback)
        {
            WorkModels.ForcePrimitives = fallback;
            line.Build(method);
            return new[] { line.Find("nd"),line.Find(method),line.Find("tab_weld"),line.Find("pkg") };
        }

        EquipmentNode[] FinishNodes() => new[] { line.Find("filling"),line.Find("vacuum_seal"),
            line.Find("aging_degassing"),line.Find("formation"),line.Find("grading") };

        EquipmentNode[] BuildFinish(string method,bool fallback)
        {
            Build(method,fallback);
            return FinishNodes();
        }

        static Color Paint(Renderer r)
        {
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            return block.GetColor("_BaseColor");
        }

        static Renderer Part(EquipmentNode n,string key) =>
            n.GetComponentsInChildren<Renderer>(true).Single(r => r.name==key);

        static void Registration(EquipmentNode n,Renderer[] parts)
        {
            var colors = parts.Select(Paint).ToArray();
            var materials = parts.Select(r => r.sharedMaterial).ToArray();
            foreach (System.Action<bool> set in new System.Action<bool>[] {n.SetSelected,n.SetDimmed})
            {
                set(true);
                for (int i=0;i<parts.Length;i++)
                    Assert.AreNotEqual(colors[i],Paint(parts[i]),parts[i].name);
                set(false);
                CollectionAssert.AreEqual(colors,parts.Select(Paint).ToArray());
            }
            n.SetOpened(true);
            int changed = 0;
            for (int i=0;i<parts.Length;i++)
                if (parts[i].sharedMaterial!=materials[i])
                {
                    Assert.AreSame(WorkpieceView.Glass,parts[i].sharedMaterial);
                    Assert.Less(Paint(parts[i]).a,1);
                    changed++;
                }
            Assert.AreEqual(n.CoverCount,changed);
            if (n.StepId=="nd") Assert.Greater(changed,0);
            n.SetOpened(false);
            CollectionAssert.AreEqual(colors,parts.Select(Paint).ToArray());
            CollectionAssert.AreEqual(materials,parts.Select(r => r.sharedMaterial).ToArray());
        }

        static void Stages(string method, EquipmentNode n)
        {
            var anim = n.GetComponent<EquipmentAnimator>();
            var steps = ProcessCatalog.Steps(method).Where(s => s.NodeId==n.StepId).ToArray();
            Assert.IsNotEmpty(steps,n.StepId);
            foreach (var step in steps)
            {
                var stages = DetailCatalog.For(step.Key);
                Assert.IsNotEmpty(stages,step.Key);
                foreach (var stage in stages)
                {
                    var tag = FactoryLine.PartStage(stage.Tag);
                    var motions = anim.Motions.Where(m => m.T!=null && m.Stage==tag &&
                        (m.Kind==MotionKind.Blink ? m.On!=m.Off : m.Amount!=0)).ToArray();
                    string label = step.Key+"/"+stage.Tag;
                    Assert.IsNotEmpty(motions,label);
                    Assert.IsTrue(motions.Any(m => Vector3.Distance(stage.Focus,
                        n.transform.InverseTransformPoint(m.T.position))<=.8f),label);
                }
            }
        }

        void CheckParts(EquipmentNode n,bool fallback,string prefix,int budget,float depth)
        {
            string id = n.StepId;
            var parts = n.GetComponentsInChildren<Renderer>(true);
            Assert.LessOrEqual(parts.Length,60,id);
            long triangles = 0;
            foreach (var r in parts)
            {
                Assert.IsTrue(r.sharedMaterial==WorkpieceView.Solid || r.sharedMaterial==WorkpieceView.Glass,r.name);
                if (!r.name.StartsWith("cyf_line_tower_")) Assert.LessOrEqual(r.bounds.max.y,2.701f,r.name);
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                for (int i=0;i<mesh.subMeshCount;i++) triangles += (long)mesh.GetIndexCount(i)/3;
                if (!mesh.name.StartsWith("cyf_line_")) continue;
                Assert.IsFalse(fallback);
                Assert.AreSame(mesh,WorkModels.Find(mesh.name));
                Assert.Less((r.transform.localScale-Vector3.one).magnitude,.0001f,r.name);
                Assert.Less((r.transform.lossyScale-Vector3.one).magnitude,.0001f,r.name);
            }
            Assert.LessOrEqual(triangles,budget,id);
            Assert.IsTrue(parts.Any(r => r.name.StartsWith(prefix) && r.name.EndsWith("_white")),id);
            Assert.IsTrue(parts.Any(r => r.name.EndsWith("_glass") && r.sharedMaterial==WorkpieceView.Glass),id);
            foreach (var key in new[] {"tower_red","tower_gold","tower_green","console_blue"})
                Assert.IsTrue(parts.Any(r => r.name=="cyf_line_"+key),id+"/"+key);
            var box = n.LocalBox;
            Assert.LessOrEqual(box.size.z-.2f,depth+.301f,id);
            box.center += n.transform.localPosition;
            foreach (var other in line.Nodes.Where(m => m!=n))
            {
                var neighbor = other.LocalBox;
                neighbor.center += other.transform.localPosition;
                Assert.IsFalse(box.Intersects(neighbor),id+"/"+other.StepId);
            }
            Registration(n,parts);
        }

        [TestCase("lami_stack",false)]
        [TestCase("lami_stack",true)]
        [TestCase("stack_fold",false)]
        [TestCase("stack_fold",true)]
        [TestCase("azs",false)]
        [TestCase("azs",true)]
        public void UT120_IT120_LineParts(string method,bool fallback)
        {
            foreach (var n in Build(method,fallback))
            {
                string id = n.StepId;
                float depth = id=="nd" ? 3.9f : id=="tab_weld" ? 2.6f : id=="pkg" ? 2.2f : 2.4f;
                CheckParts(n,fallback,"cyf_line_p",id==method ? 9000 : 6000,depth);
                Stages(method,n);
            }
        }

        [Test]
        public void UT121_AllPouchModelsUsed()
        {
            var models = Resources.LoadAll<Mesh>("Models/pouch_line");
            Assert.IsNotEmpty(models);
            var used = new HashSet<Mesh>();
            foreach (var method in ProcessCatalog.Methods)
                foreach (var node in Build(method,false).Concat(FinishNodes()))
                    foreach (var f in node.GetComponentsInChildren<MeshFilter>(true))
                        used.Add(f.sharedMesh);
            foreach (var mesh in models)
            {
                StringAssert.StartsWith("cyf_line_p",mesh.name);
                Assert.IsTrue(used.Contains(mesh),mesh.name);
            }
        }

        // 정사영 시점부터 바깥을 보는 삼각형의 가운데까지 다른 면이 먼저 닿는지 본다.
        static bool Blocks(Renderer part,Vector3 eye,Vector3 point)
        {
            if (!part.bounds.IntersectRay(new Ray(eye,point-eye),out float hit) ||
                hit>=Vector3.Distance(eye,point)) return false;
            Vector3 from = part.transform.InverseTransformPoint(eye);
            Vector3 delta = part.transform.InverseTransformPoint(point)-from;
            var mesh = part.GetComponent<MeshFilter>().sharedMesh;
            var v = mesh.vertices;
            var t = mesh.triangles;
            for (int j=0;j<t.Length;j+=3)
            {
                Vector3 a = v[t[j]], ab = v[t[j+1]]-a, ac = v[t[j+2]]-a;
                var p = Vector3.Cross(delta,ac);
                float det = Vector3.Dot(ab,p);
                if (Mathf.Abs(det)<1e-8f) continue;
                var offset = from-a;
                float u = Vector3.Dot(offset,p)/det;
                if (u<0 || u>1) continue;
                var q = Vector3.Cross(offset,ab);
                float w = Vector3.Dot(delta,q)/det;
                if (w<0 || u+w>1) continue;
                float d = Vector3.Dot(ac,q)/det;
                if (d>0 && d<1) return true;
            }
            return false;
        }

        static void Visible(EquipmentNode n, string name)
        {
            var part = Part(n,name);
            Assert.IsTrue(part.gameObject.activeInHierarchy,name);
            var opaque = n.GetComponentsInChildren<Renderer>().Where(r => r.sharedMaterial!=WorkpieceView.Glass).ToArray();
            var dir = Quaternion.Euler(CameraController.Pitch,CameraController.Yaw,0)*Vector3.back;
            var mesh = part.GetComponent<MeshFilter>().sharedMesh;
            var v = mesh.vertices;
            var t = mesh.triangles;
            var matrix = part.localToWorldMatrix;
            var blockers = new HashSet<string>();
            for (int j=0;j<t.Length;j+=3)
            {
                var a = matrix.MultiplyPoint3x4(v[t[j]]);
                var b = matrix.MultiplyPoint3x4(v[t[j+1]]);
                var c = matrix.MultiplyPoint3x4(v[t[j+2]]);
                if (Vector3.Dot(Vector3.Cross(b-a,c-a),dir)<=0) continue;
                var point = (a+b+c)/3;
                var eye = point+dir*CameraController.Distance;
                var block = opaque.FirstOrDefault(r => Blocks(r,eye,point+dir*.0001f));
                if (block==null) return;
                blockers.Add(block.name);
            }
            Assert.Fail(n.StepId+"/"+name+" 가림 "+string.Join(", ",blockers));
        }

        static void Pose(EquipmentNode n,float phase)
        {
            foreach (var m in n.GetComponent<EquipmentAnimator>().Motions)
            {
                m.Phase = phase*m.Period;
                EquipmentAnimator.Apply(m);
            }
        }

        // 가로 안내 블록의 중심에서 뒤 끝까지 실제 레일 면과 만나는지 잰다.
        static void CheckSlide(Renderer slide,Renderer rail)
        {
            var bounds = slide.GetComponent<MeshFilter>().sharedMesh.bounds;
            var start = slide.transform.TransformPoint(bounds.center);
            var end = slide.transform.TransformPoint(bounds.center+Vector3.forward*bounds.extents.z);
            Assert.IsTrue(Blocks(rail,start,end+slide.transform.forward*.005f),slide.name);
        }

        [TestCase("lami_stack",false)]
        [TestCase("lami_stack",true)]
        [TestCase("stack_fold",false)]
        [TestCase("stack_fold",true)]
        [TestCase("azs",false)]
        [TestCase("azs",true)]
        public void IT121_WorkSurfacesAndGuides(string method,bool fallback)
        {
            var nodes = Build(method,fallback);
            var settings = new VisualParams { Laser=false,Layers=8 };
            line.ApplyVisuals(_ => settings);
            foreach (var n in nodes)
            {
                line.SetPassing(n.StepId,.60f);
                Pose(n,.36f);
                if (n==nodes[0])
                {
                    Visible(n,"notchPunch");
                    Visible(n,"transferPlate");
                    settings.Laser = true;
                    line.ApplyVisuals(_ => settings);
                    Pose(n,.50f);
                    Visible(n,"beam");
                    settings.Laser = false;
                    line.ApplyVisuals(_ => settings);
                }
                else if (n==nodes[1])
                {
                    if (method!="azs")
                    {
                        Visible(n,"laminationWeb");
                        Visible(n,"heatBand");
                        Visible(n,"knife");
                        if (method=="lami_stack") Visible(n,"stackPickPlate");
                    }
                    else
                    {
                        Visible(n,"leftPickPlate");
                        Visible(n,"rightPickPlate");
                        Visible(n,"hotPress");
                    }
                    Visible(n,"layer6");
                }
                else if (n==nodes[2])
                {
                    Visible(n,"frontHorn");
                    Visible(n,"rearHorn");
                    Visible(n,"frontCutter");
                    Visible(n,"rearCutter");
                }
                else
                {
                    Visible(n,"formPunch");
                    Visible(n,"sealBar");
                }
                var parts = n.GetComponentsInChildren<Renderer>(true);
                var rods = parts.Where(r => r.name.EndsWith("Rod")).ToArray();
                var slides = parts.Where(r => r.name.EndsWith("Slide") ||
                    r.name.EndsWith("PickGuide") || r.name=="transferGuide").ToArray();
                var rail = parts.SingleOrDefault(r => r.name=="cyf_line_pndRail" || r.name=="cyf_line_plamiDrive" ||
                    r.name=="cyf_line_pzRail");
                int count = n==nodes[0] ? 2 : n!=nodes[1] ? 0 : method=="azs" ? 3 : method=="lami_stack" ? 1 : 0;
                Assert.AreEqual(count,slides.Length);
                Assert.AreEqual(n==nodes[0] ? 2 : n==nodes[2] ? 4 : n==nodes[1] ?
                    (method=="azs" ? 3 : method=="stack_fold" ? 1 : 2) : 2,rods.Length,n.StepId);
                foreach (float progress in new[] {0f,1f})
                {
                    line.SetPassing(n.StepId,progress);
                    for (int i=0;i<=100;i++)
                    {
                        Pose(n,i/100f);
                        foreach (var slide in slides) CheckSlide(slide,rail);
                        if (n.StepId=="azs")
                        {
                            var web = parts.Single(r => r.name=="foldWeb").transform;
                            var tail = parts.Single(r => r.name=="foldTail").transform;
                            float gap = Vector3.Distance(web.TransformPoint(Vector3.right*.5f),tail.TransformPoint(Vector3.left*.5f));
                            Assert.LessOrEqual(gap,.005f);
                        }
                        foreach (var rod in rods)
                        {
                            string key = rod.name.Substring(0,rod.name.Length-3);
                            var guide = parts.Single(r => r.name==key+"Guide");
                            var axis = guide.transform.InverseTransformPoint(rod.bounds.center);
                            var bounds = guide.GetComponent<MeshFilter>().sharedMesh.bounds;
                            float dx = Mathf.Max(0,Mathf.Abs(axis.x-bounds.center.x)-bounds.extents.x);
                            float dz = Mathf.Max(0,Mathf.Abs(axis.z-bounds.center.z)-bounds.extents.z);
                            Assert.LessOrEqual(dx*guide.transform.lossyScale.x,.005f,key);
                            Assert.LessOrEqual(dz*guide.transform.lossyScale.z,.005f,key);
                            Assert.LessOrEqual(guide.bounds.min.y-rod.bounds.max.y,.005f,key);
                            Assert.LessOrEqual(rod.bounds.min.y-guide.bounds.max.y,.005f,key);
                            Assert.LessOrEqual(rod.bounds.max.y,2.701f,key);
                        }
                    }
                }
            }
        }

        /// <summary>재질에 넣었다 꺼낸 색은 끝자리가 달라질 수 있어 눈에 안 보이는 차이는 같다고 본다.</summary>
        static void SameColor(Color want,Color got)
        {
            for (int i=0;i<4;i++) Assert.AreEqual(want[i],got[i],.001f,$"{want} / {got}");
        }

        [TestCase("lami_stack",false)]
        [TestCase("lami_stack",true)]
        [TestCase("stack_fold",false)]
        [TestCase("stack_fold",true)]
        [TestCase("azs",false)]
        [TestCase("azs",true)]
        public void IT122_ConditionsAndContact(string method,bool fallback)
        {
            var nodes = Build(method,fallback);
            var nd = nodes[0];
            var stack = nodes[1];
            var weld = nodes[2];
            var pkg = nodes[3];
            var heat = Part(stack,method=="azs" ? "hotPress" : "heatBand");
            var lamp = nd.GetComponent<EquipmentAnimator>().Motions.Single(m => m.Stage=="dry");
            var spark = Part(weld,"frontSpark");
            var bar = Part(pkg,"sealBar");
            var stripe = Part(pkg,"sealLine");
            var cup = Part(pkg,"cup");
            Color? previous = null;
            foreach (bool high in new[] {false,true})
            {
                var v = new VisualParams { Laser=high,Heat=high ? 1 : 0,Layers=high ? 12 : 4,Misalign=high ? 1 : 0 };
                line.ApplyVisuals(_ => v);
                Assert.AreEqual(high,Part(nd,"beam").gameObject.activeInHierarchy);
                Assert.AreEqual(!high,Part(nd,"notchPunch").gameObject.activeInHierarchy);
                var hot = FactoryLine.HeatColor(v.Heat);
                Pose(nd,.1f);
                SameColor(hot,Paint(lamp.Renderer));
                Assert.AreEqual(v.Layers,stack.GetComponentsInChildren<Renderer>().Count(r => r.name.StartsWith("layer")));
                Assert.AreEqual(0,Part(stack,"layer0").transform.localPosition.x,.0001f);
                Assert.AreEqual(.18f*v.Misalign,Part(stack,"layer1").transform.localPosition.x,.0001f);
                Assert.AreEqual(-.18f*v.Misalign,Part(stack,"layer3").transform.localPosition.x,.0001f);
                for (int i=0;i<2;i++)
                {
                    SameColor(FoilLook.Dry(i==0),Paint(Part(stack,"layer"+i)));
                    var tab = Part(stack,"tab"+i);
                    SameColor(FoilLook.Metal(i==0),Paint(tab));
                    Assert.Greater(tab.transform.localPosition.z*(i==0 ? -1 : 1),0);
                }
                SameColor(hot,Paint(heat));
                Pose(weld,.18f);
                Assert.IsFalse(spark.gameObject.activeSelf);
                Pose(weld,.405f);
                Assert.IsTrue(spark.gameObject.activeSelf);
                SameColor(hot,Paint(spark));
                Pose(weld,.72f);
                Assert.IsFalse(spark.gameObject.activeSelf);
                Pose(pkg,.1f);
                float before = cup.transform.localPosition.y;
                Assert.IsFalse(stripe.gameObject.activeSelf);
                Pose(pkg,.55f);
                Assert.AreEqual(.12f,before-cup.transform.localPosition.y,.0001f);
                SameColor(hot,Paint(bar));
                Assert.IsTrue(stripe.gameObject.activeSelf);
                if (previous.HasValue) Assert.AreNotEqual(previous.Value,Paint(stripe));
                previous = Paint(stripe);
            }
        }

        [TestCase("lami_stack",false)]
        [TestCase("lami_stack",true)]
        [TestCase("stack_fold",false)]
        [TestCase("stack_fold",true)]
        [TestCase("azs",false)]
        [TestCase("azs",true)]
        public void UT120_IT120_FinishParts(string method,bool fallback)
        {
            var nodes = BuildFinish(method,fallback);
            foreach (var n in nodes)
            {
                // 충방전기는 기존 트레이가 나오는 자리도 포함한다.
                float depth = n==nodes[3] ? 2.4f : n==nodes[4] ? 1.8f : n==nodes[1] ? 2.2f : 2;
                string prefix = n==nodes[0] ? "cyf_line_open_" : n==nodes[3] ? "cyf_line_charge_" : "cyf_line_p";
                CheckParts(n,fallback,prefix,n==nodes[2] ? 9000 : 6000,depth);
                float front = n==nodes[3] ? -.8f : n==nodes[4] ? -.9f : n==nodes[1] ? -1.1f : -1;
                var shell = n.GetComponentsInChildren<Renderer>(true)
                    .Where(r => r.name.StartsWith(prefix) && r.name.EndsWith("_white"));
                foreach (var panel in shell)
                    Assert.GreaterOrEqual(LocalBounds(n,panel).min.z,front-.001f,panel.name);
                if (n==nodes[1] || n==nodes[2] || n==nodes[3]) Assert.Greater(n.CoverCount,0,n.StepId);
                Stages(method,n);
            }
        }

        // 회전한 월드 상자로는 옆 칼과 바가 겹쳐 보이므로 설비 좌표에서 잰다.
        static Bounds LocalBounds(EquipmentNode n,Renderer part)
        {
            var m = n.transform.worldToLocalMatrix*part.localToWorldMatrix;
            var bounds = part.GetComponent<MeshFilter>().sharedMesh.bounds;
            var box = new Bounds(m.MultiplyPoint3x4(bounds.center),Vector3.zero);
            for (int i=0;i<8;i++)
            {
                var side = new Vector3((i&1)==0 ? -1 : 1,(i&2)==0 ? -1 : 1,(i&4)==0 ? -1 : 1);
                box.Encapsulate(m.MultiplyPoint3x4(bounds.center+Vector3.Scale(side,bounds.extents)));
            }
            return box;
        }

        static void GuideContact(EquipmentNode n,Renderer rod,Renderer guide)
        {
            var axis = LocalBounds(n,rod);
            var block = LocalBounds(n,guide);
            var p = axis.center;
            p.y = Mathf.Clamp(block.center.y,axis.min.y,axis.max.y);
            Assert.LessOrEqual(Vector3.Distance(p,block.ClosestPoint(p)),.005f,rod.name);
            Assert.LessOrEqual(axis.max.y,2.701f,rod.name);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void IT121_FinishGuidesAndClearance(bool fallback)
        {
            var nodes = BuildFinish("lami_stack",fallback);
            foreach (var n in nodes)
            {
                var parts = n.GetComponentsInChildren<Renderer>(true);
                var rods = parts.Where(r => r.name.EndsWith("Rod")).ToArray();
                int count = n==nodes[2] || n==nodes[4] ? 3 : n==nodes[3] ? 0 : 1;
                Assert.AreEqual(count,rods.Length,n.StepId);
                var guides = rods.Select(r => Part(n,r.name.Substring(0,r.name.Length-3)+"Guide")).ToArray();
                var tools = n==nodes[2] ? new[] {"needle","resealBar","trimKnife"}
                    .Select(key => Part(n,key).GetComponentsInChildren<Renderer>()).ToArray() : null;
                var carriage = n==nodes[4] ? Part(n,"cameraGuide") : null;
                var rail = n==nodes[4] ? Part(n,"cameraRail") : null;
                line.SetPassing(n.StepId,.78f);
                for (int i=0;i<=100;i++)
                {
                    Pose(n,i/100f);
                    for (int j=0;j<rods.Length;j++) GuideContact(n,rods[j],guides[j]);
                    if (carriage!=null) GuideContact(n,carriage,rail);
                    if (tools==null) continue;
                    for (int j=0;j<tools.Length;j++)
                    for (int k=j+1;k<tools.Length;k++)
                    foreach (var left in tools[j])
                    foreach (var right in tools[k])
                        Assert.IsFalse(LocalBounds(n,left).Intersects(LocalBounds(n,right)),left.name+"/"+right.name);
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void IT121_FinishVisibility(bool fallback)
        {
            var nodes = BuildFinish("lami_stack",fallback);
            // 평소에 닫힌 문과 창을 그대로 두고도 안이 보인다.
            Visible(nodes[1],"vacuumPouch");
            Visible(nodes[2],"stored4");
            Visible(nodes[3],"chargeCell4");
            void Work(int index,float t,float phase,params string[] names)
            {
                var n = nodes[index];
                line.SetPassing(n.StepId,t);
                Pose(n,phase);
                foreach (var name in names) Visible(n,name);
            }
            Work(0,.49f,.50f,"nozzle","fillPouch","wetWindow","fillGauge");
            Work(1,.76f,.5f,"lastSeal","vacuumPouch");
            Work(2,.22f,.2f,"stored4","heaterLamp");
            Work(2,.51f,.34f,"needle","gasPocket");
            Work(2,.62f,.90f,"resealBar");
            Work(2,.75f,.36f,"trimKnife");
            Work(3,.55f,.2f,"chargeCell4","cyf_line_ppins_steel");
            Work(4,.28f,.5f,"sticker");
            Work(4,.76f,.35f,"camera","probe","cyf_line_plight_steel");
            Work(4,.90f,.5f,"camera");

            // 같은 단계에 표시등도 있는 경우 실제 작업 끝과 소재를 따로 확인한다.
            void Focus(int index,string key,string tag,string name)
            {
                var n = nodes[index];
                var stage = DetailCatalog.For(key).Single(s => s.Tag==tag);
                var target = LocalBounds(n,Part(n,name));
                Assert.LessOrEqual(Vector3.Distance(stage.Focus,target.center),.8f,key+"/"+name);
            }
            Focus(0,"filling","inject","nozzle");
            Focus(1,"vacuum_seal","evacuate","vacuumPouch");
            Focus(1,"vacuum_seal","close","lastSeal");
            Focus(2,"wetting","wet","stored4");
            Focus(2,"hot_aging","hot","stored4");
            Focus(2,"rt_aging","age","stored4");
            Focus(2,"degassing","degas","needle");
            Focus(2,"degassing","reseal","resealBar");
            Focus(2,"trimming","trim","trimKnife");
            Focus(2,"trimming","edge","trimKnife");
            Focus(3,"formation","load","chargeTray");
            Focus(3,"formation","charge","chargeCell4");
            Focus(3,"cycling","discharge","chargeCell7");
            Focus(3,"cycling","recharge","chargeCell4");
            Focus(4,"grading","grade","sticker");
            Focus(4,"inspection","check","camera");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void IT122_FinishConditionsAndFilm(bool fallback)
        {
            var nodes = BuildFinish("lami_stack",fallback);
            var fill = nodes[0];
            var vacuum = nodes[1];
            var age = nodes[2];
            var charge = nodes[3];
            var grade = nodes[4];
            var silver = new Color(.76f,.80f,.85f);
            var names = new[] {"fillPouch","vacuumPouch","stored4","chargeCell4","gradeCell"};
            for (int i=0;i<nodes.Length;i++) SameColor(silver,Paint(Part(nodes[i],names[i])));
            var belts = line.GetComponentsInChildren<ItemMover>().Where(m =>
                m.transform.GetChild(0).name=="셀").ToArray();
            // 마지막 다섯 구간이 성형 뒤의 파우치 컨베이어다.
            Assert.GreaterOrEqual(belts.Length,5);
            var products = belts.Skip(belts.Length-5).SelectMany(m => m.GetComponentsInChildren<Renderer>()).ToArray();
            Assert.AreEqual(13,products.Length);
            foreach (var r in products) SameColor(silver,Paint(r));

            var gauge = Part(fill,"fillGauge").transform;
            var volt = Part(charge,"voltGauge").transform;
            var days = Part(age,"daysGauge").transform;
            foreach (float value in new[] {0f,1f})
            {
                var v = new VisualParams { Fill=value,Heat=value,HotHeat=1-value,Rate=.75f+value,Layers=8 };
                line.ApplyVisuals(_ => v);
                Assert.AreEqual(v.Rate,line.AnimatorOf(fill.StepId).Rate);
                Assert.AreEqual(v.Rate,line.AnimatorOf(charge.StepId).Rate);
                line.SetPassing(fill.StepId,.33f);
                float full = Mathf.Lerp(.1f,.78f,value);
                Assert.AreEqual(full,gauge.localScale.y,.0001f);
                line.SetPassing(fill.StepId,.66f);
                Assert.AreEqual(Mathf.Max(.02f,.1f*full),gauge.localScale.y,.0001f);
                Assert.AreEqual(Mathf.Lerp(.6f,1.9f,value),volt.localScale.y,.0001f);
                Assert.AreEqual(Mathf.Lerp(.2f,1.5f,value),days.localScale.x,.0001f);
                SameColor(FactoryLine.HeatColor(value),Paint(Part(vacuum,"lastSeal")));
                SameColor(FactoryLine.HeatColor(value),Paint(Part(charge,"chargeHeat")));
                line.SetPassing(age.StepId,.22f);
                var hot = FactoryLine.HeatColor(v.HotHeat);
                SameColor(hot,Paint(Part(age,"heaterLamp")));
                SameColor(Color.Lerp(silver,hot,.6f),Paint(Part(age,"stored4")));
                Pose(age,.1f);
                SameColor(FactoryLine.HeatColor(value),Paint(line.AnimatorOf(age.StepId)
                    .Motions.First(m => m.Stage=="age").Renderer));
                line.SetPassing(age.StepId,.33f);
                SameColor(silver,Paint(Part(age,"stored4")));
            }

            line.SetPassing(vacuum.StepId,0);
            var pouch = Part(vacuum,"vacuumPouch");
            float high = pouch.bounds.size.y;
            line.SetPassing(vacuum.StepId,.5f);
            Assert.Less(pouch.bounds.size.y,high);
            Pose(vacuum,.2f);
            Assert.IsFalse(Part(vacuum,"lastLine").gameObject.activeSelf);
            Pose(vacuum,.5f);
            Assert.IsTrue(Part(vacuum,"lastLine").gameObject.activeSelf);
            Assert.AreEqual(pouch.bounds.max.y,Part(vacuum,"lastSeal").bounds.min.y,.005f);

            line.SetPassing(age.StepId,.53f);
            var pocket = Part(age,"gasPocket");
            Pose(age,.34f);
            Assert.IsTrue(Part(age,"gasHole").gameObject.activeSelf);
            float inflated = pocket.bounds.size.y;
            Pose(age,.91f);
            Assert.Less(pocket.bounds.size.y,inflated);
            Assert.IsTrue(Part(age,"gasSeam").gameObject.activeSelf);
            line.SetPassing(age.StepId,.74f);
            Pose(age,.37f);
            float before = pocket.bounds.center.y;
            Pose(age,.60f);
            Assert.IsTrue(pocket.gameObject.activeSelf);
            Assert.Less(pocket.bounds.center.y,before);
            Pose(age,.75f);
            Assert.IsFalse(pocket.gameObject.activeSelf);

            line.SetPassing(charge.StepId,.05f);
            Assert.IsTrue(Part(charge,"chargeCell0").gameObject.activeSelf);
            Assert.IsFalse(Part(charge,"chargeCell8").gameObject.activeSelf);
            Pose(charge,.1f);
            SameColor(new Color(.30f,.90f,.40f),Paint(Part(charge,"slotLamp4")));
            SameColor(new Color(.35f,.65f,1),Paint(Part(charge,"slotLamp7")));
            var cell = Part(charge,"chargeCell4");
            line.SetPassing(charge.StepId,.6f);
            var charged = Paint(cell);
            line.SetPassing(charge.StepId,.8f);
            Assert.Greater(Paint(cell).r,charged.r);
            line.SetPassing(charge.StepId,1);
            SameColor(charged,Paint(cell));
            var label = Part(grade,"gradeLabel");
            line.SetPassing(grade.StepId,0);
            Assert.AreEqual(1.3f,Part(grade,"gradeCell").transform.localPosition.x,.0001f);
            line.SetPassing(grade.StepId,.30f);
            Assert.IsFalse(label.gameObject.activeSelf);
            line.SetPassing(grade.StepId,1);
            Assert.IsTrue(label.gameObject.activeSelf);
            Assert.AreEqual(-1.2f,label.transform.localPosition.x,.0001f);
        }
    }
}
