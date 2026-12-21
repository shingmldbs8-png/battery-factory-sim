// 설비 사이클·제품 변형 테스트 (docs/design/12_machine_motion.md 12.6: UT-70~75, IT-70·71, ST-71 일부).
using NUnit.Framework;
using UnityEngine;

namespace BatteryFactory.App.Tests
{
    public class MachineMotionTests
    {
        static int ToolCount(string key) => MachineCycle.Of(key).Tools.Length;

        // ── UT-70 칼·금형이 닿는 순간 변형 시작, 가장 낮은 위상은 접촉 구간 안 ──
        [Test]
        public void UT70_CutStartsAtContact()
        {
            foreach (var key in MachineCycle.CuttingKeys)
            for (int tool = 0; tool < ToolCount(key); tool++)
            {
                var s = MachineCycle.Of(key).Tools[tool];
                float lowest = -1f, firstDeform = -1f, best = -1f;
                for (int i = 0; i <= 2000; i++)
                {
                    float ph = i / 2000f * 0.9999f;
                    float y = MachineCycle.Tool01(key, ph, tool);
                    if (y > best + 1e-6f) { best = y; lowest = ph; }
                    if (firstDeform < 0f && MachineCycle.Deform01(key, ph, tool) > 0f) firstDeform = ph;
                }
                Assert.AreEqual(1f, best, 1e-4, $"{key}/{tool} 맨 아래까지 내려옴");
                Assert.IsTrue(MachineCycle.InContact(key, lowest, tool), $"{key}/{tool} 가장 낮은 곳은 접촉 구간 안");
                Assert.LessOrEqual(Mathf.Abs(firstDeform - s.Touch), 0.05f, $"{key}/{tool} 변형 시작 = 접촉 시작");
                Assert.AreEqual(0f, MachineCycle.Deform01(key, s.Touch - 0.01f, tool), 1e-6, $"{key}/{tool} 닿기 전엔 그대로");
            }
        }

        // ── UT-71 잘라도 길이 합은 그대로 ──
        [Test]
        public void UT71_SplitPreservesLength()
        {
            var (a, b) = MachineCycle.Split(2.5f, 0.8f);
            Assert.AreEqual(2.5f, a + b, 1e-4);
            Assert.AreEqual(0.8f, a, 1e-5);
            var (l, t, r) = MachineCycle.NotchRow(0.5f, 0.15f);
            Assert.AreEqual(0.5f, l + t + r, 1e-4, "낱장 탭 + 자투리 2개 = 원래 폭");
            Assert.AreEqual(0.15f, t, 1e-5);
            Assert.AreEqual(l, r, 1e-4, "탭이 가운데면 양쪽 자투리가 같음");
        }

        // ── UT-72 슬리팅: 칼 n개 → 띠 n−1 + 자투리 2 ──
        [Test]
        public void UT72_SlitLanes()
        {
            var lanes = MachineCycle.SlitLanes(new[] { 0.45f, -0.45f, 0f }, -0.7f, 0.7f);
            int strips = 0, scraps = 0;
            float total = 0f;
            foreach (var (z0, z1, scrap) in lanes)
            {
                if (scrap) scraps++; else strips++;
                total += z1 - z0;
                Assert.Greater(z1, z0);
            }
            Assert.AreEqual(2, strips);
            Assert.AreEqual(2, scraps);
            Assert.AreEqual(1.4f, total, 1e-4, "띠 폭 합 = 웹 폭");
            Assert.AreEqual(1, MachineCycle.SlitLanes(new float[0], -0.7f, 0.7f).Count, "칼 앞쪽은 한 장");
        }

        // ── UT-73 롤프레스: 틈 앞이 두껍고, 세게 누를수록 얇다 ──
        [Test]
        public void UT73_PressThinsAtNip()
        {
            float before = MachineCycle.PressThickness(-2f, -0.6f, 0.24f, 0.1f);
            float after = MachineCycle.PressThickness(0f, -0.6f, 0.24f, 0.1f);
            Assert.AreEqual(0.24f, before, 1e-5);
            Assert.AreEqual(0.1f, after, 1e-5);
            Assert.Greater(MachineCycle.PressedRatio(0.2f), MachineCycle.PressedRatio(0.8f));
        }

