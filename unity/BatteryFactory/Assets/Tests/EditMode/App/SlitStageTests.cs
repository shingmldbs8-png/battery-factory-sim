// 슬리팅 확대 무대 시범 (docs/design/13_visual_pilot.md 13.6): UT-80~84, IT-80~83
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace BatteryFactory.App.Tests
{
    public class SlitStageTests
    {
        const float HalfT = 0.10f, HalfP = 0.07f;

        static IEnumerable<(string name, WebPath path)> AllPaths()
        {
            foreach (float g in new[] { 0f, 0.5f, 1f })
                yield return ($"온 폭 {g}", SlitLayout.Main(new WebPath(), SlitLayout.UnwindR(1f, 1f, 1f, g, HalfT), HalfT));
            foreach (bool up in new[] { true, false })
                foreach (float r in new[] { 0f, 0.5f, 1f })
                    yield return ($"띠 {(up ? "위" : "아래")} {r}", SlitLayout.Strip(new WebPath(), up, SlitLayout.RewindR(1f, r, HalfP), HalfP, 5.9f));
            yield return ("자투리", SlitLayout.Scrap(new WebPath()));
        }

        // ── UT-80 이음매가 끊기거나 꺾이지 않는다 ──
        [Test]
        public void UT80_PathIsSmoothAtJoints()
        {
            foreach (var (name, p) in AllPaths())
            {
                Assert.Greater(p.Count, 2, name);
                for (int i = 1; i < p.Count; i++)
                {
                    float s = p.StartOf(i);
                    var a = p.At(s - 1e-4f);
                    var b = p.At(s + 1e-4f);
                    Assert.LessOrEqual(Vector2.Distance(a.Pos, b.Pos) - 2e-4f, 1e-4f, $"{name} 이음매 {i} 위치");
                    Assert.LessOrEqual(Vector2.Angle(a.Dir, b.Dir), 1f, $"{name} 이음매 {i} 방향");
                }
            }
        }

        // ── UT-81 감긴 구간은 롤 중심에서 반지름만큼 떨어져 있다 ──
        [Test]
        public void UT81_WrappedPartFollowsRoll()
        {
            foreach (bool up in new[] { true, false })
            {
                float r = SlitLayout.RewindR(1f, 0.6f, HalfP) - HalfP;
                var p = SlitLayout.Strip(new WebPath(), up, r + HalfP, HalfP, 5.9f);
                var c = up ? SlitLayout.RewindUp : SlitLayout.RewindDown;
                int last = p.Count - 1;
                Assert.IsTrue(p.IsArc(last));
                for (int k = 0; k <= 20; k++)
                {
                    var q = p.At(p.StartOf(last) + p.LengthOf(last) * k / 20f);
                    Assert.AreEqual(r, Vector2.Distance(q.Pos, c), 1e-3f);
                }
            }
            // 압착 롤 앞에서는 롤 표면을 따라 얇아지고, 지나면 그대로다
            Assert.AreEqual(HalfT, SlitLayout.CoatAt(SlitLayout.NipX - 0.5f, HalfT, HalfP), 1e-5f);
            Assert.AreEqual(HalfP, SlitLayout.CoatAt(SlitLayout.NipX, HalfT, HalfP), 1e-5f);
            Assert.AreEqual(HalfP, SlitLayout.CoatAt(0f, HalfT, HalfP), 1e-5f);
        }

        // ── UT-82 롤 둘레 속도 = 띠 속도 ──
        [Test]
        public void UT82_RollSurfaceSpeedMatchesWeb()
        {
            foreach (float r in new[] { SlitLayout.NipR, SlitLayout.GuideR, 0.3f })
            {
                float surface = SlitLayout.SpinDeg(0.55f, r) * Mathf.Deg2Rad * r;
                Assert.AreEqual(0.55f, surface, 0.55f * 0.01f);
            }
        }

        // ── UT-83 띠와 감김 롤의 가운데가 맞고, 폭의 합이 원래 폭 ──
        [Test]
        public void UT83_LanesMatchRewindRollsAndKeepWidth()
        {
            var lanes = MachineCycle.SlitLanes(SlitLayout.BladeZ, -SlitLayout.HalfWeb, SlitLayout.HalfWeb);
            Assert.AreEqual(2, lanes.Count(l => !l.scrap));
            Assert.AreEqual(2, lanes.Count(l => l.scrap));
            Assert.AreEqual(2f * SlitLayout.HalfWeb, lanes.Sum(l => l.z1 - l.z0), 1e-4f);
            var strips = lanes.Where(l => !l.scrap).ToList();
            for (int i = 0; i < 2; i++)
                Assert.AreEqual(SlitLayout.RewindZ(i == 1), (strips[i].z0 + strips[i].z1) * 0.5f, 1e-4f);
        }

        // ── UT-84 롤이 커져도 바닥·칼·다른 롤과 겹치지 않는다 ──
        [Test]
        public void UT84_RollsNeverCollide()
        {
            float max = SlitLayout.MaxRewindR;
            for (int k = 0; k <= 10; k++)
            {
                float r = SlitLayout.RewindR(1f, k / 10f, HalfP);
                Assert.LessOrEqual(r, max + 1e-4f);
                Assert.Greater(r - 2f * HalfP, SlitLayout.CoreR, "심보다 커야 감긴 띠가 보인다");
            }
            Assert.Greater(SlitLayout.RewindDown.y - max, 0f, "바닥");
            Assert.Greater(Vector2.Distance(SlitLayout.RewindUp, SlitLayout.RewindDown), 2f * max, "위·아래 감김 롤");
            foreach (float ky in new[] { SlitLayout.KnifeUpY, SlitLayout.KnifeDownY })
                foreach (var c in new[] { SlitLayout.RewindUp, SlitLayout.RewindDown })
                    Assert.Greater(Vector2.Distance(new Vector2(SlitLayout.BladeX, ky), c), max + SlitLayout.BladeR, "칼");
            float unwind = SlitLayout.UnwindR(0f, 0f, 0f, 0f, HalfT);
            Assert.Greater(SlitLayout.Unwind.y - unwind, 0f, "풀림 롤 바닥");
            Assert.Greater(Vector2.Distance(SlitLayout.Unwind, new Vector2(SlitLayout.GuideInX, SlitLayout.WebY - SlitLayout.GuideR - HalfT)), unwind + SlitLayout.GuideR, "입구 안내 롤");
            // 위·아래 칼이 서로 겹쳐야 잘린다
            Assert.Less(SlitLayout.KnifeUpY - SlitLayout.BladeR, SlitLayout.KnifeDownY + SlitLayout.BladeR);
        }

        static void WithView(Action<WorkpieceView, List<string>> body)
        {
            GameSession.Backend.Initialize();
            var go = new GameObject("slit");
            try
            {
                var v = go.AddComponent<WorkpieceView>();
                v.Resize(320, 200);
                v.Visible = true;
                body(v, ProcessCatalog.Keys());
            }
            finally { Object.DestroyImmediate(go); }
        }

        static void Draw(WorkpieceView v, List<string> chain, string id, string tag, float t, VisualParams vp, WorkpieceSpec w = null)
        {
            int si = chain.IndexOf(id);
            Assert.GreaterOrEqual(si, 0, id);
            int ki = Array.FindIndex(DetailCatalog.For(id), x => x.Tag == tag);
            v.Show(WorkpieceTimeline.At(chain, si, ki, t), w ?? new WorkpieceSpec(), id, tag, t, vp, 0.05f);
        }

        static readonly (string id, string tag)[] Scenes =
        {
            ("cathode.press", "feed"), ("cathode.press", "press"), ("cathode.slit", "slit"), ("cathode.slit", "rewind"),
            ("anode.press", "feed"), ("anode.press", "press"), ("anode.slit", "slit"), ("anode.slit", "rewind"),
        };

        // ── IT-80 모델 파일이 없어도 기본 도형으로 그려진다 · IT-82 양극·음극, 롤프레스·슬리팅 ──
        [Test]
        public void IT80_IT82_DrawsWithAndWithoutModels()
        {
            Assert.IsNotNull(WorkModels.Find("nip_roll"), "모델 파일이 빌드 자원에 없음");
            foreach (bool primitives in new[] { false, true })
            {
                WorkModels.ForcePrimitives = primitives;
                try
                {
                    WithView((v, chain) =>
                    {
                        foreach (var (id, tag) in Scenes)
                            foreach (float t in new[] { 0f, 0.5f, 1f })
                            {
                                Draw(v, chain, id, tag, t, new VisualParams());
                                var seen = v.GetComponentsInChildren<MeshRenderer>();
                                Assert.Greater(seen.Length, 20, id + tag);
                                foreach (var r in seen)
                                {
                                    Assert.IsNotNull(r.sharedMaterial, r.name);
                                    Assert.IsFalse(float.IsNaN(r.bounds.size.sqrMagnitude) || r.bounds.size.magnitude > 20f, $"{id}/{tag} {t} {r.name} 크기");
                                }
                            }
                    });
                }
                finally { WorkModels.ForcePrimitives = false; }
            }
        }

        /// <summary>무대 전체 삼각형 한도 (설계 13.4 자원 한도, ST-82).</summary>
        [Test]
        public void ST82_TriangleBudget()
        {
            WithView((v, chain) =>
            {
                foreach (var (id, tag) in Scenes)
                    foreach (float t in new[] { 0.3f, 0.65f, 1f })
                    {
                        Draw(v, chain, id, tag, t, new VisualParams { Wear = 1f });
                        long tris = v.GetComponentsInChildren<MeshFilter>().Sum(f => (long)f.sharedMesh.GetIndexCount(0) / 3);
                        Assert.LessOrEqual(tris, 120000, $"{id}/{tag} {t}");
                    }
            });
        }

        /// <summary>모델의 크기·방향이 배치 숫자와 맞는다 (축이 z, 원점이 축 위).</summary>
        [Test]
        public void IT80b_ModelSizesMatchLayout()
        {
            void Check(string name, float dia, float tol)
            {
                var b = WorkModels.Find(name).bounds;
                Assert.AreEqual(dia, b.size.x, tol, name + " 지름 x");
                Assert.AreEqual(dia, b.size.y, tol, name + " 지름 y");
                Assert.AreEqual(0f, b.center.x, 0.01f, name + " 축 x");
                Assert.AreEqual(0f, b.center.y, 0.01f, name + " 축 y");
            }
            Check("nip_roll", SlitLayout.NipR * 2f, 0.01f);
            Check("knife_upper", SlitLayout.BladeR * 2f, 0.01f);
            Check("knife_lower", SlitLayout.BladeR * 2f, 0.01f);
            Check("guide_roll", SlitLayout.GuideR * 2f, 0.01f);
            Check("core", SlitLayout.CoreR * 2f, 0.01f);
            Check("wound_roll", 2f, 0.01f);
            // 옆판의 볼트·표시 상자는 앞(-z)을 본다
            Assert.Less(WorkModels.Find("back_plate").bounds.min.z, -0.02f);
        }

        // ── IT-81 조건이 모양에 반영된다 ──
        [Test]
        public void IT81_ConditionsChangeShape()
        {
            WithView((v, chain) =>
            {
                Draw(v, chain, "cathode.slit", "slit", 1f, new VisualParams { Wear = 0.2f }, new WorkpieceSpec { PressC = 75f });
                float light = v.SlitCoat;
                Assert.IsFalse(v.SlitBurr, "칼이 새것이면 버 없음");
                Draw(v, chain, "cathode.slit", "slit", 1f, new VisualParams { Wear = 0.8f }, new WorkpieceSpec { PressC = 60f });
                Assert.Less(v.SlitCoat, light, "세게 누르면 얇아진다");
                Assert.IsTrue(v.SlitBurr, "칼이 닳으면 버");
                Draw(v, chain, "cathode.slit", "slit", 1f, new VisualParams { Wear = 0.2f, RiskId = "burr", RiskScore = 0.5 });
                Assert.IsTrue(v.SlitBurr, "버 리스크");
            });
        }

        /// <summary>PC는 저장된 값과 관계없이 PC 품질, 휴대 기기·웹은 가벼운 품질.</summary>
        [Test]
        public void UT85_QualityFollowsPlatform()
        {
            Assert.AreEqual("PC", QualitySettings.names[QualityChoice.For(RuntimePlatform.WindowsPlayer)]);
            foreach (var p in new[] { RuntimePlatform.Android, RuntimePlatform.IPhonePlayer, RuntimePlatform.WebGLPlayer })
                Assert.AreEqual("Mobile", QualitySettings.names[QualityChoice.For(p)]);
        }

        // ── IT-83 띠를 다시 그려도 새 메모리를 만들지 않는다 ──
        [Test]
        public void IT83_RibbonDoesNotAllocate()
        {
            var go = new GameObject("ribbon");
            RibbonMesh r = null;
            try
            {
                r = new RibbonMesh(go.transform, "띠", WorkpieceView.Solid);
                var p = new WebPath();
                var layer = new RibbonMesh.Layer { Lo = -0.01f, Hi = 0.01f };
                void Frame(int i)
                {
                    SlitLayout.Strip(p, true, 0.3f + i * 0.001f, HalfP, 5.9f);
                    r.Shape(p, 0f, p.Length, -0.5f, 0f, layer, i * 0.01f);
                }
                for (int i = 0; i < 5; i++) Frame(i);
                Assert.Greater(r.Count, 30, "휘는 구간에 점이 충분해야 한다");
                Assert.That(() => { for (int i = 0; i < 100; i++) Frame(i); }, Is.Not.AllocatingGCMemory());
            }
            finally
            {
                r?.Dispose();
                Object.DestroyImmediate(go);
            }
        }
    }
}
