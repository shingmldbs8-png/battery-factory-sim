// SEI 애니메이션 EditMode 테스트 (docs/design/11_sei_animation.md 11.5).
// UT-60 그림 변수 · UT-61 갇힌 리튬 · UT-62 장면 경계 · UT-63 두께 성장 · UT-64 전자·이온 위치 · UT-65 결정적
using System.Collections.Generic;
using System.Linq;
using BatteryFactory.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace BatteryFactory.App.Tests
{
    public class SeiAnimationTests
    {
        static StepResult Formation(double ice, double sei, double gas) => new StepResult
        {
            StepId = "formation",
            Outputs = new Dictionary<string, Metric>
            {
                ["ice_pct"] = new Metric { Value = ice * 100.0, Confidence = "trend" },
                ["sei_quality_idx"] = new Metric { Value = sei, Confidence = "trend" },
                ["gas_idx"] = new Metric { Value = gas, Confidence = "trend" },
            },
        };

        // ── UT-60 엔진 값 → 그림 변수 ──
        [Test]
        public void UT60_ParamsFromResult()
        {
            var good = SeiParams.From(Formation(0.88, 1.0, 0.5), 1f);
            Assert.IsTrue(good.FromResult);
            Assert.AreEqual(1f, good.Uniform, 1e-5);
            Assert.AreEqual(0, good.Cracks);
            Assert.AreEqual(6, good.Bubbles);

            var bad = SeiParams.From(Formation(0.70, 0.3, 2.0), 2f);
            Assert.AreEqual(0f, bad.Uniform, 1e-5);
            Assert.AreEqual(3, bad.Cracks);
            Assert.AreEqual(16, bad.Bubbles, "위쪽 경계에서 잘림");
            Assert.AreEqual(3, SeiParams.From(Formation(0.88, 1.0, -1.0), 1f).Bubbles, "아래쪽 경계에서 잘림");
            Assert.Greater(bad.FinalThickness, good.FinalThickness);

            var none = SeiParams.From(null, 1f);
            Assert.IsFalse(none.FromResult, "결과가 없으면 기준값");
            Assert.AreEqual(SeiParams.RefIce, none.Ice);
        }

        // ── UT-61 갇힌 리튬 = round(24 × (1 − ICE)) ──
        [Test]
        public void UT61_TrappedLithium()
        {
            Assert.AreEqual(3, SeiParams.From(Formation(0.88, 1, 0.5), 1f).Trapped);
            Assert.AreEqual(7, SeiParams.From(Formation(0.70, 1, 0.5), 1f).Trapped);
            var f = SeiScene.Evaluate(11f, SeiParams.From(Formation(0.70, 1, 0.5), 1f));
            Assert.AreEqual(7, f.Ions.Count(i => i.Flag), "⑤에서도 막 속에 남음");
        }

        // ── UT-62 장면 경계 ──
        [Test]
        public void UT62_SceneBoundaries()
        {
            var at = new[] { 0f, 1.5f, 4f, 7f, 9f, 11.99f, 12f, 13.6f };
            var want = new[] { 1, 2, 3, 4, 5, 5, 1, 2 };
            for (int i = 0; i < at.Length; i++)
                Assert.AreEqual(want[i], SeiScene.SceneAt(at[i]), "t = " + at[i]);
        }

        // ── UT-63 두께: 늘기만 하고, 점점 느려짐 ──
        [Test]
        public void UT63_ThicknessSelfLimiting()
        {
            var p = SeiParams.Reference();
            float prev = -1f;
            for (float t = 0f; t < SeiScene.Loop; t += 0.1f)
            {
                float th = SeiScene.Thickness(t, p);
                Assert.GreaterOrEqual(th, prev - 1e-6f, "t = " + t);
                prev = th;
            }
            Assert.AreEqual(0f, SeiScene.Thickness(3.9f, p), "③ 전엔 막이 없음");
            const float h = 0.05f;
            float startSlope = (SeiScene.Thickness(4f + h, p) - SeiScene.Thickness(4f, p)) / h;
            float endSlope = (SeiScene.Thickness(9f, p) - SeiScene.Thickness(9f - h, p)) / h;
            Assert.Less(endSlope, startSlope * 0.2f);
        }

        // ── UT-64 ⑤ 전자는 막을 넘지 않고, 이온은 흑연 속으로 ──
        [Test]
        public void UT64_ElectronsBlockedIonsPass()
        {
            foreach (var p in new[] { SeiParams.Reference(), SeiParams.From(Formation(0.7, 0.3, 1.5), 2f) })
            {
                for (float t = SeiScene.Starts[4]; t < SeiScene.Loop; t += 0.25f)
                {
                    var f = SeiScene.Evaluate(t, p);
                    Assert.IsTrue(f.Electrons.All(e => e.Pos.x > SeiScene.AnodeL), "t = " + t);
                }
                var end = SeiScene.Evaluate(SeiScene.Loop - 0.01f, p);
                var free = end.Ions.Where(i => !i.Flag).ToList();
                Assert.AreEqual(SeiParams.IonCount - p.Trapped, free.Count);
                Assert.IsTrue(free.All(i => i.Pos.x > SeiScene.AnodeL), "갇히지 않은 이온은 모두 흑연 안");
            }
        }

        // ── UT-65 결정적 ──
        [Test]
        public void UT65_Deterministic()
        {
            var p = SeiParams.From(Formation(0.8, 0.6, 0.9), 1.4f);
            for (float t = 0f; t < SeiScene.Loop; t += 0.7f)
            {
                var a = SeiScene.Evaluate(t, p);
                var b = SeiScene.Evaluate(t, p);
                CollectionAssert.AreEqual(a.Band, b.Band);
                CollectionAssert.AreEqual(a.Ions.Select(x => x.Pos).ToList(), b.Ions.Select(x => x.Pos).ToList());
                CollectionAssert.AreEqual(a.Bubbles.Select(x => x.Pos).ToList(), b.Bubbles.Select(x => x.Pos).ToList());
            }
        }

        // ── IT-60 제작 연출 포메이션: 지금 결과 값으로 새 그림 ──
        [Test]
        public void IT60_ProductionUsesSeiAnimation()
        {
            var r = GameSession.Backend.Simulate(new SimulateRequest()).Result;
            var fr = r.Steps.First(s => s.StepId == "formation");
            var vp = VisualParams.Current("formation", fr);
            Assert.IsNotNull(vp.Sei);
            Assert.IsTrue(vp.Sei.FromResult, "결과 값으로 채움");
            Assert.AreEqual((float)fr.Outputs["ice_pct"].Value / 100f, vp.Sei.Ice, 1e-5);

            var cross = new CrossSectionView();
            cross.Set("sei", vp, 0f, "load");
            Assert.IsTrue(cross.SeiActive);
            Assert.AreEqual(1, cross.SeiSceneNo, "트레이 장착 = ① 준비");
            var seen = new List<int>();
            for (float t = 0f; t <= 1f; t += 0.02f)
            {
                cross.Set("sei", vp, t, "charge");
                if (seen.Count == 0 || seen[seen.Count - 1] != cross.SeiSceneNo) seen.Add(cross.SeiSceneNo);
            }
            CollectionAssert.AreEqual(new[] { 2, 3, 4, 5 }, seen, "첫 충전 = ②~⑤ 순서대로 (ST-60)");
            StringAssert.Contains("이온만 통과", cross.SeiCaption);

            cross.Set("sei", vp, 0.5f, "discharge");
            Assert.IsFalse(cross.SeiActive, "충방전 단계는 기존 그림");
            Assert.AreEqual(DetailCatalog.SeiStageSeconds, DetailCatalog.SecondsOf("formation", "charge"));
        }

        static void WithSession(System.Action body)
        {
            var req = GameSession.Clone(GameSession.Request);
            var level = GameSession.Level;
            GameSession.Persist = false;
            try { body(); }
            finally
            {
                GameSession.Request = req;
                GameSession.Level = level;
                GameSession.Persist = true;
            }
        }

        // ── IT-61 포메이션 조건을 바꾸면 열린 창의 그림이 바뀜 ──
        [Test]
        public void IT61_OverlayFollowsConditionChange()
        {
            WithSession(() =>
            {
                GameSession.Level = Levels.Intermediate;
                GameSession.Request = new SimulateRequest().With("formation", "c_rate", 0.1);
                var ov = new SeiOverlay();
                var slow = ov.CurrentParams;
                Assert.IsTrue(slow.FromResult, "열 때 엔진으로 계산");
                GameSession.Request = new SimulateRequest().With("formation", "c_rate", 1.0);
                ov.Recompute();
                var fast = ov.CurrentParams;
                Assert.AreNotSame(slow, fast, "값이 바뀌면 다시 계산");
                Assert.Greater(fast.Trapped, slow.Trapped, "갇힌 리튬 증가");
                Assert.GreaterOrEqual(fast.Cracks, slow.Cracks);
                Assert.GreaterOrEqual(fast.Bubbles, slow.Bubbles);
                Assert.Greater(fast.Bubbles + fast.Cracks, slow.Bubbles + slow.Cracks, "틈 또는 거품 증가");
                Assert.AreEqual(slow.Ice, ov.ReferenceParams.Ice, 1e-5, "기본 포메이션(0.1C)은 그대로");
                ov.Close();
            });
        }

        // ── IT-62 카드 버튼과 창 조작 ──
        [Test]
        public void IT62_CardButtonAndOverlayControls()
        {
            WithSession(() =>
            {
                GameSession.Level = Levels.Intermediate;
                var panel = new StepPanel();
                panel.ShowProcess(ProcessCatalog.Find("formation"));
                var btn = panel.Root.Q<Button>("btn-sei");
                Assert.IsNotNull(btn, "포메이션 카드에 버튼");
                panel.ShowProcess(ProcessCatalog.Find("hot_aging"));
                Assert.IsNull(panel.Root.Q<Button>("btn-sei"), "다른 공정엔 없음");
                panel.Change.Dispose();

                var ov = new SeiOverlay();
                var host = new VisualElement();
                host.Add(ov);
                Assert.AreEqual(1, ov.View.Scene);
                ov.Jump(1);
                Assert.AreEqual(2, ov.View.Scene);
                ov.Jump(-1);
                ov.Jump(-1);
                Assert.AreEqual(5, ov.View.Scene, "처음에서 뒤로 = 마지막 장면");
                ov.TogglePause();
                float t = ov.Time;
                ov.Advance(0f);
                Assert.AreEqual(t, ov.Time);
                Assert.IsTrue(ov.Paused);
                ov.ToggleCompare();
                Assert.IsTrue(ov.View.SideBySide);
                Assert.IsNotNull(ov.View.Reference.Frame, "추천 칸도 그림");
                int closed = 0;
                ov.Closed += () => closed++;
                ov.Close();
                Assert.IsNull(ov.parent);
                Assert.AreEqual(1, closed);
            });
        }

        // 나쁜 조건이면 틈·거품이 실제로 그림에 나타남 (AT-13 보조)
        [Test]
        public void UT63b_BadConditionsShowCracksAndBubbles()
        {
            var good = SeiScene.Evaluate(11f, SeiParams.Reference());
            var bad = SeiScene.Evaluate(11f, SeiParams.From(Formation(0.7, 0.3, 1.5), 2f));
            Assert.AreEqual(0, good.Band.Count(b => b == 0f));
            Assert.AreEqual(3, bad.Band.Count(b => b == 0f));
            Assert.Greater(SeiScene.Evaluate(8f, SeiParams.From(Formation(0.7, 0.3, 1.5), 2f)).Bubbles.Count,
                SeiScene.Evaluate(8f, SeiParams.Reference()).Bubbles.Count);
        }
    }
}
