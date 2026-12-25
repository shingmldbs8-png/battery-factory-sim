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
        {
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
                if (t > 0f && t < 1f) return true;
            }
            return false;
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
                    var filters = go.GetComponentsInChildren<MeshFilter>(true);
                    var names = new HashSet<string>(filters.Where(f => f.sharedMesh != null).Select(f => f.sharedMesh.name));
                    var models = Resources.LoadAll<Mesh>("Models/cylinder_frames");
                    Assert.IsNotEmpty(models);
                    foreach (var mesh in models)
                    {
                        StringAssert.StartsWith("cyf_", mesh.name);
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
                        int stage = i%4;
                        Draw(stage == 3 ? "cyl_bead" : "cyl_wind", stage%3, i/99f);
                    }
                    CollectionAssert.IsSubsetOf(Resources.FindObjectsOfTypeAll<Mesh>(), live);
                    CollectionAssert.AreEqual(objects, go.GetComponentsInChildren<Transform>(true));
                    CollectionAssert.AreEqual(meshes, go.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh));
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
    }
}
