// 블렌더로 만든 설비 모델 불러오기 (docs/design/13_visual_pilot.md 13.3).
// 모델은 tools/blender의 스크립트가 만든다 (Models 폴더의 모든 파일을 읽는다. 이름이 겹치면 안 된다). 파일이 없거나 이름이 없으면 null → 부르는 쪽이 기본 도형을 쓴다.
using System.Collections.Generic;
using UnityEngine;

namespace BatteryFactory.App
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class WorkModels
    {
        static Dictionary<string, Mesh> meshes;

        /// <summary>모델이 없을 때를 확인하는 용도 (테스트·단계별 비교 촬영).</summary>
        public static bool ForcePrimitives;

        public static Mesh Find(string name)
        {
            if (ForcePrimitives) return null;
            if (meshes == null)
            {
                meshes = new Dictionary<string, Mesh>();
                foreach (var m in Resources.LoadAll<Mesh>("Models")) meshes[m.name] = m;
            }
            return meshes.TryGetValue(name, out var mesh) && mesh != null ? mesh : null;
        }
    }
}
