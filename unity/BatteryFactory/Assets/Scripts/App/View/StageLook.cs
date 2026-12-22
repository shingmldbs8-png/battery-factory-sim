// 확대 무대 전용 빛 (docs/design/13_visual_pilot.md 13.3). 반사 환경·보조 조명·틈새 그림자를 이 무대에만 준다.
// 켜고 끄는 단위가 장면 묶음이라 다른 공정 장면과 공장 화면은 그대로다.
// 휴대 기기 품질(URP_Mobile)에서는 카메라 쪽 효과(후처리·틈새 그림자)를 켜지 않는다.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BatteryFactory.App
{
    public static class StageLook
    {
        /// <summary>URP_PC의 두 번째 렌더러 (틈새 그림자 있음, StageSetup이 만든다).</summary>
        public const int StageRenderer = 1;
        /// <summary>그림자 해상도를 무대에 몰아주려고 카메라가 보는 거리를 줄인다.</summary>
        const float StageFar = 18f, PlainFar = 60f;

        /// <summary>장면 묶음 아래에 조명을 둔다. 묶음이 꺼지면 함께 꺼진다.</summary>
        public static void BuildLights(Transform group)
        {
            Spot(group, new Vector3(3.2f, 4.6f, 3.4f), new Vector3(0.6f, 1f, 0f), new Color(0.90f, 0.95f, 1f), 20f);   // 뒤쪽 윤곽
            Spot(group, new Vector3(-3.4f, 3.4f, -4.6f), new Vector3(0.4f, 1f, 0f), new Color(1f, 0.98f, 0.95f), 14f); // 앞쪽 보조

            var profile = Resources.Load<VolumeProfile>("Stage/StageVolume");
            if (profile != null)
            {
                var go = new GameObject("무대 화면 효과");
                go.transform.SetParent(group, false);
                var box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(60f, 60f, 60f);
                var vol = go.AddComponent<Volume>();
                vol.isGlobal = false;
                vol.priority = 1;
                vol.sharedProfile = profile;
            }
        }

        /// <summary>
        /// 이 묶음의 부품만 무대용 반사 이미지를 비추게 한다. 반사 이미지는 무대 아래 멀리 두고 부품이 그 자리를 가리키게 해서
        /// 다른 장면에 번지지 않고, 장면이 바뀐 바로 그 순간에도 (전 → 후 그림) 이미 준비돼 있다.
        /// </summary>
        public static void BindReflection(Transform root, Transform group)
        {
            var env = Resources.Load<Cubemap>("Stage/studio_env");
            if (env == null) return;
            var probe = new GameObject("반사 환경").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(root, false);
            probe.transform.localPosition = new Vector3(0f, -60f, 0f);
            probe.mode = ReflectionProbeMode.Custom;
            probe.customBakedTexture = env;
            probe.size = Vector3.one * 4f;
            foreach (var r in group.GetComponentsInChildren<Renderer>(true)) r.probeAnchor = probe.transform;
        }

        static void Spot(Transform group, Vector3 at, Vector3 look, Color c, float power)
        {
            var l = new GameObject("보조 조명").AddComponent<Light>();
            l.transform.SetParent(group, false);
            l.transform.localPosition = at;
            l.transform.localRotation = Quaternion.LookRotation(look - at);
            l.type = LightType.Spot;
            l.spotAngle = 90f;
            l.innerSpotAngle = 50f;
            l.range = 14f;
            l.color = c;
            l.intensity = power;
            l.shadows = LightShadows.None;
        }

        /// <summary>확대 카메라를 무대용(반사·후처리·틈새 그림자) 또는 원래 설정으로 바꾼다.</summary>
        public static void Apply(Camera cam, bool stage)
        {
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data == null) return;
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            bool full = stage && QualitySettings.GetQualityLevel() == 0 && asset != null && asset.rendererDataList.Length > StageRenderer;
            data.renderPostProcessing = full;
            data.SetRenderer(full ? StageRenderer : 0);
            cam.farClipPlane = stage ? StageFar : PlainFar;
        }
    }
}