        // ── UT-74 성형 깊이는 늘기만 하고 변형 끝에서 목표 ──
        [Test]
        public void UT74_FormDepthMonotonic()
        {
            var s = MachineCycle.Of("forming").Tools[0];
            float prev = 0f;
            for (int i = 0; i <= 200; i++)
            {
                float ph = s.Touch + (s.Hold - s.Touch) * i / 200f;
                float d = MachineCycle.Deform01("forming", ph);
                Assert.GreaterOrEqual(d, prev - 1e-6f);
                prev = d;
            }
            Assert.AreEqual(1f, MachineCycle.Deform01("forming", s.DeformEnd), 1e-5);
            Assert.AreEqual(1f, MachineCycle.Deform01("forming", s.Hold), 1e-5);
        }

        // ── UT-75 같은 위상 → 같은 값, 사이클 반복 ──
        [Test]
        public void UT75_Deterministic()
        {
            foreach (var key in MachineCycle.Specs.Keys)
            for (int tool = 0; tool < ToolCount(key); tool++)
            {
                Assert.AreEqual(MachineCycle.Tool01(key, 0.53f, tool), MachineCycle.Tool01(key, 1.53f, tool), 1e-5, key);
                Assert.AreEqual(MachineCycle.Deform01(key, 0.37f, tool), MachineCycle.Deform01(key, 0.37f, tool), 0, key);
                Assert.AreEqual(0f, MachineCycle.Tool01(key, 0f, tool) * (MachineCycle.Of(key).Tools[tool].Down > 0f ? 1f : 0f), 1e-6, key);
            }
            Assert.AreEqual(0f, MachineCycle.Tool01("없는 공정", 0.5f));
        }

        // ── 애니메이터 Cycle 동작: 부품 자세와 제품 함수가 같은 위상을 받는다 ──
        [Test]
        public void UT75b_AnimatorCycleSharesPhase()
        {
            var go = new GameObject("t");
            try
            {
                var a = go.AddComponent<EquipmentAnimator>();
                a.Speed = 1f;
                float seen = -1f;
                a.AddCycle(go.transform, "notching", Vector3.down, 1f, 1f, "notch", 0, (ph, idx) => seen = ph);
                a.Advance(1.55f);
                Assert.AreEqual(0.55f, seen, 1e-4);
                Assert.AreEqual(-MachineCycle.Tool01("notching", 0.55f), go.transform.localPosition.y, 1e-4);
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ── IT-70 라인 노칭기: 금형이 바닥일 때 낱장이 분리돼 있고 자투리가 생겼다 사라짐 ──
        [Test]
        public void IT70_LineNotcherCutsWhenPunchDown()
        {
            var go = new GameObject("line");
            try
            {
                var line = go.AddComponent<FactoryLine>();
                line.Build("lami_stack");
                var nd = line.Find("nd");
                var a = nd.GetComponent<EquipmentAnimator>();
                a.Speed = 1f;
                a.ActiveStage = null;
                var pool = nd.GetComponentInChildren<ScrapPool>();
                Assert.IsNotNull(pool);
                // 0.59 사이클: 금형 바닥 · 낱장 잘림
                a.Advance(FactoryLine.NotchPeriod * 0.59f);
                Assert.Greater(pool.Active, 0, "잘리는 순간 자투리가 생김");
                pool.Advance(ScrapPool.Life + 0.01f);
                Assert.AreEqual(0, pool.Active, "자투리는 떨어져 사라짐");
                // 여러 사이클 돌아도 화면 조각 수는 제한 (R-76)
                for (int i = 0; i < 40; i++) a.Advance(FactoryLine.NotchPeriod * 0.25f);
                Assert.LessOrEqual(pool.Active, ScrapPool.MaxPieces);
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ── IT-71 상세 보기 단계 진행률 → 사이클 위상 ──
        [Test]
        public void IT71_StagePhaseMapsIntoCycle()
        {
            // 트리밍: "자르기" 단계 안에서 칼이 닿고, "접기" 단계는 날개 접기 구간
            var trim = MachineCycle.Of("trimming").Tools[0];
            float t = trim.Touch / 0.7f;
            Assert.AreEqual(trim.Touch, MachineCycle.StagePhase("trimming", "trim", t), 1e-5);
            Assert.GreaterOrEqual(MachineCycle.StagePhase("trimming", "edge", 0f), 0.7f - 1e-5);
            // 노칭: 한 단계에 4장 → 4사이클
            Assert.AreEqual(0.5f, MachineCycle.StagePhase("notching", "notch", 0.375f, 4), 1e-4);
            // 단계 끝은 사이클 끝 (변형이 끝난 모습)
            Assert.AreEqual(1f, MachineCycle.Deform01("forming", MachineCycle.StagePhase("forming", "form", 1f)), 1e-5);
        }
    }
}
