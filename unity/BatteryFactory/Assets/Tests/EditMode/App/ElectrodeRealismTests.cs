// 설계 16.4, 16.5. 실제 무대에 놓인 띠의 단면과 도구의 접촉 위치를 잰다.
using System;
using System.Linq;
using BatteryFactory.Sim;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BatteryFactory.App.Tests
{
    public class ElectrodeRealismTests
    {
        WorkpieceView view;
        bool force;

        [SetUp]
        public void SetUp()
        {
            GameSession.Backend.Initialize();
            force = WorkModels.ForcePrimitives;
            WorkModels.ForcePrimitives = false;
        }

        [TearDown]
        public void TearDown()
        {
            WorkModels.ForcePrimitives = force;
            if (view != null) Object.DestroyImmediate(view.gameObject);
        }

        void Build(bool fallback = false)
        {
            WorkModels.ForcePrimitives = fallback;
            view = new GameObject("stage").AddComponent<WorkpieceView>();
            view.Resize(480,300);
            view.Visible = true;
        }

        void Show(string id, string tag, float t, WorkpieceSpec spec = null, VisualParams visual = null, float dt = 0)
        {
            int k = Array.FindIndex(DetailCatalog.For(id), d => d.Tag == tag);
            Assert.GreaterOrEqual(k,0,id+"/"+tag);
            string[] chain = id.EndsWith(".slit") ? new[] { id.Replace(".slit",".press"), id } : new[] { id };
            var state = WorkpieceTimeline.At(chain,chain.Length-1,k,t);
            view.Show(state,spec ?? new WorkpieceSpec(),id,tag,t,visual ?? new VisualParams(),dt);
        }

        MeshFilter[] Active => view.GetComponentsInChildren<MeshFilter>();
        Mesh MeshOf(string name) => Active.Single(f => f.name == name).sharedMesh;
        static void Near(float actual, float expected) => Assert.AreEqual(expected,actual,expected*.01f);
        static int Stations(Mesh mesh) => ((int)mesh.GetIndexCount(0)-12)/24+1;

        // 띠의 첫 8개 점은 양 끝의 뚜껑이다. 그 뒤의 단면은 휘어진 구간에서도 법선 방향으로 잰다.
        static void CheckRibbon(Mesh mesh, float expected)
        {
            var p = mesh.vertices;
            int n = Stations(mesh);
            Assert.Greater(n,1);
            for (int j = 0; j < n; j++)
            {
                int i = 8+j*8;
                Near(Vector3.Distance(p[i],p[i+3]),expected);
                Near(Vector3.Distance(p[i+1],p[i+2]),expected);
            }
        }

        static void Contact(Vector3 a, Vector3 b)
        {
            Assert.AreEqual(a.x,b.x,.00005f);
            Assert.AreEqual(a.y,b.y,.00005f);
        }

        [TestCase(true,.0099f,.0099f)]
        [TestCase(false,.008f,.008f)]
        public void UT110_ThicknessAndPressContact(bool cat, float coating, float slit)
        {
            Build();
            Near(FoilLook.Coating(cat),coating);
            Near(FoilLook.Slit(cat),slit);
            Near(FoilLook.Sheet,.008f);
            Near(FoilLook.Stack(.046f),.0046f);
            Near(FoilLook.Line,.012f);
            string prefix = cat ? "cathode." : "anode.";
            Show(prefix+"coating","gauge",.85f);
            CheckRibbon(MeshOf("coating_foil"),coating);
            Show(prefix+"slit","slit",.95f);
            foreach (string name in new[] { "압착 전 띠", "압착 뒤 띠", "띠 앞", "띠 뒤" })
            {
                Mesh metal = MeshOf(name+" 호일");
                CheckRibbon(metal,slit);
                var foil = metal.vertices;
                var upper = MeshOf(name+" 위 코팅").vertices;
                var lower = MeshOf(name+" 아래 코팅").vertices;
                for (int j = 0; j < Stations(metal); j++)
                {
                    int i = 8+j*8;
                    Contact(foil[i],upper[i+3]);
                    Contact(foil[i+3],lower[i]);
                }
            }
            CheckRibbon(MeshOf("자투리 앞"),slit);
            CheckRibbon(MeshOf("자투리 뒤"),slit);
        }

        static float Thickness(MeshFilter f) => f.sharedMesh.bounds.size.y*f.transform.localScale.y;

        [Test]
        public void UT110_SheetsTabsAndLineUseDisplayedThickness()
        {
            Build();
            Show("notching","feed",1);
            var sheets = Active.Where(f => Mathf.Abs(f.transform.localScale.z-1.106f)<.0001f ||
                Mathf.Abs(f.transform.localScale.z-.30f)<.0001f).ToArray();
            Assert.GreaterOrEqual(sheets.Length,12);
            foreach (var f in sheets) Near(Thickness(f),.008f);
            Show("stack","stack",1);
            var layers = Active.Where(f => Mathf.Abs(f.transform.localScale.z-.32f)<.0001f &&
                f.transform.localScale.y < .02f).ToArray();
            Assert.IsNotEmpty(layers);
            foreach (var tab in layers) Near(Thickness(tab),.0046f);
            var foils = Active.Where(f => f.transform.localScale.z > .5f && Thickness(f) < .01f).ToArray();
            Assert.AreEqual(layers.Length,foils.Length);
            foreach (var foil in foils) Near(Thickness(foil),.0046f);
            foreach (string id in new[] { "cyl_tab", "cyl_notch" })
            {
                var w = new WorkpieceSpec { Method = id == "cyl_tab" ? "winding" : "winding_tabless" };
                Show(id,id == "cyl_tab" ? "weld" : "notch",.6f,w);
                var web = Active.Where(f => Mathf.Abs(f.transform.localScale.x-3.28f)<.0001f &&
                    Mathf.Abs(f.transform.localScale.z-.72f)<.0001f && f.transform.localPosition.y < .35f).ToArray();
                Assert.AreEqual(2,web.Length);
                foreach (var f in web)
                {
                    Near(Thickness(f),.008f);
                    Assert.AreEqual(.35f,f.transform.localPosition.y+Thickness(f)*.5f,.0001f);
                }
                foreach (var anvil in view.GetComponentsInChildren<Transform>().Where(t => t.name == "cyf_anvil"))
                    Assert.AreEqual(.342f,anvil.localPosition.y,.0001f);
                Assert.AreEqual(4,Active.Count(f => f.name == "foil_rings"));
            }
            var go = new GameObject("line");
            try
            {
                var line = go.AddComponent<FactoryLine>();
                line.Build("winding");
                foreach (string id in new[] { "cathode.coating","anode.coating" })
                {
                    var foil = line.Find(id).GetComponentsInChildren<MeshFilter>().Single(f =>
                        Mathf.Abs(f.transform.localPosition.x+2.375f)<.0001f && Mathf.Abs(f.transform.localScale.z-1.2f)<.0001f);
                    Near(Thickness(foil),.012f);
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void UT111_DryRatioAndContact(bool cat)
        {
            Build();
            var w = new WorkpieceSpec();
            string id = cat ? "cathode.coating" : "anode.coating";
            foreach (float dry in new[] { 60f,95f,130f })
            {
                w.DryC = w.DryA = dry;
                Show(id,"gauge",1,w);
                var foil = MeshOf("coating_foil");
                var coat = MeshOf("coating_dry");
                var a = foil.vertices;
                var b = coat.vertices;
                // 측정 구간은 수평이고, 호일 앞끝은 이미 견인 롤을 지난다.
                float top = a.Take(8+Stations(foil)*8).Max(p => p.y);
                float h = Vector3.Distance(b[8],b[11]);
                float metal = Vector3.Distance(a[8],a[11]);
                Near(h,dry*.00066f);
                if (cat) Near(metal/h,(float)Consts.Cell["al_foil_um"]/dry);
                else Near(metal,.008f);
                Assert.AreEqual(top,b[11].y,.00005f);
                Assert.AreEqual(top,MeshOf("coating_wet").vertices[11].y,.00005f);
                foreach (var zone in Active.Where(f => f.name=="drying_layer"))
                    Assert.AreEqual(top,zone.sharedMesh.bounds.min.y,.00005f);
                // 견인 롤에서 감김 롤까지 휘어지는 구간도 같은 법선의 양쪽 면을 대조한다.
                Show(id,"rewind",.25f,w);
                foil = MeshOf("coating_foil");
                coat = MeshOf("coating_dry");
                a = foil.vertices;
                b = coat.vertices;
                int count = 0;
                for (int i = Stations(coat)-1, j = Stations(foil)-1; i >= 0 && b[8+8*i+3].x > 2.021f; i--,j--)
                {
                    Contact(a[8+8*j],b[8+8*i+3]);
                    count++;
                }
                Assert.Greater(count,10);
                // 코터를 나온 한 면의 두께를 압착 전의 한 면과 직접 비교한다.
                Show(cat ? "cathode.press" : "anode.press","press",.6f,w);
                var incoming = MeshOf("압착 전 띠 위 코팅").vertices;
                Near(Vector3.Distance(incoming[8],incoming[11]),h);
            }
        }

        // 원통형 무대와 같이 시점과 검사점 사이의 삼각형을 직접 찾는다.
        static bool Blocks(Renderer r, Vector3 eye, Vector3 point)
        {
            var ray = new Ray(eye,point-eye);
            if (!r.bounds.IntersectRay(ray,out float hit) || hit >= Vector3.Distance(eye,point)) return false;
            var origin = r.transform.InverseTransformPoint(eye);
            var delta = r.transform.InverseTransformPoint(point)-origin;
            var mesh = r.GetComponent<MeshFilter>().sharedMesh;
            var vertices = mesh.vertices;
            var indices = mesh.triangles;
            for (int i = 0; i < indices.Length; i+=3)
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

        void Visible(Vector3 local, string tag)
        {
            var point = view.transform.TransformPoint(local);
            var screen = view.Cam.WorldToViewportPoint(point);
            Assert.That(screen.z,Is.InRange(.1f,18f),tag);
            Assert.That(screen.x,Is.InRange(.01f,.99f),tag);
            Assert.That(screen.y,Is.InRange(.01f,.99f),tag);
            var rig = view.GetComponentsInChildren<Transform>().Single(t => t.name == "cyf_coater");
            foreach (var part in rig.GetComponentsInChildren<Renderer>())
                Assert.IsFalse(Blocks(part,view.Cam.transform.position,point),tag+"/"+part.name);
        }

        void CheckLip()
        {
            var lip = view.GetComponentsInChildren<Transform>().Single(t => t.name == "cyf_eldie_steel");
            var f = lip.GetComponentInChildren<MeshFilter>();
            var first = MeshOf("coating_wet").vertices[8];
            var local = f.transform.InverseTransformPoint(view.transform.TransformPoint(first));
            float distance = f.sharedMesh.vertices.Min(p => Vector2.Distance(p,local));
            Assert.Less(distance,.005f,"다이 끝과 젖은 코팅의 시작 위치");
        }

        [TestCase(false,true)]
        [TestCase(false,false)]
        [TestCase(true,true)]
        [TestCase(true,false)]
        public void IT110_FiveStages(bool fallback, bool cat)
        {
            Build(fallback);
            if (!fallback) Assert.IsNotNull(WorkModels.Find("cyf_eldie_steel"));
            string id = cat ? "cathode.coating" : "anode.coating";
            var w = new WorkpieceSpec();
            float foil = FoilLook.Coating(cat), wet = w.WetUm(cat)*.00066f, dry = w.DryUm(cat)*.00066f;
            foreach (string tag in new[] { "unwind","die","dry","gauge","rewind" })
            {
                // 단계마다 카메라가 그 단계의 자세에서 시작하게 한다.
                Show("cathode.mixing","stir",.5f);
                Show(id,tag,.72f,w);
                var objects = view.GetComponentsInChildren<Transform>(true);
                var meshes = view.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh).ToArray();
                switch (tag)
                {
                    case "unwind":
                        Assert.IsFalse(Active.Any(f => f.name=="coating_wet"));
                        Visible(new Vector3(-1.45f,1.25f+foil,-.50f),tag);
                        break;
                    case "die":
                        CheckLip();
                        Visible(new Vector3(-1.48f,1.25f+foil+wet,-.48f),tag);
                        break;
                    case "dry":
                        CheckLip();
                        Visible(new Vector3(-.55f,1.25f+foil+Mathf.Lerp(wet,dry,1f/6f),-.43f),tag);
                        break;
                    case "gauge":
                        CheckLip();
                        Visible(new Vector3(1.62f,1.25f+foil+dry,0),tag);
                        break;
                    case "rewind":
                        Visible(new Vector3(2.02f,1.25f+foil+dry,-.44f),tag);
                        break;
                }
                foreach (float t in new[] { 0f,.42f,.84f,1f })
                {
                    Show(id,tag,t,w,null,.016f);
                    var active = Active;
                    Assert.LessOrEqual(active.Sum(f => (long)f.sharedMesh.GetIndexCount(0)/3),120000,tag);
                    Assert.LessOrEqual(active.Where(f => f.name.StartsWith("coating_") || f.name=="drying_layer")
                        .Sum(f => (long)f.sharedMesh.GetIndexCount(0)/3),16000,tag);
                    CollectionAssert.AreEqual(objects,view.GetComponentsInChildren<Transform>(true));
                    CollectionAssert.AreEqual(meshes,view.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh).ToArray());
                }
            }
        }

        Transform Part(string name) => view.GetComponentsInChildren<Transform>().Single(p => p.name==name);

        // 실제 메시에서 고른 여러 점 중 앞에서 보이는 점이 있어야 한다.
        void Exposed(MeshFilter target, string tag, Transform skip=null)
        {
            var camera = view.Cam;
            var obstacles = Active.Where(f => f!=target && (skip==null || !f.transform.IsChildOf(skip)))
                .Select(f => f.GetComponent<Renderer>()).Where(r => r.sharedMaterial!=WorkpieceView.Glass).ToArray();
            var mesh = target.sharedMesh;
            var vertices = mesh.vertices;
            var indices = mesh.triangles;
            Assert.IsNotEmpty(indices,tag);
            int visible = 0;
            // 꼭짓점은 옆 부품에 묻히기 쉬워 삼각형의 가운데를 고른다.
            int faces = indices.Length/3;
            for (int i=0;i<faces;i+=Math.Max(1,faces/96))
            {
                var point = target.transform.TransformPoint(
                    (vertices[indices[3*i]]+vertices[indices[3*i+1]]+vertices[indices[3*i+2]])/3);
                var screen = camera.WorldToViewportPoint(point);
                if (screen.z<.1f || screen.z>18 || screen.x<.015f || screen.x>.985f || screen.y<.015f || screen.y>.985f) continue;
                if (!obstacles.Any(r => Blocks(r,camera.transform.position,point)) && ++visible>=3) return;
            }
            Assert.Fail(tag+"/"+target.name+" 가림");
        }

        void CheckRedraw(string id, string tag)
        {
            var all = view.GetComponentsInChildren<Transform>(true);
            var meshes = view.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh).ToArray();
            foreach (float t in new[] { 0f,.15f,.42f,.84f,1f })
            {
                Show(id,tag,t,null,new VisualParams { Wear=1, RiskId="agglomeration", RiskScore=.8 },.016f);
                Assert.LessOrEqual(Active.Sum(f => (long)f.sharedMesh.GetIndexCount(0)/3),120000,id+"/"+tag);
                CollectionAssert.AreEqual(all,view.GetComponentsInChildren<Transform>(true));
                CollectionAssert.AreEqual(meshes,view.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh).ToArray());
            }
        }

        static readonly string[] MixTags = { "feed","solvent","stir","degas","discharge" };

        [TestCase(false,true)]
        [TestCase(false,false)]
        [TestCase(true,true)]
        [TestCase(true,false)]
        public void IT110_MixerStages(bool fallback, bool cat)
        {
            Build(fallback);
            string id = cat ? "cathode.mixing" : "anode.mixing";
            foreach (string tag in MixTags)
            {
                Show("cathode.coating","die",.5f);
                float stageFar = view.Cam.farClipPlane;
                Show(id,tag,.62f);
                string product = tag=="feed" ? "active_powder" : tag=="solvent" ? "solvent_jet" :
                    tag=="discharge" ? "slurry_stream" : "mix_liquid";
                Assert.AreEqual(stageFar,view.Cam.farClipPlane,"다른 전극 무대와 같은 카메라 설정");
                Exposed(Active.Single(f => f.name==product),tag);
                if (tag=="stir")
                {
                    Show(id,tag,.25f);
                    foreach (var tool in Part("spindles").Cast<Transform>())
                        Exposed(tool.GetComponentInChildren<MeshFilter>(),tag,tool);
                }
                CheckRedraw(id,tag);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MixerClearanceAndLift(bool fallback)
        {
            Build(fallback);
            const string id = "cathode.mixing";
            float? last = null;
            foreach (string tag in MixTags)
            {
                Show(id,tag,0);
                var bowl = Part("bowl");
                if (last.HasValue) Assert.AreEqual(last.Value,bowl.localPosition.y,.0001f,tag);
                Show(id,tag,1);
                last = bowl.localPosition.y;
            }
            Show(id,"stir",.15f);
            Assert.AreEqual(last.Value,Part("bowl").localPosition.y,.0001f);
            float rim = Part("cyf_mixrim").GetComponentsInChildren<Renderer>().Max(r => r.bounds.max.y);
            float lid = Part("cyf_mixlid").GetComponentsInChildren<Renderer>().Min(r => r.bounds.min.y);
            Assert.AreEqual(lid,rim,.001f);

            // 실제 점의 최대 회전 반지름으로 모든 자전 각도에서의 최소 틈을 구한다.
            var tools = Part("spindles").Cast<Transform>().ToArray();
            Assert.AreEqual(3,tools.Length);
            var radii = tools.Select(tool => tool.GetComponentsInChildren<MeshFilter>().SelectMany(f =>
                f.sharedMesh.vertices.Select(p => tool.InverseTransformPoint(f.transform.TransformPoint(p))))
                .Max(p => new Vector2(p.x,p.z).magnitude)).ToArray();
            var wall = Part("bowl_wall").GetComponent<Renderer>();
            float inner = wall.bounds.extents.x*Mathf.Cos(Mathf.PI/20);
            for (int frame=0;frame<=72;frame++)
            {
                Show(id,"stir",.5f,null,null,5f/84f);
                for (int j=0;j<tools.Length;j++)
                {
                    var p = tools[j].position-wall.bounds.center;
                    Assert.Greater(inner-new Vector2(p.x,p.z).magnitude-radii[j],0);
                    for (int k=0;k<j;k++)
                        Assert.Greater(Vector3.Distance(tools[j].position,tools[k].position)-radii[j]-radii[k],0);
                }
            }
        }

        [Test]
        public void IT112_MixerSpeedSolidsAndLumps()
        {
            Build();
            const string id = "anode.mixing";
            var v = new VisualParams { Thickness=0 };
            Show(id,"stir",.88f,null,v);
            var blade = Part("spindles").GetChild(0);
            var disc = Part("cyf_mixdisc");
            var start = blade.localRotation;
            var discStart = disc.localRotation;
            Show(id,"stir",.88f,null,v,.05f);
            float angle = Quaternion.Angle(start,blade.localRotation);
            Assert.Greater(Quaternion.Angle(discStart,disc.localRotation),angle);
            v.Rate = 2;
            Show(id,"stir",.88f,null,v);
            start = blade.localRotation;
            Show(id,"stir",.88f,null,v,.05f);
            Near(Quaternion.Angle(start,blade.localRotation),angle*2);
            var liquid = Part("mix_liquid").GetComponent<Renderer>();
            var color = Properties(liquid).GetColor("_BaseColor");
            var height = liquid.bounds.size.y;
            Assert.IsFalse(Active.Any(f => f.name=="agglomeration"));
            v.Thickness=1;
            v.RiskId="agglomeration";
            v.RiskScore=.8;
            Show(id,"stir",.88f,null,v);
            Assert.Less(liquid.bounds.size.y,height);
            Assert.Less(Properties(liquid).GetColor("_BaseColor").grayscale,color.grayscale);
            Assert.AreSame(WorkpieceView.Solid,liquid.sharedMaterial);
            Assert.IsTrue(Active.Any(f => f.name=="agglomeration"));
            start = blade.localRotation;
            Show(id,"degas",.6f,null,v,.1f);
            Assert.AreEqual(start,blade.localRotation);
        }

        [TestCase(false,true)]
        [TestCase(false,false)]
        [TestCase(true,true)]
        [TestCase(true,false)]
        public void IT110_PressAndSlitStages(bool fallback, bool cat)
        {
            Build(fallback);
            foreach (string tag in new[] { "feed","press","slit","rewind" })
            {
                string id = (cat ? "cathode." : "anode.")+(tag=="feed" || tag=="press" ? "press" : "slit");
                Show("cathode.coating","unwind",.3f);
                Show(id,tag,.65f);
                if (tag=="rewind")
                {
                    var rolls = view.GetComponentsInChildren<Transform>()
                        .Where(p => p.name=="wound_roll" && p.localPosition.x>0).ToArray();
                    Assert.AreEqual(2,rolls.Length);
                    foreach (var roll in rolls) Exposed(roll.GetComponentInChildren<MeshFilter>(),tag);
                }
                else
                {
                    string product = tag=="feed" ? "압착 전 띠 위 코팅" : tag=="press" ? "압착 뒤 띠 위 코팅" : "띠 앞 위 코팅";
                    Exposed(Active.Single(f => f.name==product),tag);
                    if (tag=="press")
                    {
                        var point = view.transform.TransformPoint(new Vector3(SlitLayout.NipX,SlitLayout.WebY,-SlitLayout.HalfWeb));
                        foreach (var r in Part("cyf_pressline").GetComponentsInChildren<Renderer>())
                            Assert.IsFalse(Blocks(r,view.Cam.transform.position,point),r.name);
                    }
                }
                CheckRedraw(id,tag);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void HydraulicRodsFollowBothBearings(bool fallback)
        {
            Build(fallback);
            float previous = 0;
            foreach (float thickness in new[] { 45f,65f,90f })
            {
                Show("cathode.press","press",.8f,new WorkpieceSpec { PressC=thickness });
                var parts = view.GetComponentsInChildren<Transform>();
                var rods = parts.Where(p => p.name=="hydraulic_rod").OrderBy(p => p.position.z).ToArray();
                var blocks = parts.Where(p => p.name=="bearing_block" && p.localPosition.y>SlitLayout.WebY)
                    .OrderBy(p => p.position.z).ToArray();
                Assert.AreEqual(2,rods.Length);
                Assert.AreEqual(2,blocks.Length);
                for (int i=0;i<2;i++)
                {
                    var rod = rods[i].GetComponentInChildren<Renderer>().bounds;
                    var block = blocks[i].GetComponentInChildren<Renderer>().bounds;
                    Assert.AreEqual(block.max.y,rod.min.y,.005f);
                    Assert.AreEqual(block.center.x,rod.center.x,.005f);
                    Assert.AreEqual(block.center.z,rod.center.z,.005f);
                    Assert.AreEqual(2.119f,rod.max.y,.005f);
                }
                Assert.Greater(blocks[0].localPosition.y,previous);
                previous = blocks[0].localPosition.y;
            }
        }

        [Test]
        public void IT112_KnifeWearAndParticleCracks()
        {
            Build();
            var v = new VisualParams();
            Color Tint(string name) => Properties(view.GetComponentsInChildren<Transform>()
                .First(p => p.name==name).GetComponentInChildren<Renderer>()).GetColor("_BaseColor");
            Show("cathode.slit","slit",.8f,null,v);
            var clean = Tint("knife_upper");
            var coat = Tint("압착 뒤 띠 위 코팅");
            Assert.IsFalse(view.SlitBurr);
            v.Wear=1;
            v.RiskId="particle_crack";
            v.RiskScore=.8;
            Show("cathode.slit","slit",.8f,null,v);
            Assert.AreNotEqual(clean,Tint("knife_upper"));
            Assert.AreNotEqual(coat,Tint("압착 뒤 띠 위 코팅"));
            Assert.IsTrue(view.SlitBurr);
            Assert.IsTrue(Active.Any(f => f.name=="버" && f.sharedMesh.GetIndexCount(0)>0));
        }

        static MaterialPropertyBlock Properties(Renderer r)
        {
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            return block;
        }

        [TestCase("cathode.coating",true)]
        [TestCase("anode.coating",false)]
        public void WetSurfaceDriesGradually(string id, bool cat)
        {
            Build();
            var w = new WorkpieceSpec();
            Show(id,"gauge",1,w);
            var wet = Active.Single(f => f.name=="coating_wet");
            var skin = wet.GetComponent<Renderer>();
            Assert.AreSame(WorkpieceView.Solid,skin.sharedMaterial);
            Assert.IsNull(skin.sharedMaterial.GetTexture("_BumpMap"));
            Near(wet.sharedMesh.bounds.size.y,w.WetUm(cat)*.00066f);
            float gloss = Properties(skin).GetFloat("_Smoothness");
            Assert.Greater(gloss,.85f);
            var zones = Active.Where(f => f.name=="drying_layer").OrderBy(f => f.sharedMesh.bounds.min.x);
            var edge = wet.sharedMesh.bounds.max;
            foreach (var zone in zones)
            {
                var bounds = zone.sharedMesh.bounds;
                Assert.AreEqual(edge.x,bounds.min.x,.00005f);
                Assert.AreEqual(edge.y,bounds.max.y,.00005f);
                edge = zone.sharedMesh.vertices[2];
                float next = Properties(zone.GetComponent<Renderer>()).GetFloat("_Smoothness");
                Assert.That(gloss-next,Is.InRange(0f,.03f));
                gloss = next;
            }
            var dry = Active.Single(f => f.name=="coating_dry");
            Assert.AreEqual(dry.sharedMesh.bounds.min.x,edge.x,.00005f);
            Assert.AreEqual(dry.sharedMesh.vertices[8].y,edge.y,.00005f);
            Assert.Less(gloss,.16f);
            Assert.Less(Properties(dry.GetComponent<Renderer>()).GetFloat("_Smoothness"),.16f);
        }

        static void Tangent(Transform spool, Mesh ribbon, bool first)
        {
            var p = ribbon.vertices;
            int i = first ? 8 : Stations(ribbon)*8;
            Vector2 radial = p[i]-spool.localPosition;
            Vector2 along = p[i+(first ? 8 : -8)]-p[i];
            Assert.AreEqual(spool.localScale.x*.5f,radial.magnitude,.00005f);
            Assert.Less(Mathf.Abs(Vector2.Dot(radial.normalized,along.normalized)),.001f);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void WebMeetsRollFaces(bool fallback)
        {
            Build(fallback);
            foreach (string prefix in new[] { "cathode.","anode." })
            {
                string id = prefix+"coating";
                Show(id,"unwind",.6f);
                var spools = view.GetComponentsInChildren<Transform>().Where(t => t.name=="cyl_spool")
                    .OrderBy(t => t.localPosition.x).ToArray();
                Assert.AreEqual(2,spools.Length);
                Tangent(spools[0],MeshOf("coating_foil"),true);
                Show(id,"die",.6f);
                Tangent(spools[0],MeshOf("coating_foil"),true);
                foreach (float progress in new[] { .25f,.6f,.85f })
                {
                    Show(id,"rewind",progress);
                    Tangent(spools[1],MeshOf("coating_dry"),false);
                    Assert.GreaterOrEqual(spools[1].localScale.z,2*Mathf.Abs(MeshOf("coating_foil").vertices[8].z));
                    Assert.Greater(MeshOf("foil_rings").vertexCount,0);
                }

                Show(prefix+"press","press",.6f);
                var face = view.GetComponentsInChildren<Transform>().Single(t => t.name=="wound_roll" && t.localPosition.x<0);
                var foil = MeshOf("압착 전 띠 호일").vertices;
                Assert.AreEqual(Mathf.Abs(foil[8].z),face.localScale.z*.5f,.001f);
                float rim = Vector2.Distance(foil[8],face.localPosition)-face.localScale.x;
                Assert.That(rim,Is.InRange(0f,Vector3.Distance(foil[8],foil[11])));
                var rings = Active.Single(f => f.name=="foil_rings" && f.transform.localPosition.x<0);
                Assert.Greater(rings.transform.localScale.y,face.localScale.z);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void WinderHasThinCopperRingsOnDarkAnode(bool fallback)
        {
            Build(fallback);
            Show("cyl_wind","wind",.6f,new WorkpieceSpec { Method="winding" });
            var rings = Active.Single(f => f.name=="cyf_anode_edge");
            var face = rings.transform.parent.GetComponentsInChildren<Renderer>().Single(r => r.transform!=rings.transform);
            Assert.Less(Properties(face).GetColor("_BaseColor").maxColorComponent,.3f);
            var copper = Properties(rings.GetComponent<Renderer>()).GetColor("_BaseColor");
            Assert.Greater(copper.r,copper.g);
            Assert.Greater(copper.g,copper.b);
            var radii = rings.sharedMesh.vertices.Where(p => p.y<-.5f)
                .Select(p => Mathf.RoundToInt(new Vector2(p.x,p.z).magnitude*1000)).Distinct().OrderBy(r => r).ToArray();
            Assert.GreaterOrEqual(radii.Length,10);
            Assert.AreEqual(0,radii.Length%2);
            for (int i = 0; i < radii.Length; i+=2) Assert.Less(radii[i+1]-radii[i],10);
        }

        [Test]
        public void IT112_HeatLoadingSpeedAndDefects()
        {
            Build();
            var v = new VisualParams { Heat=0 };
            const string id = "cathode.coating";
            WorkpieceSpec Loaded(double loading)
            {
                var request = new SimulateRequest().With(id,"target_loading_mg_cm2",loading);
                return WorkpieceSpec.From(GameSession.Backend.Simulate(request).Result,request);
            }
            var w = Loaded(12);
            Color Heat()
            {
                var block = new MaterialPropertyBlock();
                Active.First(f => f.name=="nozzle_heat").GetComponent<Renderer>().GetPropertyBlock(block);
                return block.GetColor("_BaseColor");
            }
            Show(id,"dry",.9f,w,v);
            Color cool = Heat();
            float thin = MeshOf("coating_wet").bounds.size.y;
            v.Heat = 1;
            w = Loaded(28);
            Show(id,"dry",.9f,w,v);
            Assert.AreNotEqual(cool,Heat());
            Assert.Greater(MeshOf("coating_wet").bounds.size.y,thin);
            CheckLip();
            var backing = view.GetComponentsInChildren<Transform>().Single(t => t.name=="cyf_elback");
            float Spin(float rate)
            {
                v.Rate = rate;
                var before = backing.localRotation;
                Show(id,"dry",.9f,w,v,.05f);
                return Quaternion.Angle(before,backing.localRotation);
            }
            Near(Spin(2)/Spin(1),2);
            Assert.IsFalse(Active.Any(f => f.name=="coating_crack"));
            foreach (string risk in new[] { "coating_crack","binder_migration" })
            {
                v.RiskId = risk;
                v.RiskScore = .8;
                Show(id,"gauge",.9f,w,v);
                Assert.IsTrue(Active.Any(f => f.name=="coating_crack"));
            }
        }
    }
}
