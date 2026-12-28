// ISimBackend 계약 (= docs/api.md)과 구현 2개.
// LocalSimBackend: 기본. 서버 없이 C# 공정 모델 + 계산표 보간으로 오프라인 계산.
// HttpSimBackend: 에디터 전용. Python 개발 서버(http://localhost:8000) 결과와 대조할 때만 쓴다.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
#if UNITY_EDITOR
using System.Text;
using UnityEngine.Networking;
#endif

namespace BatteryFactory.Sim
{
    public interface ISimBackend
    {
        Task<HealthResponse> Initialize();
        Task<StepsResponse> GetSteps(string level, string cellType, string cathodeMaterial = Consts.DefaultCathode);
        Task<PresetsResponse> GetPresets(string cellType);
        Task<SimulateResponse> Simulate(SimulateRequest req);
        Task<DesignResponse> Design(CellSpec spec);
        Task<PreviewResponse> Preview(PreviewRequest req);
        Task<CompareResponse> Compare(SimulateRequest a, SimulateRequest b, List<string> labels = null);
        Task<ContentResponse> GetContent(string process, string level);
    }

    public sealed class LocalSimBackend : ISimBackend
    {
        public const string ResourceRoot = "SimData";
        SimEngine engine;

        public SimEngine Engine => engine;

        /// <summary>테스트·도구용: 이미 읽은 데이터로 만든다.</summary>
        public LocalSimBackend(SimDataSet data = null)
        {
            if (data != null) engine = new SimEngine(data);
        }

        /// <summary>Resources/SimData에서 내장 데이터를 읽는다.</summary>
        public static SimDataSet LoadFromResources()
        {
            var steps = Resources.Load<TextAsset>($"{ResourceRoot}/steps");
            var presets = Resources.Load<TextAsset>($"{ResourceRoot}/presets");
            var meta = Resources.Load<TextAsset>($"{ResourceRoot}/perf_table_v1.meta");
            var table = Resources.Load<TextAsset>($"{ResourceRoot}/perf_table_v1");
            if (steps == null || meta == null || table == null)
                throw new SimError("data_load_failed", "내장 데이터(Resources/SimData)가 없습니다. sync_unity_data를 실행하세요");
            var data = SimDataSet.Load(steps.text, presets != null ? presets.text : null, meta.text, table.bytes);
            foreach (var kv in Consts.Cathodes)
            {
                if (data.Tables.ContainsKey(kv.Key)) continue;
                var m = Resources.Load<TextAsset>($"{ResourceRoot}/{kv.Value.Table}.meta");
                var t = Resources.Load<TextAsset>($"{ResourceRoot}/{kv.Value.Table}");
                if (m == null || t == null)
                    throw new SimError("data_load_failed", $"{kv.Value.Label} 계산표가 없습니다. sync_unity_data를 실행하세요");
                data.AddTable(kv.Key, m.text, t.bytes);
            }
            return data;
        }

        SimEngine E => engine ?? (engine = new SimEngine(LoadFromResources()));

        public Task<HealthResponse> Initialize()
        {
            var e = E;
            return Task.FromResult(new HealthResponse
            {
                Status = "ok", ApiVersion = SimEngine.ApiVersion, Engine = "csharp",
                TableVersion = e.Data.Table.Version, TableValidated = e.Data.Table.Validated,
            });
        }

        public Task<StepsResponse> GetSteps(string level, string cellType, string cathodeMaterial = Consts.DefaultCathode) =>
            Task.FromResult(E.Steps(level, cellType, cathodeMaterial));

        public Task<PresetsResponse> GetPresets(string cellType)
        {
            var resp = new PresetsResponse();
            foreach (var p in E.Data.Presets)
                if (p.Request == null || p.Request.CellType == (cellType ?? "pouch"))
                    resp.Presets.Add(p);
            return Task.FromResult(resp);
        }

        public Task<SimulateResponse> Simulate(SimulateRequest req) => Task.FromResult(E.Simulate(req));

        public Task<DesignResponse> Design(CellSpec spec) => Task.FromResult(E.Design(spec));

        public Task<PreviewResponse> Preview(PreviewRequest req) => Task.FromResult(E.Preview(req));

        public Task<CompareResponse> Compare(SimulateRequest a, SimulateRequest b, List<string> labels = null) =>
            Task.FromResult(E.Compare(a, b, labels));

        /// <summary>학습 콘텐츠. 03_content 단계 전에는 content_not_ready.</summary>
        public Task<ContentResponse> GetContent(string process, string level)
        {
            var asset = Resources.Load<TextAsset>($"{ResourceRoot}/content/{process}");
            if (asset == null)
                throw new SimError("content_not_ready", $"'{process}' 학습 콘텐츠는 아직 준비 중입니다", "process");
            var root = JObject.Parse(asset.text);
            var node = root["levels"]?[level] ?? root;
            var resp = node.ToObject<ContentResponse>();
            resp.Process = process;
            resp.Level = level;
            return Task.FromResult(resp);
        }
    }

#if UNITY_EDITOR
    /// <summary>에디터 전용: Python 개발 서버와 같은 계약으로 통신 (결과 대조용).</summary>
    public sealed class HttpSimBackend : ISimBackend
    {
        public readonly string BaseUrl;

        public HttpSimBackend(string baseUrl = "http://localhost:8000") => BaseUrl = baseUrl.TrimEnd('/');

        async Task<T> Send<T>(string method, string path, object body, int timeoutSec)
        {
            using (var req = new UnityWebRequest(BaseUrl + path, method))
            {
                if (body != null)
                {
                    req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(body)));
                    req.SetRequestHeader("Content-Type", "application/json");
                }
                req.downloadHandler = new DownloadHandlerBuffer();
                req.timeout = timeoutSec;
                var op = req.SendWebRequest();
                while (!op.isDone) await Task.Yield();
                var text = req.downloadHandler.text;
                if (req.result != UnityWebRequest.Result.Success)
                {
                    var err = string.IsNullOrEmpty(text) ? null : JObject.Parse(text)["error"] ?? JObject.Parse(text)["detail"]?["error"];
                    throw new SimError((string)err?["code"] ?? "simulation_failed", (string)err?["message"] ?? req.error,
                        (string)err?["field"]);
                }
                return JsonConvert.DeserializeObject<T>(text);
            }
        }

        public Task<HealthResponse> Initialize() => Send<HealthResponse>("GET", "/health", null, 3);

        public Task<StepsResponse> GetSteps(string level, string cellType, string cathodeMaterial = Consts.DefaultCathode) =>
            Send<StepsResponse>("GET", $"/steps?level={level}&cell_type={cellType}&cathode_material={cathodeMaterial}", null, 3);

        public Task<PresetsResponse> GetPresets(string cellType) =>
            Send<PresetsResponse>("GET", $"/presets?cell_type={cellType}", null, 3);

        public Task<SimulateResponse> Simulate(SimulateRequest req) =>
            Send<SimulateResponse>("POST", "/simulate", req, 10);

        public Task<DesignResponse> Design(CellSpec spec) => Send<DesignResponse>("POST", "/design", spec, 3);

        public Task<PreviewResponse> Preview(PreviewRequest req) => Send<PreviewResponse>("POST", "/preview", req, 3);

        public Task<CompareResponse> Compare(SimulateRequest a, SimulateRequest b, List<string> labels = null) =>
            Send<CompareResponse>("POST", "/compare", new { a, b, labels = labels ?? new List<string> { "A", "B" } }, 10);

        public Task<ContentResponse> GetContent(string process, string level) =>
            Send<ContentResponse>("GET", $"/content/{process}?level={level}", null, 3);
    }
#endif
}
