// 원통형 설비의 배치, 모델 연결과 재사용 검사 (설계 15.6).
using System;
using System.Collections.Generic;
using System.Linq;
using BatteryFactory.Sim;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BatteryFactory.App.Tests
{
    public class CylinderRealismTests
    {
        [Test]
        public void UT100_RollClearanceAndTangents()
        {
            var rolls = new List<WinderLayout.Roll>
            {
                new WinderLayout.Roll(WinderLayout.Hub, WinderLayout.Height, -1, .417f),
                new WinderLayout.Roll(WinderLayout.Tape.x, WinderLayout.Tape.y, 1, .12f)
            };
            for (int i = 0; i < 4; i++)
            {
                for (int j = 0; j < WinderLayout.Count(i); j++) rolls.Add(WinderLayout.At(i, j));
                foreach (float used in new[] { 0f, .5f, 1f })
                {
                    var run = WinderLayout.Route(new WebPath(), i, used, .002f, .22f, .012f, 0f);
                    var path = run.Path;
                    Assert.AreEqual(2*WinderLayout.Count(i)-1, path.Count);
                    for (int j = 1; j < path.Count; j++)
                    {
                        float s = path.StartOf(j);
                        var a = path.At(s-.00001f);
                        var b = path.At(s);
                        Assert.LessOrEqual((a.Pos+a.Dir*.00001f-b.Pos).magnitude, .0001f);
                        Assert.LessOrEqual(Vector2.Angle(a.Dir, b.Dir), 1f);
                        if (path.IsArc(j))
                            Assert.LessOrEqual((path.CenterOf(j)-WinderLayout.At(i, (j+1)/2).Center).magnitude, .0001f);
                    }
                    CheckContact(run, .22f-(1f-WinderLayout.Layer(i))*.012f, true);
                }
            }
            for (int i = 0; i < rolls.Count; i++)
                for (int j = i+1; j < rolls.Count; j++)
                    Assert.GreaterOrEqual(Vector2.Distance(rolls[i].Center, rolls[j].Center), rolls[i].Radius+rolls[j].Radius);
        }

        static void CheckContact(WinderLayout.Run run, float radius, bool free)
        {
            var p = run.Path;
            var end = run.Sample(run.Length);
            var radial = new Vector2(Mathf.Sin(run.Angle), Mathf.Cos(run.Angle));
            Assert.LessOrEqual((end.Pos-WinderLayout.Axis-radius*radial).magnitude, .0001f);
            Assert.LessOrEqual(Vector2.Angle(end.Dir, new Vector2(radial.y, -radial.x)), 1f);
            var knife = p.At(p.Length);
            Assert.AreEqual(WinderLayout.Cut, knife.Pos.x, .0001f);
            Assert.LessOrEqual((knife.Pos+(run.Length-p.Length)*end.Dir-end.Pos).magnitude, .0001f);
            if (!free) return;
            var exit = p.At(p.StartOf(p.Count-1));
            Assert.LessOrEqual((exit.Pos+(run.Length-p.StartOf(p.Count-1))*exit.Dir-end.Pos).magnitude, .0001f);
            Assert.LessOrEqual(Vector2.Angle(exit.Dir, end.Dir), 1f);
        }

        [TestCase(17.16f, 65f)]
        [TestCase(20.16f, 70f)]
        [TestCase(44.5f, 80f)]
        [TestCase(44.5f, 95f)]
        [TestCase(44.5f, 120f)]
        public void UT101_FeedsStayInOrder(float diameter, float height)
        {
            // 모든 경로는 오른쪽으로 간다. 한 직선 구간의 양 끝에서 순서가 같으면 사이에서도 교차하지 않는다.
            var paths = new List<Vector2[]>();
            foreach (float used in new[] { 0f, .01f, .25f, .5f, .75f, 1f })
            foreach (float press in used == 1f ? new[] { 0f, .5f, .9f, 1f } : new[] { 0f })
            foreach (float slack in new[] { 0f, 1f })
            {
                paths.Clear();
                float core = (diameter > 40 ? 5f : 4f)*.75f/height;
                var roll = new CylinderPath(2*core, diameter*1.5f/height, (diameter*.75f/height-core)/14f);
                roll = WinderLayout.Display(roll, diameter < 40f);
                float pitch = WinderLayout.Pack(roll, used);
                for (int i = 0; i < 4; i++)
                {
                    float outer = core + (roll.TurnsAt(used)+1f)*pitch;
                    float half = pitch*((i & 1) == 0 ? .18f : .06f)*(1f-.42f*slack);
                    var run = WinderLayout.Route(new WebPath(), i, used, half, outer, pitch, press);
                    CheckContact(run, outer-(1f-WinderLayout.Layer(i))*pitch, press == 0f);
                    float y = run.Path.At(run.Path.Length).Pos.y;
                    Assert.GreaterOrEqual(y-half, WinderLayout.BladeHeight(-1, outer, pitch, press)-.0001f);
                    Assert.LessOrEqual(y+half, WinderLayout.BladeHeight(1, outer, pitch, press)+.0001f);
                    var stations = new float[512];
                    int n = run.Stations(run.Length, stations);
                    Assert.LessOrEqual(n, 177);
                    var points = new Vector2[n];
                    for (int j = 0; j < n; j++)
                    {
                        points[j] = run.Sample(stations[j], slack).Pos;
                        if (j > 0) Assert.Greater(points[j].x, points[j-1].x);
                    }
                    foreach (var lower in paths)
                    {
                        CheckOrder(lower, points, 1);
                        CheckOrder(points, lower, -1);
                    }
                    paths.Add(points);
                }
            }
        }

        static void CheckOrder(Vector2[] a, Vector2[] b, int sign)
        {
            int j = 1;
            foreach (var v in a)
            {
                if (v.x < b[0].x || v.x > b[b.Length-1].x) continue;
                while (j < b.Length-1 && b[j].x < v.x) j++;
                float y = Mathf.Lerp(b[j-1].y, b[j].y, Mathf.InverseLerp(b[j-1].x, b[j].x, v.x));
                if (sign*(y-v.y) <= 0f) Assert.Fail($"띠 교차 x={v.x}, y={v.y}, 상대 높이={y}");
            }
        }

        // 모델과 기본 도형의 렌더러가 서로 다른 깊이에 있으므로 실제 무대 경계를 잰다.
        static void CheckBeader(WorkpieceView view, bool fallback)
        {
            var nodes = view.GetComponentsInChildren<Transform>();
            var slides = nodes.Where(t => t.name == "cyl_slide" &&
                (t.parent.name == "cyf_bead" || t.parent.name == "cyf_fork")).ToArray();
            Assert.AreEqual(3, slides.Length);
            void Check(Transform t, Vector3 center, Vector3 size)
            {
                var renderer = t.GetComponentInChildren<Renderer>();
                Assert.AreEqual(fallback, renderer.transform != t);
                if (!fallback) Assert.AreSame(WorkModels.Find("cyl_slide"), t.GetComponent<MeshFilter>().sharedMesh);
                var bounds = renderer.bounds;
                Assert.Less((bounds.center-t.parent.TransformPoint(center)).magnitude, .001f, t.parent.name);
                Assert.Less((bounds.size-size).magnitude, .001f, t.parent.name);
            }
            var fixedParts = slides.Where(t => t.parent.name == "cyf_bead").OrderBy(t => t.GetSiblingIndex()).ToArray();
            Check(fixedParts[0], new Vector3(1.35f, .57f, .04f), new Vector3(.27f, 1.62f, .32f));
            Check(fixedParts[1], new Vector3(0, -.15f, 0), new Vector3(.46f, .21f, .46f));
            Check(slides.Single(t => t.parent.name == "cyf_fork"), Vector3.zero, new Vector3(.065f, .47f, .065f));

            var roller = nodes.Single(t => t.name == "cyl_roller" && t.localPosition.x > 0f);
            var can = nodes.Single(t => t.name == "cyl_cell").GetComponentsInChildren<Renderer>().Single(r => r.name == "캔");
            // 축은 롤러 중심을 지난다. 눈에 보여야 하는 곳은 그 앞의 바깥 면이다.
            var surface = roller.position + Vector3.back*(roller.localScale.x*.5f);
            var eye = view.Cam.transform.position;
            foreach (var part in view.GetComponentsInChildren<Renderer>())
            {
                if (part.transform.IsChildOf(can.transform.parent)) continue;
                var b = part.bounds;
                if (b.size.x < .4f || b.size.y < .4f) continue;
                foreach (var target in new[] { surface, can.bounds.center, can.bounds.center + Vector3.up*.42f })
                {
                    var ray = new Ray(eye, target-eye);
                    if (b.IntersectRay(ray, out float distance) && distance < Vector3.Distance(eye, target))
                        Assert.IsFalse(BlocksView(part, eye, target), part.name);
                }
            }
        }

        // 한 메시로 합친 레일 사이의 빈 곳은 경계 안에 있어도 면에 닿지 않는다.
        static bool BlocksView(Renderer part, Vector3 eye, Vector3 target)
            => SurfaceFraction(part, eye, target, false) < 1f;

        // 가림은 한 면만 만나도 된다. 제품의 겉면을 찾을 때는 가장 가까운 면까지 잰다.
        static float SurfaceFraction(Renderer part, Vector3 eye, Vector3 target, bool nearest)
        {
            float limit = 1f;
            var mesh = part.GetComponent<MeshFilter>().sharedMesh;
            var vertices = mesh.vertices;
            var triangles = mesh.triangles;
            var origin = part.transform.InverseTransformPoint(eye);
            var delta = part.transform.InverseTransformPoint(target)-origin;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var a = vertices[triangles[i]];
                var ab = vertices[triangles[i+1]]-a;
                var ac = vertices[triangles[i+2]]-a;
                var p = Vector3.Cross(delta, ac);
                float det = Vector3.Dot(ab, p);
                if (Mathf.Abs(det) < 1e-8f) continue;
                var offset = origin-a;
                float u = Vector3.Dot(offset, p)/det;
                if (u < 0f || u > 1f) continue;
                var q = Vector3.Cross(offset, ab);
                float v = Vector3.Dot(delta, q)/det;
                if (v < 0f || u+v > 1f) continue;
                float t = Vector3.Dot(ac, q)/det;
                if (t > 0f && t < limit)
                {
                    if (!nearest) return t;
                    limit = t;
                }
            }
            return limit;
        }

        [Test]
        public void UT102_TerminalAndInsulatorFitTheCan()
        {
            var c = CanProfile.Of(46f, 80f, .5f, .6f);
            Assert.AreEqual(16f/46f, c.StudDiameter/c.Dia, .01f*16f/46f);
            Assert.AreEqual(1f, c.StudRise, .001f);
            Assert.AreEqual(.65f, c.Insulator, .001f);
            Assert.AreEqual(c.RollBottom, c.Base+c.Insulator+c.LowerPlate, .001f);
            Assert.Greater(c.LowerPlate, 0);
            Assert.AreEqual(10f, c.BandWidth);
        }

        static void CheckVerticalRods(WorkpieceView view, string id, string tag)
        {
            if (tag == "scan") return;
            string group = tag == "pick" ? "cyf_transfer" : tag == "fold" ? "cyf_form" :
                tag == "notch" ? "cyf_notching" : tag == "tape" ? "cyf_taping" :
                id == "cyl_disc" ? "cyf_join" : "cyf_welder";
            int count = 0;
            foreach (var rod in view.GetComponentsInChildren<Transform>())
            {
                if (rod.name != "cyl_pin" || rod.parent.name != group) continue;
                // 집전판 레이저의 고정 받침 두 개는 뒤판까지 수평으로 이어진다.
                if (group == "cyf_join" && Vector3.Angle(rod.forward,view.transform.forward) <= 1f) continue;
                float angle = Vector3.Angle(rod.forward,view.transform.up);
                Assert.LessOrEqual(Mathf.Min(angle,180f-angle),1f,id+"/"+tag+" "+rod.localPosition);
                count++;
            }
            Assert.AreEqual(tag == "fold" ? 6 : group == "cyf_join" ? 4 : 2,count,id+"/"+tag);
        }

        static void CheckStation(WorkpieceView view, WorkpieceSpec spec, string id, string tag)
        {
            var nodes = view.GetComponentsInChildren<Transform>();
            var parts = view.GetComponentsInChildren<Renderer>();
            var eye = view.Cam.transform.position;
            var frame = nodes.Single(t => t.name == "cyf_cell_frame");
            Assert.IsNotEmpty(frame.GetComponentsInChildren<Renderer>());
            // 제품과 작업 빛을 빼고 실제 기계 면까지 검사한다. 대체 도형은 한 단계 더 안에 있다.
            void Visible(Vector3 point)
            {
                Vector3 screen = view.Cam.WorldToViewportPoint(point);
                Assert.That(screen.x, Is.InRange(.01f,.99f), id+tag);
                Assert.That(screen.y, Is.InRange(.01f,.99f), id+tag);
                var ray = new Ray(eye,point-eye);
                foreach (var part in parts)
                {
                    var root = part.transform;
                    while (root.parent != null && root.parent != frame.parent) root = root.parent;
                    if (root.name == "cyl_roll" || root.name == "cyf_tools") continue;
                    if (part.bounds.IntersectRay(ray,out float d) && d < Vector3.Distance(eye,point))
                        Assert.IsFalse(BlocksView(part,eye,point), id+"/"+tag+" "+part.name+" "+point);
                }
            }
            if (id == "cyl_tab" || id == "cyl_notch")
            {
                string tool = tag == "notch" ? "cyf_optic" : tag == "weld" ? "cyf_horn" : "cyf_applicator";
                var heads = nodes.Where(t => t.name == tool).ToArray();
                Assert.AreEqual(2,heads.Length);
                foreach (var head in heads)
                {
                    var p = head.localPosition;
                    // 혼의 앞쪽 용접점, 누름 롤 바로 뒤의 붙은 띠, 빛이 끝나는 곳
                    if (tag == "weld") { Assert.AreEqual(.368f,p.y,.0001f); p.z -= .078f; p.y = .374f; }
                    if (tag == "tape") { Assert.AreEqual(.486f,p.y,.0001f); p.x -= .063f; p.y = .382f; p.z -= .12f; }
                    if (tag == "notch") p.y = .351f;
                    Visible(view.transform.TransformPoint(p));
                }
                return;
            }

            var rolls = nodes.Where(t => t.name == "cyl_roll").ToArray();
            Assert.AreEqual(tag == "pick" ? 3 : 1,rolls.Length);
            var roll = rolls[0];
            var film = roll.GetComponentsInChildren<MeshFilter>().Single(f => f.name == "분리막 층");
            var winding = view.GetComponentsInChildren<Renderer>(true).Single(r => r.name == "cyl_spiral_3");
            var colors = new MaterialPropertyBlock();
            winding.GetPropertyBlock(colors);
            var filmColor = colors.GetColor("_BaseColor");
            film.GetComponent<Renderer>().GetPropertyBlock(colors);
            Assert.AreEqual(filmColor,colors.GetColor("_BaseColor"),id+tag);
            float bottom = 1f, top = 0f;
            foreach (var v in film.sharedMesh.vertices)
            {
                if (v == Vector3.zero) continue;
                float h = view.Cam.WorldToViewportPoint(film.transform.TransformPoint(v)).y;
                bottom = Mathf.Min(bottom,h);
                top = Mathf.Max(top,h);
            }
            Assert.GreaterOrEqual(top-bottom,.45f,id+tag);
            Assert.GreaterOrEqual(bottom,0f);
            Assert.LessOrEqual(top,1f);
            var bounds = film.sharedMesh.bounds;
            Visible(roll.position+new Vector3(0,bounds.center.y,-bounds.extents.z));
            if (tag == "scan")
            {
                var camera = nodes.Single(t => t.name == "cyf_camera");
                var spot = roll.position+new Vector3(-.8f*bounds.extents.x,bounds.center.y,-.6f*bounds.extents.z);
                Assert.Greater(Vector3.Dot(-camera.forward,(spot-camera.position).normalized),.99f);
                Visible(spot);
            }
            if (!spec.Tabless) return;
            foreach (var band in roll.GetComponentsInChildren<MeshFilter>().Where(f => f.name.EndsWith("_band")))
                Assert.AreEqual(10f*1.5f/spec.HeightMm,band.sharedMesh.bounds.size.y,.0001f);
            Assert.AreEqual(2,roll.GetComponentsInChildren<MeshFilter>().Count(f => f.name.EndsWith("_band")));
            if (tag == "fold")
            {
                Visible(roll.position+new Vector3(0,CanProfile.Of(spec).RollTop*1.5f/spec.HeightMm,-bounds.extents.z*.75f));
                return;
            }
            if (tag != "weld") return;
            var trace = nodes.Single(t => t.name == "cyf_upper_trace").GetComponent<MeshFilter>();
            var vertices = trace.sharedMesh.vertices;
            int rows = 0;
            for (int row = 0; row < 5; row++)
            {
                int start = row*40;
                if (vertices[start] == Vector3.zero) continue;
                rows++;
                for (int j = 0; j < 10; j++)
                {
                    int index = start+j*4;
                    if (vertices[index] == Vector3.zero) break;
                    Visible(trace.transform.TransformPoint((vertices[index]+vertices[index+3])*.5f));
                }
            }
            Assert.AreEqual(Mathf.CeilToInt(view.State[Cy.Disc]*5f),rows);
        }

        // 실제 난간과 기둥의 폭을 포함해 받침 고리 전체가 안쪽에 있는지 잰다.
        static void CheckExit(Action<float> draw, WorkpieceView view, string size)
        {
            draw(0);
            var nodes = view.GetComponentsInChildren<Transform>();
            var belt = nodes.Single(n => n.name == "cyf_belt").GetComponent<MeshFilter>();
            var seat = nodes.Single(n => n.name == "cyf_nest");
            var cell = nodes.Single(n => n.name == "cyl_cell");
            var edges = belt.sharedMesh.vertices;
            int end = edges.Length-8;
            Assert.AreEqual(edges[end].x,edges[end+1].x,.0001f,size);
            Assert.AreEqual(edges[end].z,edges[end-8].z,.0001f,size);
            Assert.AreEqual(edges[end+1].z,edges[end-7].z,.0001f,size);
            var rails = nodes.Where(n => n.name == "cyf_guard").ToArray();
            var posts = nodes.Where(n => n.name == "cyf_stanchion").ToArray();
            Assert.AreEqual(end/4,rails.Length,size);
            Assert.IsNotEmpty(posts);
            Vector2 Plan(Vector3 p) => new Vector2(p.x,p.z);
            var segments = new List<(Vector2 a,Vector2 b,float half)>();
            foreach (var bar in rails.Concat(posts))
            {
                var reach = bar.localRotation*Vector3.forward*(bar.localScale.z*.5f);
                var a = Plan(bar.localPosition-reach);
                var b = Plan(bar.localPosition+reach);
                segments.Add((a,b,bar.localScale.x*.707107f));
            }
            // 난간의 양 끝과 바닥판의 양 끝이 같은 단면을 쓴다.
            for (int side = 0; side < 2; side++)
            {
                var tip = Plan(edges[end+side]);
                Assert.IsTrue(segments.Any(line => (line.b-tip).sqrMagnitude < 1e-8f &&
                    (line.b-line.a).sqrMagnitude > .0001f),size);
            }
            float radius = seat.GetComponent<MeshFilter>().sharedMesh.bounds.extents.x;
            var floor = belt.GetComponent<Renderer>();
            // 128구간 사이의 이동량 절반보다 큰 여유를 남겨 표본 사이까지 검사한다.
            var times = Enumerable.Range(0,129).Select(i => i/128f).Concat(new[] { .21f,.6f,.94f });
            foreach (float time in times)
            {
                draw(time);
                var p = Plan(seat.localPosition);
                Assert.Less((seat.position-cell.position).magnitude,.0001f,size);
                foreach (var line in segments)
                {
                    var d = line.b-line.a;
                    float u = Mathf.Clamp01(Vector2.Dot(p-line.a,d)/Mathf.Max(d.sqrMagnitude,1e-9f));
                    float gap = (p-line.a-u*d).magnitude-radius-line.half;
                    if (gap < .015f) Assert.Fail($"{size} 이송대 {time} 고리와 난간 사이 {gap}");
                }
                if (time != 0 && time != 1) continue;
                // 양 끝에서는 고리 바깥 둘레 아래에도 바닥이 있어야 한다.
                for (int j = 0; j < 32; j++)
                {
                    float a = (j+.5f)*Mathf.PI/16;
                    var sample = seat.position+radius*new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                    Assert.IsTrue(BlocksView(floor,sample+Vector3.up*.1f,sample-Vector3.up*.4f),size);
                }
            }
        }

        // 3묶음. 단면을 향한 시선이 기계에 닿는지 실제 삼각형으로 확인한다.
        static void CheckSeal(WorkpieceView view, WorkpieceSpec spec, string id, string tag, float time)
        {
            var nodes = view.GetComponentsInChildren<Transform>();
            var parts = view.GetComponentsInChildren<Renderer>();
            var cell = nodes.Single(n => n.name == "cyl_cell");
            var shell = cell.GetComponentsInChildren<MeshFilter>().Single(f => f.name == "캔");
            var frame = nodes.Single(n => n.name == "cyf_seal_frame");
            Assert.IsNotEmpty(frame.GetComponentsInChildren<Renderer>());
            string where = spec.CanSize+" "+id+"/"+tag+" "+time;
            var eye = view.Cam.transform.position;
            var c = CanProfile.Of(spec);
            float k = 1.5f/c.Height, r = c.R*k;
            float lo = 1f, hi = 0f;
            foreach (var vertex in shell.sharedMesh.vertices)
            {
                if (vertex == Vector3.zero) continue;
                var screen = view.Cam.WorldToViewportPoint(shell.transform.TransformPoint(vertex));
                lo = Mathf.Min(lo,screen.y);
                hi = Mathf.Max(hi,screen.y);
            }
            Assert.GreaterOrEqual(hi-lo,.45f,where);
            Assert.GreaterOrEqual(lo,0,where);
            Assert.LessOrEqual(hi,1,where);

            void Visible(Vector3 local)
            {
                var p = cell.TransformPoint(local);
                var screen = view.Cam.WorldToViewportPoint(p);
                Assert.That(screen.x,Is.InRange(.01f,.99f),where);
                Assert.That(screen.y,Is.InRange(.01f,.99f),where);
                var ray = new Ray(eye,p-eye);
                foreach (var part in parts)
                {
                    if (part.transform.IsChildOf(cell) || part.sharedMaterial == WorkpieceView.Glass) continue;
                    if (!part.bounds.IntersectRay(ray,out float distance) || distance >= Vector3.Distance(eye,p)) continue;
                    Assert.IsFalse(BlocksView(part,eye,p),where+" "+part.name+" "+local);
                }
            }
            Visible(new Vector3(.35f*r,.75f,-.54f*r));
            Visible(new Vector3(-.38f*r,1.22f,-.55f*r));
            if (tag == "dry")
            {
                var queue = nodes.Where(n => n.name == "cyf_waiting_shell").ToArray();
                Assert.AreEqual(2,queue.Select(n => n.localPosition.y).Distinct().Count(),where);
                foreach (var can in queue)
                {
                    var bounds = can.GetComponent<Renderer>().bounds;
                    Assert.Greater(bounds.min.z,cell.position.z+r,where);
                }
            }
            if (tag == "dry" || tag == "vacuum")
            {
                var particles = nodes.Where(n => n.name == "cyf_vapor").ToArray();
                float progress = CylinderCycle.At(tag == "dry" ? Cy.Dried : Cy.Vacuum,time).Change;
                if (progress > 0 && progress < 1)
                {
                    Assert.IsNotEmpty(particles,where);
                    Assert.AreEqual(1,particles.Select(n => n.GetComponent<MeshFilter>().sharedMesh).Distinct().Count(),where);
                    float span = particles.Max(n => n.position.y)-particles.Min(n => n.position.y);
                    Assert.Greater(span,.4f,where);
                }
                else Assert.IsEmpty(particles,where);
            }
            if (tag == "inject" || tag == "vacuum")
            {
                var seats = nodes.Where(n => n.name == "cyf_nest").OrderBy(n => n.localPosition.x).ToArray();
                Assert.AreEqual(3,seats.Length);
                var tips = nodes.Where(n => n.name == "cyf_socket").OrderBy(n => n.localPosition.x).ToArray();
                Assert.AreEqual(3,tips.Length);
                for (int i = 0; i < seats.Length; i++)
                {
                    float x = seats[i].localPosition.x;
                    Assert.AreEqual(x,tips[i].localPosition.x,.0001f,where);
                    Assert.Less(Mathf.Abs(x)+r+.039f,1.45f,where);
                    if (i > 0) Assert.Greater(x-seats[i-1].localPosition.x,2*(r+.039f),where);
                }
                var liquid = cell.GetComponentsInChildren<MeshFilter>().FirstOrDefault(f => f.name == "전해액");
                if (liquid != null && time >= .6f)
                    Visible(new Vector3(.52f*r,liquid.sharedMesh.bounds.max.y,-.42f*r));
                Visible(new Vector3(.22f*r,(spec.Tabless ? c.Seat : c.OpenHeight)*k,-.31f*r));
            }
            if (tag == "weld" || tag == "crimp" || tag == "cap")
            {
                var jaws = nodes.Where(n => n.name == "cyf_shoe").ToArray();
                Assert.AreEqual(2,jaws.Length);
                foreach (var jaw in jaws)
                {
                    var pad = jaw.Find("cyf_shoe_black").GetComponentInChildren<Renderer>().bounds;
                    Assert.AreEqual(r,Mathf.Abs(pad.center.x-cell.position.x)-pad.extents.x,.001f,where);
                }
                if (tag == "weld")
                {
                    float y = spec.Tabless ? -c.StudRise*k : (c.RollBottom-c.Dia*.001f)*k;
                    Visible(new Vector3(0,y,-.073f));
                    if (spec.Tabless)
                    {
                        var socket = nodes.Single(n => n.name == "cyf_socket");
                        float gap = .42f*(1-CylinderCycle.At(Cy.Joint,time).Reach);
                        Assert.AreEqual(y-gap,socket.localPosition.y+.104f,.0001f,where);
                    }
                }
                else
                {
                    Visible(new Vector3(.68f*r,shell.sharedMesh.bounds.max.y-.025f,-.5f*r));
                    if (tag == "crimp")
                    {
                        var die = nodes.Single(n => n.name == "cyl_die").GetComponent<MeshFilter>();
                        var plate = nodes.Single(n => n.name == "cyf_platen");
                        Assert.AreEqual(die.sharedMesh.bounds.max.y,plate.localPosition.y,.0001f,where);
                    }
                }
            }
            if (tag == "plug")
            {
                var head = nodes.Single(n => n.name == "cyf_plug_head");
                // 첫 용접선의 한가운데는 가려진다. 같은 자리의 윗면과 누름봉이 떠난 마개 중심을 본다.
                float welded = CylinderCycle.At(Cy.Plug,time).Change;
                float rise = welded > 0 ? WorkpieceView.RivetTraceWidth(spec)*.5f+.0001f : 0;
                var top = head.localPosition+Vector3.up*head.localScale.y;
                Visible(top+new Vector3(0,rise,-.15f*r));
                if (welded >= .15f) Visible(top);
            }
            if (tag == "insert")
            {
                var wheel = nodes.Where(n => n.name == "cyf_pocket").ToArray();
                Assert.AreEqual(6,wheel.Length);
                Assert.AreEqual(5,nodes.Count(n => n.name == "cyf_blank"));
                for (int i = 0; i < 6; i++)
                {
                    var pocket = wheel[i].GetComponent<MeshFilter>().sharedMesh;
                    float radius = pocket.vertices.Where(p => p != Vector3.zero).Min(p => new Vector2(p.x,p.z).magnitude);
                    Assert.AreEqual(r,radius,.0001f,where);
                    Assert.Greater(Vector3.Distance(wheel[i].position,wheel[(i+1)%6].position),2*(r+.055f),where);
                }
            }
            // 용접 전선은 굽고 실린더는 각 안내대의 축을 따라 움직인다.
            int count = 0;
            foreach (var rod in nodes.Where(n => n.name == "cyl_pin"))
            {
                Vector3 axis;
                switch (rod.parent.name)
                {
                    case "cyf_side_grip":
                    case "cyf_wrapping": axis = Vector3.right; break;
                    case "cyf_tab_contact": axis = new Vector3(-.68f,-.18f,-.71f); break;
                    case "cyf_indexer":
                    case "cyf_under":
                    case "cyf_resistance":
                    case "cyf_press":
                    case "cyf_dosing":
                    case "cyf_riveter": axis = Vector3.up; break;
                    default: continue;
                }
                float angle = Vector3.Angle(rod.forward,rod.parent.TransformDirection(axis));
                Assert.LessOrEqual(Mathf.Min(angle,180-angle),1f,where+" "+rod.parent.name);
                count++;
            }
            int expected = tag == "out" || tag == "dry" ? 0 : tag == "vacuum" || tag == "inject" ? 4 :
                tag == "cap" && !spec.Tabless ? 4 : tag == "insert" || tag == "plug" ? 1 : 3;
            Assert.AreEqual(expected,count,where);
        }

        // 함침 단면과 완성품에서 같은 부품이 나타나고, 분해할 때 캡과 젤리롤을 따라가는지 본다.
        static void CheckCell(WorkpieceView view, WorkpieceSpec spec, float exploded, bool finished = false)
        {
            var filters = view.GetComponentsInChildren<MeshFilter>();
            MeshFilter Part(string name) => filters.Single(f => f.name == name);
            float k = 1.5f/spec.HeightMm;
            var c = CanProfile.Of(spec);
            var shell = Part("캔");
            Assert.AreSame(Resources.Load<Material>("Materials/StageSteel"),shell.GetComponent<Renderer>().sharedMaterial);
            var cap = Part("캡");
            var roll = Part("분리막 층");
            Assert.AreEqual(exploded*1.42f*1.5f,cap.transform.localPosition.y,.0001f);
            Assert.AreEqual(exploded*1.02f*1.5f,roll.transform.parent.localPosition.y,.0001f);
            if (spec.Tabless)
            {
                var disc = Part("아래 집전판");
                var pad = Part("cyf_insulator");
                Assert.AreEqual(c.Insulator*k,pad.sharedMesh.bounds.size.y,.0001f);
                Assert.AreEqual(pad.sharedMesh.bounds.max.y,disc.transform.localPosition.y,.0001f);
                Assert.AreSame(roll.transform.parent,Part("cyf_high_band").transform.parent);
                Assert.Greater(Part("cyf_plug_head").transform.localPosition.y,cap.transform.localPosition.y);
            }
            else
            {
                Assert.AreEqual(cap.transform.localPosition,Part("cyf_button").transform.localPosition);
                Assert.AreEqual(cap.transform.localPosition,Part("cyf_washer").transform.localPosition);
                Assert.GreaterOrEqual(filters.Count(f => f.name == "cyf_vent"),2);
                Assert.Less(Part("cyf_diaphragm").sharedMesh.bounds.max.y,Part("cyf_valve").sharedMesh.bounds.min.y);
                var button = Part("cyf_button").sharedMesh.bounds;
                var washer = Part("cyf_washer").sharedMesh;
                Assert.Greater(button.max.y,washer.bounds.max.y);
                float opening = washer.vertices.Where(v => v != Vector3.zero).Min(v => new Vector2(v.x,v.z).magnitude);
                foreach (var vent in filters.Where(f => f.name == "cyf_vent"))
                    Assert.Greater(opening,vent.sharedMesh.bounds.extents.x);
                if (finished && exploded == 0f)
                {
                    // 완성품 앞쪽 가스 구멍을 향한 시선이 말린 끝이나 절연 고리에 막히지 않는다.
                    var hole = cap.transform.TransformPoint(new Vector3(0,button.min.y,-button.extents.z*1.05f));
                    foreach (var part in filters)
                        Assert.IsFalse(BlocksView(part.GetComponent<Renderer>(),view.Cam.transform.position,hole),part.name);
                }
            }
        }

        static void CheckWinding(MeshFilter[] active)
        {
            for (int i = 0; i < 4; i++)
            {
                var feed = active.Single(f => f.name == "cyl_feed_"+i).sharedMesh;
                var roll = active.Single(f => f.name == "cyl_spiral_"+i).sharedMesh;
                var a = feed.vertices;
                var b = roll.vertices;
                int last = (int)feed.GetIndexCount(0)/24*8;
                for (int j = 0; j < 4; j++)
                    Assert.LessOrEqual(Vector3.Distance(a[last+j], b[j]), .0001f);
                Vector3 Direction(Vector3[] v, int at) => (v[at+8]+v[at+11])-(v[at]+v[at+3]);
                Assert.LessOrEqual(Vector3.Angle(Direction(a, last-8), Direction(b, 0)), 1f);
            }
        }

        // 기존 IT-94와 IT-96이 전 단계의 기본 도형과 모델 한도를 함께 검사한다.
        // IT-102는 기존 EditMode 전체를 실행한 결과로 확인한다.
        [TestCase(false)]
        [TestCase(true)]
        public void IT100_IT101_IT103_MountsAndMeshReuse(bool fallback)
        {
            var request = GameSession.Request;
            bool persist = GameSession.Persist, force = WorkModels.ForcePrimitives;
            var go = new GameObject("machine");
            try
            {
                GameSession.Persist = false;
                WorkModels.ForcePrimitives = fallback;
                var view = go.AddComponent<WorkpieceView>();
                view.Visible = true;
                var visual = new VisualParams();
                foreach (var size in new[] { "18650", "21700", "4680", "4695", "46120" })
                {
                    string method = size.StartsWith("46") ? "winding_tabless" : "winding";
                    GameSession.Request = new SimulateRequest { CellType = "cylindrical", StackingMethod = method }
                        .With(method, "can_size", size);
                    var w = WorkpieceSpec.From(GameSession.Backend.Simulate(GameSession.Request).Result, GameSession.Request);
                    var chain = ProcessCatalog.Keys();
                    void Draw(string id, int j, float t)
                    {
                        var state = WorkpieceTimeline.At(chain, chain.IndexOf(id), j, t);
                        view.Show(state, w, id, DetailCatalog.For(id)[j].Tag, t, visual, 0f);
                    }
                    foreach (string id in new[] { "cyl_wind", "cyl_bead" })
                        for (int j = 0; j < DetailCatalog.For(id).Length; j++)
                        {
                            Draw(id, j, .6f);
                            var active = go.GetComponentsInChildren<MeshFilter>();
                            Assert.Greater(active.Length, 10);
                            if (id == "cyl_wind" && j == 1) CheckWinding(active);
                            Assert.LessOrEqual(active.Sum(f => (long)f.sharedMesh.GetIndexCount(0)/3), 120000);
                            Assert.LessOrEqual(active.Where(f => f.name.StartsWith("cyl_spiral_") || f.name.StartsWith("cyl_feed_"))
                                .Sum(f => (long)f.sharedMesh.GetIndexCount(0)/3), 16000);
                        }
                    Draw("cyl_wind", 2, 1f);
                    var arm = go.GetComponentsInChildren<Transform>().Single(t => t.name == "cyf_arm");
                    Assert.Greater(arm.localPosition.x, WinderLayout.Hub + .55f);
                    foreach (float time in new[] { 0f, .21f, .6f, 1f })
                    {
                        Draw("cyl_bead", 0, time);
                        CheckBeader(view, fallback);
                    }
                    string web = w.Tabless ? "cyl_notch" : "cyl_tab";
                    string transfer = w.Tabless ? "cyl_disc" : "cyl_move";
                    view.Cam.aspect = 1.6f;
                    foreach (string id in new[] { web, transfer })
                        for (int j = 0; j < DetailCatalog.For(id).Length; j++)
                        {
                            string tag = DetailCatalog.For(id)[j].Tag;
                            foreach (float time in new[] { 0f, .15f, .6f, .95f, 1f })
                            {
                                Draw(id,j,time);
                                CheckVerticalRods(view,id,tag);
                            }
                            // 다른 무대에서 들어와 카메라 이동이 끝난 자세를 검사한다.
                            Draw("cyl_bead",0,1f);
                            Draw(id,j,.60f);
                            CheckStation(view,w,id,tag);
                            if (id == "cyl_disc" && tag == "weld")
                            {
                                Draw(id,j,.94f);
                                CheckStation(view,w,id,tag);
                            }
                            Assert.LessOrEqual(go.GetComponentsInChildren<MeshFilter>()
                                .Sum(f => (long)f.sharedMesh.GetIndexCount(0)/3),120000,id+tag);
                        }
                    var seals = new[] { "cyl_insert", w.Tabless ? "cyl_terminal" : "cyl_bottom",
                        w.Tabless ? "cyl_crimp_hole" : "cyl_crimp", w.Tabless ? "cyl_dry_hole" : "cyl_dry",
                        w.Tabless ? "cyl_fill_hole" : "cyl_fill", w.Tabless ? "cyl_plug" : "cyl_sleeve" };
                    foreach (var id in seals)
                        for (int j = 0; j < DetailCatalog.For(id).Length; j++)
                        {
                            Draw(web,0,1);
                            if (DetailCatalog.For(id)[j].Tag == "out")
                                CheckExit(time => Draw(id,j,time),view,w.CanSize);
                            foreach (float time in new[] { 0f,.21f,.6f,.94f,1f })
                            {
                                Draw(id,j,time);
                                CheckSeal(view,w,id,DetailCatalog.For(id)[j].Tag,time);
                                Assert.LessOrEqual(go.GetComponentsInChildren<MeshFilter>()
                                    .Sum(f => (long)f.sharedMesh.GetIndexCount(0)/3),120000,id);
                            }
                        }
                    if (w.Tabless)
                    {
                        Draw("cyl_bead",0,1f);
                        var terminal = go.GetComponentsInChildren<Transform>().Single(t => t.name == "cyf_terminal" &&
                            t.parent.name == "cyl_cell");
                        Assert.AreEqual(16f/46f, terminal.localScale.x/(w.DiaMm*1.5f/w.HeightMm),.003f);
                        Assert.AreEqual(-1.5f/w.HeightMm,terminal.localPosition.y-terminal.localScale.y,.0001f);
                    }
                    var filters = go.GetComponentsInChildren<MeshFilter>(true);
                    var names = new HashSet<string>(filters.Where(f => f.sharedMesh != null).Select(f => f.sharedMesh.name));
                    var models = Resources.LoadAll<Mesh>("Models/cylinder_frames");
                    Assert.IsNotEmpty(models);
                    foreach (var mesh in models)
                    {
                        StringAssert.StartsWith("cyf_", mesh.name);
                        // 같은 파일의 라인 설비는 아래에서 두 라인을 모두 지어 확인한다.
                        if (mesh.name.StartsWith("cyf_line_"))
                        {
                            Assert.IsFalse(names.Contains(mesh.name), mesh.name);
                            continue;
                        }
                        Assert.AreEqual(!fallback, names.Contains(mesh.name), mesh.name);
                        if (!fallback) Assert.AreSame(mesh, WorkModels.Find(mesh.name));
                    }
                    foreach (var part in filters)
                    {
                        var holder = part.transform.parent;
                        if (holder != null && holder.name.StartsWith("cyf_") && holder.parent != null &&
                            holder.name.StartsWith(holder.parent.name + "_") &&
                            (part.name == "Cube" || part.name == "Cylinder"))
                            Assert.IsTrue(fallback, holder.name);
                    }
                    var objects = go.GetComponentsInChildren<Transform>(true);
                    var meshes = filters.Select(f => f.sharedMesh).ToArray();
                    var live = Resources.FindObjectsOfTypeAll<Mesh>();
                    for (int i = 0; i < 100; i++)
                    {
                        Draw(web,i%DetailCatalog.For(web).Length,i/99f);
                        Draw(transfer,i%DetailCatalog.For(transfer).Length,i/99f);
                        var seal = seals[i%seals.Length];
                        Draw(seal,i/seals.Length%DetailCatalog.For(seal).Length,i/99f);
                        int stage = i%4;
                        Draw(stage == 3 ? "cyl_bead" : "cyl_wind", stage%3, i/99f);
                    }
                    CollectionAssert.IsSubsetOf(Resources.FindObjectsOfTypeAll<Mesh>(), live);
                    CollectionAssert.AreEqual(objects, go.GetComponentsInChildren<Transform>(true));
                    CollectionAssert.AreEqual(meshes, go.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh));
                    Draw(chain.First(id => DetailCatalog.KindOf(id) == "wetting"),0,.6f);
                    CheckCell(view,w,0f);
                    foreach (float exploded in new[] { 0f, 1f })
                    {
                        view.ShowFinished(w,exploded,0f,30f,1f);
                        CheckCell(view,w,exploded,true);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                GameSession.Request = request;
                GameSession.Persist = persist;
                WorkModels.ForcePrimitives = force;
            }
        }

        // 화면 좌표는 아래로 갈수록 커진다. 4680 라인에서 건조기, 주액기, 구멍 막음 용접기 순으로 놓이는 경우.
        [Test]
        public void IT101_LabelsStayNearTheirMachines()
        {
            var taken = new List<Rect> { new Rect(850, 562, 80, 26) };
            var filler = new Rect(756, 558, 102, 26);
            float up = FactoryController.LabelLift(filler, taken);
            Assert.AreEqual(24f, up, .01f, "이웃과 크게 겹치면 한 칸 위로");
            filler.y -= up;
            taken.Add(filler);
            var plug = new Rect(672, 558, 105, 26);
            float slip = FactoryController.LabelLift(plug, taken);
            Assert.AreEqual(-4f, slip, .01f, "살짝 걸리면 두 칸 올리지 않고 조금 내림");
            plug.y -= slip;
            foreach (var q in taken) Assert.IsFalse(q.Overlaps(plug));
            Assert.AreEqual(0f, FactoryController.LabelLift(new Rect(0, 0, 80, 26), taken));
        }

        [TestCase("winding", 16)]
        [TestCase("winding_tabless", 17)]
        public void IT13_CylinderEquipmentIsTappable(string method, int expected)
        {
            var lineGo = new GameObject("line");
            var camGo = new GameObject("cam", typeof(Camera));
            try
            {
                var line = lineGo.AddComponent<FactoryLine>();
                line.Build(method);
                Assert.AreEqual(expected, line.Nodes.Count);
                var cam = camGo.GetComponent<Camera>();
                var cc = camGo.AddComponent<CameraController>();
                camGo.transform.rotation = Quaternion.Euler(CameraController.Pitch, CameraController.Yaw, 0f);
                cam.orthographic = true;
                cc.Bounds = line.WorldBounds();
                cc.DefaultFocus = line.Center();
                cc.FitWidth = FactoryLine.LineLength;
                cc.ResetView();
                Physics.SyncTransforms();
                foreach (var n in line.Nodes)
                {
                    var box = n.GetComponent<BoxCollider>();
                    Assert.IsNotNull(box, n.StepId);
                    Assert.Greater(Mathf.Min(box.size.x, box.size.z), .5f, n.StepId);
                    var center = cam.WorldToScreenPoint(n.transform.TransformPoint(box.center));
                    Assert.IsTrue(Physics.Raycast(cam.ScreenPointToRay(center), out var hit, 500f), n.StepId);
                    Assert.AreSame(n, hit.collider.GetComponentInParent<EquipmentNode>(), n.StepId);
                }
            }
            finally
            {
                Object.DestroyImmediate(lineGo);
                Object.DestroyImmediate(camGo);
            }
        }

        // 라인의 삼각형과 그리는 부품 수는 숨겨 둔 제품까지 모두 센다.
        [TestCase(false)]
        [TestCase(true)]
        public void IT100_IT101_LineModelsAndVisibility(bool fallback)
        {
            bool force = WorkModels.ForcePrimitives;
            var go = new GameObject("factory");
            try
            {
                WorkModels.ForcePrimitives = fallback;
                var line = go.AddComponent<FactoryLine>();
                var used = new HashSet<Mesh>();
                foreach (string method in new[] { "winding", "winding_tabless" })
                {
                    line.Build(method);
                    var nodes = line.Nodes.Where(n => !n.StepId.Contains(".")).ToArray();
                    Assert.AreEqual(method == "winding" ? 10 : 11, nodes.Length);
                    foreach (var n in nodes)
                    {
                        var parts = n.GetComponentsInChildren<Renderer>(true);
                        string id = n.StepId;
                        Assert.LessOrEqual(parts.Length, 60, id);
                        long triangles = 0;
                        foreach (var part in parts)
                        {
                            var mesh = part.GetComponent<MeshFilter>().sharedMesh;
                            for (int i = 0; i < mesh.subMeshCount; i++) triangles += (long)mesh.GetIndexCount(i)/3;
                            if (mesh.name.StartsWith("cyf_line_"))
                            {
                                Assert.IsFalse(fallback);
                                Assert.AreSame(mesh, WorkModels.Find(mesh.name));
                                Assert.Less((part.transform.lossyScale-Vector3.one).magnitude, .0001f, mesh.name);
                                used.Add(mesh);
                            }
                        }
                        Assert.LessOrEqual(triangles, 6000, id);
                        Assert.IsTrue(parts.Any(r => r.name.StartsWith("cyf_line_") && r.name.EndsWith("_white")), id);
                        Assert.IsTrue(parts.Any(r => r.name.EndsWith("_glass") && r.sharedMaterial == WorkpieceView.Glass), id);
                        foreach (string part in new[] { "tower_red", "tower_gold", "tower_green", "console_blue" })
                            Assert.IsTrue(parts.Any(r => r.name == "cyf_line_"+part), id+"/"+part);
                        CheckLineColors(n, parts);
                        var box = n.LocalBox;
                        box.center += n.transform.localPosition;
                        foreach (var other in line.Nodes)
                        {
                            if (n == other) continue;
                            var neighbor = other.LocalBox;
                            neighbor.center += other.transform.localPosition;
                            Assert.IsFalse(box.Intersects(neighbor), id+"/"+other.StepId);
                        }
                        if (id == "cell_drying" || id == "aging_degassing" || id == "formation")
                        {
                            Assert.Greater(n.CoverCount, 0);
                            CheckLineView(n, parts);
                        }
                        if (id == "cyl_finish") CheckFinisher(line, n, parts, method == "winding_tabless");
                        foreach (float t in new[] { .06f, .24f, .37f, .62f, .88f })
                        {
                            line.SetPassing(id, t);
                            line.AnimatorOf(id).Advance(.41f);
                            CheckLineView(n, parts);
                        }
                        line.SetPassing(null, 0);
                    }
                }
                var models = Resources.LoadAll<Mesh>("Models/cylinder_frames").Where(m => m.name.StartsWith("cyf_line_")).ToArray();
                Assert.IsNotEmpty(models);
                foreach (var model in models) Assert.AreEqual(!fallback, used.Contains(model), model.name);
            }
            finally
            {
                Object.DestroyImmediate(go);
                WorkModels.ForcePrimitives = force;
            }
        }

        static void CheckFinisher(FactoryLine line, EquipmentNode n, Renderer[] parts, bool tabless)
        {
            if (tabless)
            {
                var beam = parts.Single(r => r.name == "cyf_line_plug_beam");
                Assert.IsFalse(beam.gameObject.activeSelf);
                foreach (float t in new[] { .10f, .32f, .48f, .60f })
                {
                    line.SetPassing(n.StepId, t);
                    Assert.AreEqual(t == .32f, beam.gameObject.activeSelf);
                }
                line.SetPassing(null, 0);
                Assert.IsFalse(beam.gameObject.activeSelf);
                return;
            }

            var cell = parts.Single(r => r.name == "cyf_line_cell" && r.transform.localPosition.x < 0);
            var tube = parts.Single(r => r.name == "cyf_line_wrap");
            var head = n.transform.Find("cyf_line_sleeve");
            float home = head.localPosition.y;
            var block = new MaterialPropertyBlock();
            Color BaseColor(Renderer r)
            {
                r.GetPropertyBlock(block);
                return block.GetColor("_BaseColor");
            }
            var bare = BaseColor(parts.Single(r => r.name == "cyf_line_cell" && r != cell));
            Assert.AreNotEqual(bare, BaseColor(tube));
            Assert.Greater(home, tube.bounds.max.y);
            CheckLineView(n, parts);
            foreach (float t in new[] { .32f, .50f, .60f, .70f, .75f, .88f })
            {
                line.SetPassing(n.StepId, t);
                line.AnimatorOf(n.StepId).Advance(.41f);
                Assert.AreEqual(t >= .50f, cell.gameObject.activeSelf);
                Assert.AreEqual(cell.gameObject.activeSelf, tube.gameObject.activeSelf);
                if (t < .50f) continue;
                Assert.AreEqual(bare, BaseColor(cell));
                Assert.Greater(tube.transform.localScale.x, cell.transform.localScale.x);
                Assert.Greater(tube.bounds.max.y, cell.bounds.max.y);
                if (t <= .60f) Assert.Greater(tube.bounds.min.y, cell.bounds.max.y);
                if (t < .75f) Assert.AreEqual(head.position.y, tube.bounds.max.y, .001f);
                else
                {
                    Assert.AreEqual(home, head.localPosition.y, .001f);
                    Assert.AreEqual(cell.bounds.min.y, tube.bounds.min.y, .02f);
                    Assert.AreEqual(cell.bounds.max.y, tube.bounds.max.y, .02f);
                }
                CheckLineView(n, parts);
            }
            line.SetPassing(null, 0);
        }

        // 등록이 빠진 부품은 선택과 흐리게 처리에 반응하지 않는다.
        static void CheckLineColors(EquipmentNode node, Renderer[] parts)
        {
            var block = new MaterialPropertyBlock();
            Color Read(Renderer r)
            {
                r.GetPropertyBlock(block);
                return block.GetColor("_BaseColor");
            }
            var colors = parts.Select(Read).ToArray();
            node.SetSelected(true);
            for (int i = 0; i < parts.Length; i++)
                Assert.AreNotEqual(colors[i], Read(parts[i]), node.StepId+"/"+parts[i].name);
            node.SetSelected(false);
            node.SetDimmed(true);
            for (int i = 0; i < parts.Length; i++)
                Assert.AreNotEqual(colors[i], Read(parts[i]), node.StepId+"/"+parts[i].name);
            node.SetDimmed(false);
            CollectionAssert.AreEqual(colors, parts.Select(Read).ToArray());
        }

        // 정사영이라 각 표면에서 시점으로 향하는 선은 평행하다. 앞면의 양쪽과 가운데를 검사한다.
        static void CheckLineView(EquipmentNode node, Renderer[] parts)
        {
            var direction = Quaternion.Euler(CameraController.Pitch, CameraController.Yaw, 0)*Vector3.back;
            var tube = parts.SingleOrDefault(r => r.name == "cyf_line_wrap" && r.gameObject.activeInHierarchy);
            int count = 0;
            foreach (var cell in parts)
            {
                if (!cell.gameObject.activeInHierarchy || cell.name != "cyf_line_cell") continue;
                count++;
                int visible = 0;
                float radius = cell.transform.lossyScale.x*.5f;
                bool roll = cell.transform.parent == node.transform &&
                    Mathf.Abs(Vector3.Dot(cell.transform.up, node.transform.forward)) > .9f;
                // 누운 롤은 가운데 축과 앞 너트를 빼고 실제 감긴 띠의 면을 본다.
                float side = roll ? .85f : .57f;
                foreach (float u in new[] { -side, 0f, side })
                {
                    float front = roll ? cell.transform.lossyScale.y : radius*Mathf.Sqrt(1f-u*u);
                    var point = cell.transform.position+node.transform.right*(radius*u)-node.transform.forward*front;
                    var eye = point+direction*CameraController.Distance;
                    var ray = new Ray(eye, -direction);
                    // 같은 축의 튜브가 실제로 이 선을 덮으면 그 앞면까지의 가림을 검사한다.
                    Renderer surface = cell;
                    if (tube != null && Mathf.Abs(tube.transform.localPosition.x-cell.transform.localPosition.x) < .001f)
                    {
                        float fraction = SurfaceFraction(tube, eye, point, true);
                        if (fraction < 1f)
                        {
                            point = Vector3.Lerp(eye, point, fraction);
                            surface = tube;
                        }
                    }
                    bool blocked = false;
                    foreach (var r in parts)
                    {
                        if (r == cell || r == surface || !r.gameObject.activeInHierarchy || r.sharedMaterial == WorkpieceView.Glass) continue;
                        if (r.bounds.IntersectRay(ray, out float hit) && hit < CameraController.Distance &&
                            BlocksView(r, eye, point))
                        {
                            blocked = true;
                            break;
                        }
                    }
                    if (!blocked) visible++;
                }
                Assert.GreaterOrEqual(visible, 2, node.StepId+"/"+cell.transform.localPosition);
            }
            if (node.StepId != "cyl_prep") Assert.Greater(count, 0, node.StepId);
        }
    }
}
