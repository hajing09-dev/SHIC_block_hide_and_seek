using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using SHIC.UI;

namespace SHIC.Core
{
    /// <summary>Per-session mobile city quality. Shared URP assets and scene geometry are never edited.</summary>
    public class MobileCityQuality : MonoBehaviour
    {
        [SerializeField] private bool forceOnDesktop;
        [SerializeField, Range(.4f, 1)] private float renderScale = .7f;
        [SerializeField] private float maxRenderHeight = 900;
        [SerializeField] private float viewDistance = 55;
        [SerializeField] private float backgroundMargin = 10;
        private Bounds playArea;
        private RenderPipelineAsset previousQuality;
        private UniversalRenderPipelineAsset runtimePipeline;
        private readonly List<CameraState> cameras = new List<CameraState>();
        private readonly List<Renderer> hidden = new List<Renderer>();
        private int oldTargetRate;
        private bool applied;
        private bool optimizedMobile;
        private float originalRenderScale;
        private int lastQuality = -1, lastHeight;
        public void Configure(Bounds area) { playArea = area; }

        private sealed class CameraState
        {
            public Camera Camera;
            public float Far;
            public bool Hdr, Msaa, Post, Shadows;
            public UniversalAdditionalCameraData Data;
        }
        private void Start()
        {
            var source = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (source == null) return;
            optimizedMobile = SeekPreferences.Mobile || forceOnDesktop;
            originalRenderScale = source.renderScale;
            previousQuality = QualitySettings.renderPipeline;
            runtimePipeline = Instantiate(source);
            runtimePipeline.name = "SEEK City Quality (Runtime)";
            UpdateRenderScale();
            if (!optimizedMobile)
            {
                QualitySettings.renderPipeline = runtimePipeline;
                return;
            }
            runtimePipeline.msaaSampleCount = 1;
            runtimePipeline.shadowDistance = 0;
            runtimePipeline.maxAdditionalLightsCount = 2;
            runtimePipeline.supportsCameraDepthTexture = false;
            runtimePipeline.supportsCameraOpaqueTexture = false;
            runtimePipeline.useSRPBatcher = true;
            QualitySettings.renderPipeline = runtimePipeline;
            oldTargetRate = Application.targetFrameRate; Application.targetFrameRate = 60;
            applied = true;
            foreach (var camera in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var data = camera.GetComponent<UniversalAdditionalCameraData>();
                cameras.Add(new CameraState { Camera = camera, Far = camera.farClipPlane,
                    Hdr = camera.allowHDR, Msaa = camera.allowMSAA, Data = data,
                    Post = data != null && data.renderPostProcessing, Shadows = data == null || data.renderShadows });
                camera.farClipPlane = Mathf.Min(camera.farClipPlane, viewDistance);
                camera.allowHDR = false; camera.allowMSAA = false;
                if (data != null) { data.renderPostProcessing = false; data.renderShadows = false; }
            }
            // Only omit distant background renderers. Keep all physics and morph candidates intact.
            foreach (var renderer in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (renderer.gameObject.scene != gameObject.scene || renderer.forceRenderingOff) continue;
                if (playArea.SqrDistance(renderer.bounds.ClosestPoint(playArea.center)) <= backgroundMargin * backgroundMargin) continue;
                renderer.forceRenderingOff = true; hidden.Add(renderer);
            }
            Debug.Log($"[SEEK Mobile] Scale {runtimePipeline.renderScale:F2}, shadows/post FX off, far {viewDistance}m, distant renderers hidden {hidden.Count}.");
        }

        private void Update()
        {
            if (runtimePipeline != null && (lastQuality != SeekPreferences.Quality || lastHeight != Screen.height))
                UpdateRenderScale();
        }

        private void UpdateRenderScale()
        {
            lastQuality = SeekPreferences.Quality;
            lastHeight = Screen.height;
            float multiplier = lastQuality == 0 ? .76f : lastQuality == 2 ? 1.20f : 1;
            runtimePipeline.renderScale = optimizedMobile
                ? Mathf.Clamp(Mathf.Min(renderScale, maxRenderHeight / Mathf.Max(1, lastHeight)) * multiplier, .4f, 1)
                : Mathf.Clamp(originalRenderScale * multiplier, .4f, 1.2f);
        }

        private void OnDestroy()
        {
            if (runtimePipeline == null) return;
            foreach (var state in cameras)
            {
                if (state.Camera == null) continue;
                state.Camera.farClipPlane = state.Far; state.Camera.allowHDR = state.Hdr; state.Camera.allowMSAA = state.Msaa;
                if (state.Data != null) { state.Data.renderPostProcessing = state.Post; state.Data.renderShadows = state.Shadows; }
            }
            foreach (var renderer in hidden) if (renderer != null) renderer.forceRenderingOff = false;
            if (QualitySettings.renderPipeline == runtimePipeline) QualitySettings.renderPipeline = previousQuality;
            if (applied) Application.targetFrameRate = oldTargetRate;
            Destroy(runtimePipeline);
        }
    }
}
