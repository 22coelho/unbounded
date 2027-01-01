using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Unbounded.App
{
    /// <summary>
    /// The blur Nitro puts at the picture's edges: the Road and the scenery smear
    /// outward from where the car is heading, and the middle stays sharp. It runs
    /// before the other picture effects and under the HUD, and adds no pass at all
    /// while there is nothing to blur.
    /// </summary>
    public sealed class EdgeBlurFeature : ScriptableRendererFeature
    {
        private const float InvisibleIntensity = 0.01f;

        private static readonly int StrengthId = Shader.PropertyToID("_EdgeBlurStrength");

        [SerializeField] private Shader _shader;

        private Material _material;
        private EdgeBlurPass _pass;

        /// <summary>How strong the blur is, from zero to one. The chase camera sets it.</summary>
        public static float Intensity { get; set; }

        public override void Create()
        {
            CoreUtils.Destroy(_material);
            _material = _shader != null ? CoreUtils.CreateEngineMaterial(_shader) : null;
            _pass = new EdgeBlurPass(_material)
            {
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (_material == null ||
                Intensity <= InvisibleIntensity ||
                renderingData.cameraData.cameraType != CameraType.Game)
            {
                return;
            }

            _material.SetFloat(StrengthId, Mathf.Clamp01(Intensity));
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(_material);
            _material = null;
        }

        private sealed class EdgeBlurPass : ScriptableRenderPass
        {
            private readonly Material _material;

            public EdgeBlurPass(Material material)
            {
                _material = material;
                requiresIntermediateTexture = true;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer)
                {
                    return;
                }

                TextureDesc description = renderGraph.GetTextureDesc(resources.activeColorTexture);
                description.name = "Edge Blur";
                description.clearBuffer = false;
                description.msaaSamples = MSAASamples.None;
                TextureHandle blurred = renderGraph.CreateTexture(description);

                renderGraph.AddBlitPass(
                    new RenderGraphUtils.BlitMaterialParameters(resources.activeColorTexture, blurred, _material, 0),
                    "Edge Blur");
                resources.cameraColor = blurred;
            }
        }
    }
}
