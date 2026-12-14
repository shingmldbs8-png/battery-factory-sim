// 정사영 아이소메트릭 카메라. InputRouter의 Drag·Zoom·ResetView만 받는다.
// 줌 범위와 이동 범위(라인 경계)를 넘지 않게 클램프한다 (UT-15).
using UnityEngine;

namespace BatteryFactory.App
{
    [RequireComponent(typeof(Camera))]
    public sealed class CameraController : MonoBehaviour
    {
        public const float Pitch = 30f;
        public const float Yaw = 45f;
        public const float Distance = 60f;

        public float MinSize = 3f;
        public float MaxSize = 16f;
        public float DefaultSize = 10f;

        /// <summary>초점이 움직일 수 있는 바닥 영역 (x, z). 라인 배치 뒤 FactoryLine이 넣는다.</summary>
        public Rect Bounds = new Rect(-15, -8, 30, 16);
        public Vector3 DefaultFocus = Vector3.zero;

        /// <summary>화면에서 오른쪽 사이드 패널이 차지하는 비율. 라인을 남은 영역 가운데에 둔다.</summary>
        public float RightInsetFraction;

        Camera camField;
        Camera cam => camField != null ? camField : (camField = GetComponent<Camera>());
        Vector3 focus;
        float appliedInset = -1f, appliedAspect;

        public Vector3 Focus => focus;
        public float Size => cam != null ? cam.orthographicSize : DefaultSize;

        void Awake()
        {
            cam.orthographic = true;
            transform.rotation = Quaternion.Euler(Pitch, Yaw, 0f);
            ResetView();
        }

        public void Bind(InputRouter router)
        {
            router.OnDrag += Pan;
            router.OnZoom += Zoom;
            router.OnResetView += ResetView;
        }

        /// <summary>처음 시점에서 화면(패널 뺀 영역)에 다 들어와야 하는 라인 폭 (월드 단위). 0이면 DefaultSize 그대로.</summary>
        public float FitWidth;
        /// <summary>처음 시점에서 세로로 다 들어와야 하는 화면 높이 (월드 단위, 정사영 기준).</summary>
        public float FitHeight;

        /// <summary>라인 폭이 보이는 가로 영역에 꼭 맞는 정사영 크기.</summary>
        public static float FitSize(float worldWidth, float aspect, float rightInset) =>
            worldWidth / (2f * Mathf.Max(0.1f, aspect) * Mathf.Max(0.2f, 1f - rightInset));

        public void ResetView()
        {
            if (FitWidth > 0f)
            {
                DefaultSize = Mathf.Max(FitSize(FitWidth, cam.aspect, RightInsetFraction), FitHeight * 0.5f);
                MaxSize = Mathf.Max(MaxSize, DefaultSize * 1.25f);
            }
            cam.orthographicSize = ClampSize(DefaultSize, MinSize, MaxSize);
            SetFocus(DefaultFocus);
        }

        public static float ClampSize(float size, float min, float max) => Mathf.Clamp(size, min, max);

        public static Vector3 ClampFocus(Vector3 f, Rect bounds) =>
            new Vector3(Mathf.Clamp(f.x, bounds.xMin, bounds.xMax), 0f, Mathf.Clamp(f.z, bounds.yMin, bounds.yMax));

        /// <summary>화면 픽셀 이동량을 바닥 평면 이동량으로 (손으로 끄는 방향을 따라감).</summary>
        public static Vector3 ScreenDeltaToGround(Vector2 deltaPx, float orthoSize, float screenHeight, Quaternion rot)
        {
            float wpp = 2f * orthoSize / Mathf.Max(1f, screenHeight);
            var right = rot * Vector3.right;
            var fwd = rot * Vector3.forward;
            right.y = 0; fwd.y = 0;
            right.Normalize(); fwd.Normalize();
            float sinPitch = Mathf.Sin(Pitch * Mathf.Deg2Rad);
            return -(right * deltaPx.x * wpp + fwd * deltaPx.y * wpp / sinPitch);
        }

        public void Pan(Vector2 deltaPx)
        {
            SetFocus(focus + ScreenDeltaToGround(deltaPx, cam.orthographicSize, Screen.height, transform.rotation));
        }

        /// <summary>factor > 1이면 확대. pivot(화면 좌표) 아래 지점이 제자리에 남도록 초점도 옮긴다.</summary>
        public void Zoom(float factor, Vector2 pivot)
        {
            if (factor <= 0f) return;
            float before = cam.orthographicSize;
            float after = ClampSize(before / factor, MinSize, MaxSize);
            if (Mathf.Approximately(before, after)) return;
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            var offset = pivot - center;
            var worldBefore = ScreenDeltaToGround(-offset, before, Screen.height, transform.rotation);
            var worldAfter = ScreenDeltaToGround(-offset, after, Screen.height, transform.rotation);
            cam.orthographicSize = after;
            SetFocus(focus + worldBefore - worldAfter);
        }

        public void SetFocus(Vector3 f)
        {
            focus = ClampFocus(f, Bounds);
            ApplyTransform();
        }

        void ApplyTransform()
        {
            if (cam == null) return;
            // 오른쪽 패널을 뺀 영역 가운데에 초점이 오도록 카메라를 오른쪽으로 민다
            float shift = RightInsetFraction * cam.orthographicSize * cam.aspect;
            transform.position = focus - transform.rotation * Vector3.forward * Distance + transform.right * shift;
            appliedInset = RightInsetFraction;
            appliedAspect = cam.aspect;
        }

        void LateUpdate()
        {
            // 패널 폭이 바뀌면 라인 중심을 다시 맞춘다
            if (cam != null && (!Mathf.Approximately(appliedInset, RightInsetFraction) || !Mathf.Approximately(appliedAspect, cam.aspect)))
                ApplyTransform();
        }
    }
}
