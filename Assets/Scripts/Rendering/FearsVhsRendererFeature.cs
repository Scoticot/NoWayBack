using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace NoWayBack.Rendering
{
    public class FearsVhsRendererFeature : ScriptableRendererFeature
    {
        [SerializeField] private Material vhsMaterial;
        [SerializeField] private RenderPassEvent passEvent = RenderPassEvent.AfterRenderingPostProcessing;

        private FearsVhsPass _pass;

        public Material VhsMaterial
        {
            get => vhsMaterial;
            set => vhsMaterial = value;
        }

        public override void Create()
        {
            _pass = new FearsVhsPass
            {
                renderPassEvent = passEvent,
                requiresIntermediateTexture = true
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (vhsMaterial == null)
                return;

            var camData = renderingData.cameraData;
            if (camData.cameraType != CameraType.Game)
                return;

            if (!camData.postProcessEnabled)
                return;

            if (camData.camera != null && camData.camera.name.Contains("Lens_RenderCamera"))
                return;

            _pass.Setup(vhsMaterial);
            renderer.EnqueuePass(_pass);
        }

        private sealed class FearsVhsPass : ScriptableRenderPass
        {
            private Material _mat;

            public void Setup(Material mat)
            {
                _mat = mat;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (_mat == null)
                    return;

                var resourceData = frameData.Get<UniversalResourceData>();
                if (resourceData.isActiveTargetBackBuffer)
                    return;

                var source = resourceData.activeColorTexture;
                if (!source.IsValid())
                    return;

                var desc = renderGraph.GetTextureDesc(source);
                desc.name = "_FearsVhsTempColor";
                desc.clearBuffer = false;
                desc.depthBufferBits = 0;

                var dest = renderGraph.CreateTexture(desc);
                var blitParams = new RenderGraphUtils.BlitMaterialParameters(source, dest, _mat, 0);
                renderGraph.AddBlitPass(blitParams, passName: "FearsVHS_Pass");

                resourceData.cameraColor = dest;
            }
        }
    }
}
