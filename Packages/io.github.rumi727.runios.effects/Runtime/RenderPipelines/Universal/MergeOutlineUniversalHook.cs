#nullable enable
using Unity.Scripting.LifecycleManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Scripting;

namespace RuniOS.Effects
{
    /// <summary>
    /// 카메라마다 <see cref="MergeOutlineEffect"/>가 있으면 URP 렌더러에 <see cref="MergeOutlinePass"/>를 넣음.
    /// 렌더러 에셋에 Feature를 추가하지 않아도 되도록 beginCameraRendering에서 직접 넣음
    /// </summary>
    static partial class MergeOutlineUniversalHook
    {
        static readonly MergeOutlinePass pass = new();

        [Preserve]
        [OnAssemblyLoaded]
        static void OnAssemblyLoaded() => RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;

        [Preserve]
        [OnAssemblyUnloading]
        static void OnAssemblyUnloading() => RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;

        static void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            // ReSharper disable once Unity.NoNullPatternMatching
            if (RenderPipelineManager.currentPipeline is not UniversalRenderPipeline || GetEffect(camera) == null)
                return;

            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
        }

        /// <summary>카메라에 적용할 효과. 씬 뷰는 메인 카메라의 효과를 따름</summary>
        public static MergeOutlineEffect? GetEffect(Camera camera)
        {
            if (camera.cameraType == CameraType.Preview || camera.cameraType == CameraType.Reflection)
                return null;

            if (camera.cameraType == CameraType.SceneView)
            {
                camera = Camera.main!;
                if (camera == null)
                    return null;
            }

            if (!camera.TryGetComponent(out MergeOutlineEffect effect) || !effect.isActiveAndEnabled || effect.profiles.Count == 0)
                return null;

            return effect;
        }
    }
}
