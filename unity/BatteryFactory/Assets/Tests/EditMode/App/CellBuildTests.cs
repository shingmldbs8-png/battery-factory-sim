// 셀이 만들어지는 과정 보기 EditMode 테스트 (docs/design/08_cell_build_view.md 8.5).
// UT-23 이어짐 · UT-24 변화량 · UT-25 시간표 · UT-26 분해 보기 · IT-20 조건 → 작업물 · IT-21 완성품 값 · IT-22 결과 숨김(플레이에서도 확인)
using System.Collections.Generic;
using System.Linq;
using BatteryFactory.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace BatteryFactory.App.Tests
{
    public class CellBuildTests
    {
        static string[] Methods => ProcessCatalog.Methods;

        static List<string> Chain(string method)
        {
            GameSession.Request = new SimulateRequest { StackingMethod = method };
            return ProcessCatalog.Keys();
        }

        [TearDown]
        public void Reset() => GameSession.Request = new SimulateRequest();

        // ── UT-23 이어짐: 앞 장면의 끝 = 뒤 장면의 시작 ──
        [Test]
        public void UT23_WorkpieceIsContinuousAcrossAllStages()
        {
            foreach (var method in Methods)
            {
                var chain = Chain(method);
                float[] last = null;
                string lastName = null;
                for (int i = 0; i < chain.Count; i++)
                {
                    var stages = DetailCatalog.For(chain[i]);
                    for (int k = 0; k < stages.Length; k++)
                    {
                        var start = WorkpieceTimeline.At(chain, i, k, 0f).All().ToArray();
                        if (last != null)
                            for (int j = 0; j < start.Length; j++)
                                Assert.AreEqual(last[j], start[j], 1e-4f, $"{method}: {lastName} → {chain[i]}/{stages[k].Tag} 값 {j}");
                        last = WorkpieceTimeline.At(chain, i, k, 1f).All().ToArray();
                        lastName = chain[i] + "/" + stages[k].Tag;
                    }
                }
            }
        }

        // ── UT-24 변화량: 모든 단계에서 작업물이 눈에 띄게 변함 ──
        [Test]
        public void UT24_EveryStageChangesTheWorkpiece()
        {
            foreach (var method in Methods)
            {
                var chain = Chain(method);
                for (int i = 0; i < chain.Count; i++)
                {
                    var stages = DetailCatalog.For(chain[i]);
                    for (int k = 0; k < stages.Length; k++)
                    {
                        var a = WorkpieceTimeline.At(chain, i, k, 0f).All().ToArray();
                        var b = WorkpieceTimeline.At(chain, i, k, 1f).All().ToArray();
                        float max = a.Select((x, j) => Mathf.Abs(x - b[j])).Max();
                        Assert.GreaterOrEqual(max, 0.2f, $"{chain[i]}/{stages[k].Tag} 에서 변화가 없음");
                        Assert.AreNotEqual("작업물", WorkpieceTimeline.NameOf(chain[i], stages[k].Tag), chain[i] + "/" + stages[k].Tag + " 이름 없음");
                    }
                }
            }
            // 압축 재생: 공정 진행률이 단계들을 빠짐없이 지난다
            Assert.AreEqual((0, 0f), WorkpieceTimeline.Locate("cathode.coating", -1, 0f));
            Assert.AreEqual(4, WorkpieceTimeline.Locate("cathode.coating", -1, 1f).stage);
            Assert.AreEqual((2, 0.3f), WorkpieceTimeline.Locate("cathode.coating", 2, 0.3f));
        }

        // ── UT-25 시간표: 공정 상세 기본 = 모든 공정 ──
        [Test]
        public void UT25_DetailCoversAllStepsByDefault()
        {
            foreach (var (method, seconds) in new[] { ("lami_stack", 158f), ("stack_fold", 160.5f), ("azs", 160.5f) })
            {
                var chain = Chain(method);
                var segs = ProductionTimeline.Build(chain, ViewMode.Detail);
                Assert.IsTrue(segs.All(s => s.Stage != null), "모든 장면이 세부 단계");
                CollectionAssert.AreEqual(chain, segs.Select(s => s.StepId).Distinct().ToList(), "공정 순서대로");
                Assert.AreEqual(seconds, ProductionTimeline.TotalSeconds(segs), 1e-3f, method);
                var d = new ProductionDirector(segs);
                d.Start();
                d.SetSpeed(4f);
                Assert.AreEqual(seconds / 4f, d.Remaining, 1e-3f, "4배속 길이");
            }
            Assert.AreEqual(DetailCatalog.KeyStageSeconds, DetailCatalog.SecondsOf("anode.coating", "dry"));
            Assert.AreEqual(DetailCatalog.StageSeconds, DetailCatalog.SecondsOf("anode.coating", "die"));
        }

        // ── UT-26 분해 보기: 층 순서와 간격 ──
        [Test]
        public void UT26_ExplodedLayersOrderAndNoOverlap()
        {
            foreach (int n in new[] { 1, 3, 9 })
            {
                var order = CellLayers.Order(n);
                Assert.AreEqual(4 * n + 1, order.Count);
                Assert.AreEqual(CellLayers.Kind.Anode, order.First(), "바깥층은 음극");
                Assert.AreEqual(CellLayers.Kind.Anode, order.Last(), "바깥층은 음극");
                Assert.AreEqual(n, order.Count(k => k == CellLayers.Kind.Cathode));
                for (int i = 1; i < order.Count; i++)
                    Assert.AreEqual(1, new[] { order[i - 1], order[i] }.Count(k => k == CellLayers.Kind.Separator), "전극 사이마다 분리막");
                foreach (float e in new[] { 0f, 0.5f, 1f })
                {
                    var h = CellLayers.Heights(order.Count, 0.02f, 0.17f, e);
                    for (int i = 1; i < h.Length; i++) Assert.GreaterOrEqual(h[i] - h[i - 1], 0.02f - 1e-5f, "겹침");
                    Assert.AreEqual(0f, h.First() + h.Last(), 1e-4f, "가운데 대칭");
                }
            }
        }

        // ── IT-20 조건 → 작업물 ──
        static WorkpieceSpec SpecWith(string step, string input, object v)
        {
            var req = new SimulateRequest();
            if (step != null) req = req.With(step, input, v);
            return WorkpieceSpec.From(GameSession.Backend.Simulate(req).Result, req);
        }

        [Test]
        public void IT20_ConditionsDriveWorkpiece()
        {
            var thin = SpecWith("cathode.coating", "target_loading_mg_cm2", 12.0);
            var thick = SpecWith("cathode.coating", "target_loading_mg_cm2", 28.0);
            Assert.Greater(thick.WetC, thin.WetC);
            Assert.Greater(thick.DryC, thin.DryC);
            Assert.Greater(thick.PressC, thin.PressC);
            Assert.Greater(thick.WetC, thick.DryC, "마르면 얇아짐");
            Assert.Greater(thick.DryC, thick.PressC, "누르면 얇아짐");

            var few = SpecWith("lami_stack", "n_layers", 5);
            var many = SpecWith("lami_stack", "n_layers", 50);
            Assert.Greater(many.Layers, few.Layers);
            Assert.Greater(many.ShownCathodes, few.ShownCathodes);
            Assert.Greater(many.CellT, few.CellT);

            var small = SpecWith("nd", "sheet_size", "S");
            var large = SpecWith("nd", "sheet_size", "L");
            Assert.Greater(large.SheetH, small.SheetH);
            Assert.Greater(large.CellL, small.CellL);

            var tight = SpecWith("lami_stack", "align_tol_mm", 0.2);
            var loose = SpecWith("lami_stack", "align_tol_mm", 0.9);
            Assert.Greater(loose.TolMm, tight.TolMm);
            Assert.AreEqual(0.9f, loose.TolMm, 0.01f);
            Assert.AreEqual("misalignment", loose.Defect("lami_stack"), "리스크 보통 이상이면 결함 표시");
        }

        // ── IT-21 완성품 값 = 결과 값 ──
        [Test]
        public void IT21_FinishedCellMatchesResults()
        {
            var req = new SimulateRequest();
            var r = GameSession.Backend.Simulate(req).Result;
            var rows = FinishedCellPanel.SpecRows(r).Select(x => x.m).ToList();
            Assert.GreaterOrEqual(rows.Count, 8);
            CollectionAssert.Contains(rows, r.Performance.Get("capacity_ah"));
            CollectionAssert.Contains(rows, r.Performance.Get("wh_per_l"));
            CollectionAssert.Contains(rows, r.Design["cell_mass_g"]);
            var pkg = r.Steps.First(s => s.StepId == "pkg").Outputs;
            CollectionAssert.Contains(rows, pkg["cell_thickness_mm"]);
            var w = WorkpieceSpec.From(r, req);
            double ratio = pkg["cell_length_mm"].Value / pkg["cell_width_mm"].Value;
            Assert.AreEqual(ratio, w.CellL / w.CellW, ratio * 0.01, "가로세로 비율");
            // 양방향 셀: 탭 공간이 양쪽 끝에 하나씩
            float room = w.CellL - w.SheetH - 2f * (w.SealMm + w.OverhangMm);
            Assert.GreaterOrEqual(room, 2f * w.TabSpaceMm, "양쪽 끝에 탭 공간");
        }

        // ── 양방향 셀: 완성품의 알루미늄·구리 탭이 서로 반대쪽 끝 ──
        [Test]
        public void IT21_TabsComeOutOfOppositeEnds()
        {
            var go = new GameObject("workpiece");
            try
            {
                var view = go.AddComponent<WorkpieceView>();
                view.Visible = true;
                var req = new SimulateRequest();
                var spec = WorkpieceSpec.From(GameSession.Backend.Simulate(req).Result, req);
                view.ShowFinished(spec, 0f, 0f, 30f, 1f);
                var plus = view.Labels.First(l => l.text == "양극 탭").pos;
                var minus = view.Labels.First(l => l.text == "음극 탭").pos;
                float half = spec.CellL * WorkpieceView.CellScale * 0.5f;
                Assert.Less(plus.z, -half, "양극 탭은 한쪽 끝 바깥");
                Assert.Greater(minus.z, half, "음극 탭은 반대쪽 끝 바깥");
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ── 무대: 모든 단계와 완성품이 오류 없이 그려지고 모습이 실제로 달라짐 ──
        [Test]
        public void IT20_StageDrawsEveryStageWithoutError()
        {
            var go = new GameObject("workpiece");
            try
            {
                var view = go.AddComponent<WorkpieceView>();
                view.Visible = true;
                foreach (var method in Methods)
                {
                    var chain = Chain(method);
                    var req = GameSession.Request;
                    var spec = WorkpieceSpec.From(GameSession.Backend.Simulate(req).Result, req);
                    for (int i = 0; i < chain.Count; i++)
                    {
                        var stages = DetailCatalog.For(chain[i]);
                        for (int k = 0; k < stages.Length; k++)
                        {
                            string before = null;
                            foreach (float t in new[] { 0f, 0.5f, 1f })
                            {
                                view.Show(WorkpieceTimeline.At(chain, i, k, t), spec, chain[i], stages[k].Tag, t, VisualParams.Current(ProcessCatalog.Find(chain[i]).EngineId), 0f);
                                if (t == 0.5f) continue;
                                var snap = Snapshot(go) + string.Join("|", view.Labels.Select(l => l.text));   // 검사는 표시등 색과 이름표가 바뀐다
                                Assert.Greater(snap.Length, 50, "보이는 부품이 있어야 함");
                                if (before == null) before = snap;
                                else Assert.AreNotEqual(before, snap, chain[i] + "/" + stages[k].Tag + ": 시작과 끝 모습이 같음");
                            }
                        }
                    }
                    view.ShowFinished(spec, 0f, 0f, 30f, 1f);
                    var closed = Snapshot(go);
                    view.ShowFinished(spec, 1f, 0f, 30f, 1f);
                    Assert.AreNotEqual(closed, Snapshot(go), "분해하면 달라짐");
                    Assert.Greater(view.Labels.Count, 3, "층 이름표");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>충전·가열처럼 색으로 보이는 변화.</summary>
        static string Colors(GameObject go)
        {
            var b = new MaterialPropertyBlock();
            return string.Join(";", go.GetComponentsInChildren<Renderer>().Select(r => { r.GetPropertyBlock(b); return b.GetColor("_BaseColor").ToString(); }));
        }

        static string Snapshot(GameObject go) => string.Join(";", go.GetComponentsInChildren<Renderer>()
            .Select(r => $"{r.transform.position:F3}{r.transform.lossyScale:F3}{r.bounds.size:F3}"));

        // ── R-39 덮개 반투명 + 소재 통과 ──
        [Test]
        public void IT20_EquipmentOpensAndPassesMaterial()
        {
            Assert.IsNotNull(WorkpieceView.Glass, "Resources/Materials/WorkGlass 없음 (메뉴 BatteryFactory/작업물 재질 만들기)");
            var go = new GameObject("line");
            try
            {
                var line = go.AddComponent<FactoryLine>();
                foreach (var method in Methods)
                {
                    var chain = Chain(method);
                    line.Build(method);
                    foreach (var key in chain)
                    {
                        string id = ProcessCatalog.Find(key).NodeId;
                        var (from, to) = FactoryLine.PassRange(key);
                        Assert.Less(from, to, key);
                        var node = line.Find(id);
                        line.SetPassing(id, Mathf.Lerp(from, to, 0.15f));
                        Assert.IsTrue(node.Opened, id);
                        var a = Snapshot(node.gameObject) + Colors(node.gameObject);
                        line.SetPassing(id, Mathf.Lerp(from, to, 0.6f));
                        Assert.AreNotEqual(a, Snapshot(node.gameObject) + Colors(node.gameObject), key + ": 소재가 움직이지 않음");
                    }
                    foreach (var id in new[] { "cathode.mixing", "cathode.coating", "nd", "vacuum_seal", "formation", "aging_degassing" })
                        Assert.Greater(line.Find(id).CoverCount, 0, id + " 덮개 없음");
                    line.SetPassing(null, 0f);
                    Assert.IsTrue(line.Nodes.All(n => !n.Opened), "끝나면 모두 닫힘");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ── 실행 파일에서 설비가 분홍색이 되던 문제: 모든 부품이 프로젝트 재질을 쓴다 ──
        [Test]
        public void Line_UsesProjectMaterials()
        {
            Assert.IsNotNull(WorkpieceView.Solid, "Resources/Materials/WorkSolid 없음");
            var go = new GameObject("line");
            try
            {
                var line = go.AddComponent<FactoryLine>();
                foreach (var method in Methods)
                {
                    line.Build(method);
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                        Assert.IsTrue(r.sharedMaterial == WorkpieceView.Solid || r.sharedMaterial == WorkpieceView.Glass, r.name + " 재질이 프로젝트 재질이 아님");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ── 글꼴: 플레이를 껐다 켜서 글꼴이 파괴돼도 다시 만든다 (AZS·숫자가 사라지던 문제) ──
        [Test]
        public void Font_IsRecreatedAfterDestroyed()
        {
            var a = new VisualElement();
            UiKit.ApplyKoreanFont(a);
            var font = a.style.unityFontDefinition.value.fontAsset;
            if (font == null) Assert.Ignore("한글 시스템 글꼴이 없는 환경");
            Object.DestroyImmediate(font);
            var b = new VisualElement();
            UiKit.ApplyKoreanFont(b);
            var again = b.style.unityFontDefinition.value.fontAsset;
            Assert.IsTrue(again != null, "글꼴을 다시 만들어야 함");
            Assert.IsTrue(again.HasCharacters("AZS 0123456789 ·()%", out uint[] missing, false, true), "영문·숫자·기호가 있어야 함");
        }

        // ── IT-22 결과 숨김 ──
        [Test]
        public void IT22_ResultPanelPointsToFinishedCell()
        {
            var keep = GameSession.LastResult;
            try
            {
                GameSession.LastResult = GameSession.Backend.Simulate(new SimulateRequest()).Result;
                var panel = new ResultDashboard();
                GameSession.RevealPending = true;
                panel.Refresh();
                Assert.IsFalse(panel.Root.Query<Button>().ToList().Any(b => b.text.Contains("완성품 보기")), "공개 전엔 버튼도 없음");
                GameSession.RevealPending = false;
                panel.Refresh();
                Assert.IsTrue(panel.Root.Query<Button>().ToList().Any(b => b.text.Contains("완성품 보기")));
            }
            finally
            {
                GameSession.RevealPending = false;
                GameSession.LastResult = keep;
            }
        }
    }
}
