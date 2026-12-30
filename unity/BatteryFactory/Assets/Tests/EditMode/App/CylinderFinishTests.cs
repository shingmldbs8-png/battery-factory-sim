// 설계 19.5. 원통형 활성화 장면의 접촉, 가림, 조건과 공용 부품 검사
using System;
using System.Collections.Generic;
using System.Linq;
using BatteryFactory.Sim;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BatteryFactory.App.Tests
{
    public class CylinderFinishTests
    {
        static readonly string[] Sizes = { "18650","21700","4680","4695","46120" };
        static readonly float[] Times = { 0,.24f,.5f,.54f,.55f,.6f,.82f,.95f,1 };
        static readonly (string id,string tag)[] Shots =
        {
            ("wetting","wet"),("formation","load"),("formation","charge"),
            ("hot_aging","hot"),("rt_aging","age"),("cycling","discharge"),
            ("cycling","recharge"),("grading","grade"),("inspection","check"),
            ("wetting","shelve"),("hot_aging","shelve"),("rt_aging","move"),("rt_aging","leave")
        };
        WorkpieceView view;
        bool previous;

        [SetUp]
        public void Before()
        {
            GameSession.Backend.Initialize();
            previous=WorkModels.ForcePrimitives;
        }

        [TearDown]
        public void After()
        {
            WorkModels.ForcePrimitives=previous;
            if (view!=null) Object.DestroyImmediate(view.gameObject);
        }

        void Build(bool fallback)
        {
            WorkModels.ForcePrimitives=fallback;
            view=new GameObject("stage").AddComponent<WorkpieceView>();
            view.Resize(960,600);
            view.Visible=true;
        }

        static WorkpieceSpec Spec(string size)
        {
            var method=size.StartsWith("46") ? "winding_tabless":"winding";
            var req=new SimulateRequest { CellType="cylindrical",StackingMethod=method }.With(method,"can_size",size);
            var w=WorkpieceSpec.From(GameSession.Backend.Simulate(req).Result,req);
            Assert.AreEqual(size,w.CanSize);
            if (w.Discharge.Count==0) w.Discharge.Add(Vector2.one);
            return w;
        }

        void Show(WorkpieceSpec w,(string id,string tag) shot,float t,float heat=.5f,string pose=null)
        {
            var chain=ProcessCatalog.Keys(w.Method);
            int step=chain.IndexOf(shot.id);
            int index=Array.FindIndex(DetailCatalog.For(shot.id),s=>s.Tag==shot.tag);
            Assert.GreaterOrEqual(step,0,shot.id);
            Assert.GreaterOrEqual(index,0,shot.tag);
            view.Show(WorkpieceTimeline.At(chain,step,index,t),w,shot.id,shot.tag,t,new VisualParams { HotHeat=heat },0,pose);
        }

        MeshFilter[] Active => view.GetComponentsInChildren<MeshFilter>();
        Transform Node(string name) => view.GetComponentsInChildren<Transform>().First(t=>t.name==name);
        MeshFilter Part(string name) => Node(name).GetComponentInChildren<MeshFilter>();

        [Test]
        public void UT140_Models()
        {
            Build(false);
            Show(Spec("21700"),Shots[0],.6f);
            var all=Resources.LoadAll<Mesh>("Models");
            var parts=Node("cylCell").GetComponentsInChildren<Transform>(true)
                .Where(t=>t.name.StartsWith("cyf_") && t.parent.name.StartsWith("cyf_") &&
                    t.name.StartsWith(t.parent.name+"_")).ToList();
            Assert.IsNotEmpty(parts);
            foreach (var t in parts)
            {
                var meshes=all.Where(m=>m.name==t.name).ToArray();
                Assert.AreEqual(1,meshes.Length,t.name);
                Assert.AreSame(meshes[0],t.GetComponent<MeshFilter>().sharedMesh,t.name);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void UT141_Triangles(bool fallback)
        {
            Build(fallback);
            foreach (var w in Sizes.Select(Spec))
            foreach (var shot in Shots)
            foreach (var t in Times)
            {
                Show(w,shot,t);
                long count=0;
                foreach (var f in Active)
                {
                    var m=f.sharedMesh;
                    for (int i=0;i<m.subMeshCount;i++) count+=m.GetIndexCount(i)/3;
                }
                Assert.That(count,Is.InRange(1L,120000L),w.CanSize+"/"+shot.tag+"/"+t);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void IT140_Mounts(bool fallback)
        {
            Build(fallback);
            foreach (var w in Sizes.Select(Spec))
            foreach (var shot in Shots)
            foreach (var t in Times)
            {
                Show(w,shot,t);
                var rods=Active.Where(f=>f.name=="piston").ToList();
                int expected=shot.tag=="load" ? 2 : shot.tag=="check" ? 1 :
                    shot.tag=="grade" ? (w.Tabless ? 2:1) : 0;
                Assert.AreEqual(expected,rods.Count,shot.tag);
                foreach (var f in rods)
                {
                    var rod=f.transform;
                    var guide=rod.parent.Find("cyf_pzram/cyf_pzram_black");
                    Assert.NotNull(guide);
                    var end=rod.TransformPoint(Vector3.up);
                    var box=guide.GetComponentInChildren<Renderer>().bounds;
                    Assert.LessOrEqual(Vector3.Distance(end,box.ClosestPoint(end)),.01f,rod.parent.name);
                    Assert.LessOrEqual(Vector3.Distance(end,guide.position),.01f,rod.parent.name);
                }
            }
        }

        void Inside(MeshFilter f,string stage)
        {
            var bounds=f.sharedMesh.bounds;
            for (int i=0;i<8;i++)
            {
                var corner=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)*2-1,(i&2)-1,(i&4)/2-1));
                var uv=view.Cam.WorldToViewportPoint(f.transform.TransformPoint(corner));
                if (uv.x<0 || uv.x>1 || uv.y<0 || uv.y>1 || uv.z<.1f || uv.z>30)
                    Assert.Fail(stage+"/"+f.name+" 잘림 "+uv);
            }
        }

        // 눈에서 검사할 점까지의 선분이 불투명한 삼각형을 지나는지 본다.
        static bool Blocks(MeshFilter f,Vector3 eye,Vector3 point)
        {
            var renderer=f.GetComponent<Renderer>();
            if (renderer.sharedMaterial==WorkpieceView.Glass ||
                !renderer.bounds.IntersectRay(new Ray(eye,point-eye),out float near) ||
                near>=Vector3.Distance(eye,point)) return false;
            var origin=f.transform.InverseTransformPoint(eye);
            var delta=f.transform.InverseTransformPoint(point)-origin;
            var vertices=f.sharedMesh.vertices;
            var indices=f.sharedMesh.triangles;
            for (int i=0;i<indices.Length;i+=3)
            {
                var a=vertices[indices[i]];
                var ab=vertices[indices[i+1]]-a;
                var ac=vertices[indices[i+2]]-a;
                var p=Vector3.Cross(delta,ac);
                float det=Vector3.Dot(ab,p);
                if (Mathf.Abs(det)<1e-8f) continue;
                var offset=origin-a;
                float u=Vector3.Dot(offset,p)/det;
                if (u<0 || u>1) continue;
                var q=Vector3.Cross(offset,ab);
                float v=Vector3.Dot(delta,q)/det;
                if (v<0 || u+v>1) continue;
                float t=Vector3.Dot(ac,q)/det;
                if (t>0 && t<1) return true;
            }
            return false;
        }

        void Visible(MeshFilter target,MeshFilter[] all,string stage,bool pin=false)
        {
            var eye=view.Cam.transform.position;
            bool Clear(Vector3 p)
            {
                var uv=view.Cam.WorldToViewportPoint(p);
                return uv.z>=.1f && uv.z<=18 && uv.x>=0 && uv.x<=1 && uv.y>=0 && uv.y<=1 &&
                    !all.Any(o=>o!=target && Blocks(o,eye,p));
            }
            if (pin)
            {
                // 긴 옆면의 가운데가 캡에 가려져도 끝에 가까운 금속 면을 따라 확인한다.
                var side=target.transform.InverseTransformPoint(eye);
                side.y=0;
                side=side.normalized*.49f;
                for (int j=0;j<=10;j++)
                    if (Clear(target.transform.TransformPoint(side+Vector3.up*(-1+.10f*j)))) return;
                Assert.Fail(stage+"/"+target.name+" 끝 가림");
            }
            var vertices=target.sharedMesh.vertices;
            var indices=target.sharedMesh.triangles;
            for (int i=0;i<indices.Length;i+=3)
            {
                var a=vertices[indices[i]];
                var b=vertices[indices[i+1]];
                var c=vertices[indices[i+2]];
                var center=(a+b+c)/3;
                var p=target.transform.TransformPoint(center);
                if (Vector3.Dot(Vector3.Cross(target.transform.TransformVector(b-a),
                    target.transform.TransformVector(c-a)),eye-p)<=0) continue;
                if (Clear(p)) return;
            }
            Assert.Fail(stage+"/"+target.name+" 가림");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void IT141_FramingAndVisibility(bool fallback)
        {
            Build(fallback);
            foreach (var w in Sizes.Select(Spec))
            foreach (var size in new[] { (992,944),(494,559),(960,600) })
            {
                view.Resize(size.Item1,size.Item2);
                foreach (var shot in Shots)
                foreach (float t in new[] { 0f,.6f,1f })
                {
                    // 다른 묶음을 거쳐 카메라를 바로 옮긴다.
                    Show(new WorkpieceSpec(),("notching","feed"),0);
                    Show(w,shot,t);
                    var stage=w.CanSize+"/"+shot.tag+"/"+t+"/"+size;
                    var all=Active;
                    var cell=Node("원통형 셀");
                    foreach (var f in all)
                        if (f.transform.IsChildOf(cell) || f.transform.parent.name=="확대" ||
                            f.transform.parent.name=="그래프·검사 부품" || f.name=="chargeLamp" ||
                            f.name.StartsWith("upperPin") || f.name.StartsWith("lowerPin") || f.name=="roundLabel")
                            Inside(f,stage);
                    Visible(Part(w.Tabless ? "캔":"튜브"),all,stage);
                    if (shot.tag=="wet" && t>0) Visible(Part("젖은 곳"),all,stage);
                    // 트레이가 들어오는 동안은 앞을 지나므로, 핀은 트레이가 멈춘 뒤부터 확인한다.
                    if ((shot.tag=="load" && t>=.6f) || shot.tag=="charge" || shot.id=="cycling")
                    {
                        Visible(Part("upperPin0"),all,stage,true);
                        Visible(Part("lowerPin0"),all,stage,true);
                    }
                    // 반 바퀴를 돌아 뒤로 간 스티커는 시작과 끝에서 확인한다.
                    if ((shot.tag=="grade" && t>0) || (shot.tag=="check" && t!=.6f))
                        Visible(Part("roundLabel"),all,stage);
                    if (shot.tag=="check")
                    {
                        var lamps=all.Where(f=>f.transform.parent.name=="그래프·검사 부품").ToArray();
                        Assert.AreEqual(5,lamps.Length);
                        foreach (var lamp in lamps) Visible(lamp,all,stage);
                    }
                }
                foreach (var pair in new[] { (1,2),(2,1),(5,6),(6,5) })
                {
                    Show(new WorkpieceSpec(),("notching","feed"),0);
                    Show(w,Shots[pair.Item1],.6f,.5f,Shots[pair.Item2].tag);
                    foreach (var f in Active.Where(f=>f.transform.parent.name=="확대" ||
                        f.transform.parent.name=="그래프·검사 부품" || f.name=="캔" || f.name=="chargeLamp"))
                        Inside(f,Shots[pair.Item1].tag);
                }
            }
        }

        static Color Tint(MeshFilter f)
        {
            var properties=new MaterialPropertyBlock();
            f.GetComponent<Renderer>().GetPropertyBlock(properties);
            return properties.GetColor("_BaseColor");
        }

        static void Near(Color a,Color b)
        {
            for (int i=0;i<4;i++) Assert.AreEqual(a[i],b[i],.001f);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void IT142_TrayAndTerminals(bool fallback)
        {
            Build(fallback);
            foreach (var w in Sizes.Select(Spec))
            {
                Vector3 offset=Vector3.zero;
                float last=-2;
                foreach (float t in Times)
                {
                    Show(w,Shots[1],t);
                    var carrier=Node("carrier");
                    var cell=Node("원통형 셀");
                    var relative=carrier.InverseTransformPoint(cell.position);
                    if (t==0) offset=relative;
                    Assert.Less(Vector3.Distance(relative,offset),.001f);
                    Assert.That(carrier.localPosition.z,Is.GreaterThanOrEqualTo(last));
                    if (t<.5f) Assert.Less(carrier.localPosition.z,0);
                    else Assert.AreEqual(0,carrier.localPosition.z,.001f);
                    last=carrier.localPosition.z;
                    var cap=Part(w.Tabless ? "cyf_plug_head":"cyf_button").GetComponent<Renderer>().bounds;
                    var bottom=Part(w.Tabless ? "cyf_terminal":"캔").GetComponent<Renderer>().bounds;
                    var pins=Active.Where(f=>f.name.StartsWith("upperPin") || f.name.StartsWith("lowerPin")).ToArray();
                    Assert.AreEqual(w.Tabless ? 6:10,pins.Length);
                    foreach (var pin in pins)
                    {
                        bool upper=pin.name.StartsWith("upper");
                        var tip=pin.transform.TransformPoint(Vector3.down);
                        float face=upper ? cap.max.y:bottom.min.y;
                        if (!pin.name.EndsWith("0"))
                        {
                            var neighbors=Active.Where(f=>f.transform.parent.name=="cylCell" &&
                                f.name=="Cylinder" && Mathf.Abs(f.transform.position.x-tip.x)<.001f)
                                .Select(f=>f.GetComponent<Renderer>().bounds).ToArray();
                            Assert.AreEqual(2,neighbors.Length);
                            face=upper ? neighbors.Max(b=>b.max.y):neighbors.Min(b=>b.min.y);
                        }
                        float gap=(tip.y-face)*(upper ? 1:-1);
                        if (t<1) Assert.Greater(gap,0,pin.name);
                        else
                        {
                            Assert.AreEqual(0,gap,.01f,pin.name);
                            Assert.AreEqual(cell.position.z,tip.z,.01f);
                            if (pin.name.EndsWith("0")) Assert.AreEqual(cell.position.x,tip.x,.01f);
                        }
                    }
                    Assert.IsTrue(view.Labels.Any(l=>l.text==(w.Tabless ? "－ 접촉 (캡·캔)":"＋ 접촉 (캡)")));
                    Assert.IsTrue(view.Labels.Any(l=>l.text==(w.Tabless ? "＋ 접촉 (바닥 단자)":"－ 접촉 (캔 바닥)")));
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void IT142_ConditionsAndRotation(bool fallback)
        {
            Build(fallback);
            foreach (var w in Sizes.Select(Spec))
            {
                w.HotDays=0;
                Show(w,Shots[3],.6f,1);
                var off=Tint(Part("cyf_heater_red"));
                w.HotDays=1;
                Show(w,Shots[3],0,1);
                Near(off,Tint(Part("cyf_heater_red")));
                Show(w,Shots[3],.3f,1);
                Near(FactoryLine.HeatColor(1),Tint(Part("cyf_heater_red")));
                Assert.Greater(Mathf.Abs(off.r-Tint(Part("cyf_heater_red")).r),.1f);
                Show(w,Shots[3],.6f,0);
                Near(FactoryLine.HeatColor(0),Tint(Part("cyf_heater_red")));
                Show(w,Shots[4],.6f,1);
                Near(off,Tint(Part("cyf_heater_red")));

                w.Risks.Clear();
                Show(w,Shots[0],1);
                Assert.IsFalse(Active.Any(f=>f.name=="덜 젖은 곳"));
                w.Risks["aging_degassing"]=("poor_wetting",1);
                Show(w,Shots[0],1);
                Assert.IsTrue(view.Labels.Any(l=>l.text=="덜 젖은 곳"));
                Assert.IsNotNull(Part("덜 젖은 곳"));
                for (int i=1;i<=3;i++)
                {
                    w.Grade=i;
                    Show(w,Shots[7],1);
                    Near(i==3 ? new Color(.30f,.85f,.42f) : i==2 ? new Color(1,.75f,.15f):
                        new Color(.95f,.5f,.3f),Tint(Part("roundLabel")));
                    Assert.IsTrue(view.Labels.Any(l=>l.text=="등급 "+w.GradeName));
                }
                w.Qc[0]=false;
                Show(w,Shots[8],0);
                var label=Node("roundLabel");
                var cell=Node("원통형 셀");
                var initial=label.rotation;
                foreach (float t in new[] { .05f,.275f,.50f,.725f,.95f,1 })
                {
                    Show(w,Shots[8],t);
                    var turn=Quaternion.Euler(0,360*WorkpieceTimeline.Phase(t,.05f,.95f),0);
                    Assert.Less(Quaternion.Angle(turn,cell.rotation),.1f);
                    Assert.Less(Quaternion.Angle(turn*initial,label.rotation),.1f);
                    Assert.Less(Quaternion.Angle(turn,Node("rotor").rotation),.1f);
                    // 스티커가 앞에 있을 때만 등급 이름표를 단다.
                    Assert.AreEqual(t<.1f || t>.9f,view.Labels.Any(l=>l.text=="등급 "+w.GradeName));
                    Assert.AreEqual(1.5f*t,Node("scanSlide").localPosition.y,.001f);
                }
                var lamp=Active.Where(f=>f.transform.parent.name=="그래프·검사 부품")
                    .OrderByDescending(f=>f.transform.position.y).First();
                Near(new Color(1,.75f,.15f),Tint(lamp));
                Assert.IsTrue(view.Labels.Any(l=>l.text=="전압 주의"));
                w.Qc[0]=true;
                Show(w,Shots[8],1);
                Near(new Color(.30f,.85f,.42f),Tint(lamp));
                Show(w,Shots[8],.4f);
                Show(w,Shots[0],.6f);
                Assert.Less(Quaternion.Angle(Quaternion.identity,cell.rotation),.1f);
                Assert.AreEqual(0,cell.localPosition.z,.001f);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void IT143_RedrawAndPouch(bool fallback)
        {
            Build(fallback);
            var request=new SimulateRequest { StackingMethod="lami_stack" }.With("nd","sheet_size","M");
            var pouch=WorkpieceSpec.From(GameSession.Backend.Simulate(request).Result,request);
            var steps=ProcessCatalog.Keys(pouch.Method).SkipWhile(id=>id!="wetting")
                .SelectMany(id=>DetailCatalog.For(id).Select(stage=>(id,stage.Tag))).ToArray();
            Assert.IsNotEmpty(steps);
            var frames=new Dictionary<string,Dictionary<MeshFilter,(Vector3,Quaternion,Vector3,Mesh,Material,Color,Transform)>>();
            var labels=new Dictionary<string,(string,Vector3)[]>();
            void Compare(bool first)
            {
                foreach (var shot in steps)
                {
                    Show(pouch,shot,.6f);
                    string key=shot.id+"/"+shot.Tag;
                    var current=Active.ToDictionary(f=>f,f=>(f.transform.position,f.transform.rotation,f.transform.lossyScale,
                        f.sharedMesh,f.GetComponent<Renderer>().sharedMaterial,Tint(f),f.GetComponent<Renderer>().probeAnchor));
                    if (first)
                    {
                        frames[key]=current;
                        labels[key]=view.Labels.ToArray();
                        continue;
                    }
                    CollectionAssert.AreEqual(labels[key],view.Labels,key);
                    CollectionAssert.AreEquivalent(frames[key].Keys,current.Keys,key);
                    foreach (var pair in current)
                    {
                        var before=frames[key][pair.Key];
                        var after=pair.Value;
                        Assert.AreEqual(before.Item1,after.Item1,key);
                        Assert.AreEqual(before.Item2,after.Item2,key);
                        Assert.AreEqual(before.Item3,after.Item3,key);
                        Assert.AreSame(before.Item4,after.Item4,key);
                        Assert.AreSame(before.Item5,after.Item5,key);
                        Near(before.Item6,after.Item6);
                        Assert.AreSame(before.Item7,after.Item7,key);
                    }
                }
            }
            Compare(true);
            var specs=Sizes.Select(Spec).ToArray();
            foreach (var w in specs)
            foreach (var shot in Shots) Show(w,shot,1);
            var nodes=view.GetComponentsInChildren<Transform>(true);
            var meshes=view.GetComponentsInChildren<MeshFilter>(true).Select(f=>f.sharedMesh).ToArray();
            int total=Resources.FindObjectsOfTypeAll<Mesh>().Length;
            for (int i=0;i<100;i++)
                Show(specs[i%specs.Length],Shots[i%Shots.Length],i%19/18f);
            CollectionAssert.AreEqual(nodes,view.GetComponentsInChildren<Transform>(true));
            CollectionAssert.AreEqual(meshes,view.GetComponentsInChildren<MeshFilter>(true).Select(f=>f.sharedMesh).ToArray());
            Assert.AreEqual(total,Resources.FindObjectsOfTypeAll<Mesh>().Length);
            Compare(false);
        }
    }
}
