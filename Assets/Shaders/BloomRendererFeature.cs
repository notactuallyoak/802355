using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

public class BloomRendererFeature : ScriptableRendererFeature
{
    [System.Serializable]
    public class BloomSettings
    {
        public Shader bloomShader;

        [Header("Bloom Tuning")]
        [Range(0f, 1.5f)] public float threshold = 0.55f;
        [Range(0f, 3.0f)] public float intensity = 1.25f;
        [Range(0.5f, 3.0f)] public float blurSpread = 1.5f;

        [Header("Performance")]
        [Range(2, 8)] public int downsample = 4;
        [Range(1, 4)] public int blurIterations = 2;

        public RenderPassEvent passEvent = RenderPassEvent.BeforeRenderingPostProcessing;
    }

    public BloomSettings settings = new BloomSettings();
    private Material bloomMat;
    private BloomPass bloomPass;

    public override void Create()
    {
        if (settings.bloomShader == null)
            settings.bloomShader = Shader.Find("Hidden/Bloom");

        if (settings.bloomShader != null && bloomMat == null)
            bloomMat = CoreUtils.CreateEngineMaterial(settings.bloomShader);

        bloomPass = new BloomPass(bloomMat, settings)
        {
            renderPassEvent = settings.passEvent
        };
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (bloomMat == null || renderingData.cameraData.cameraType == CameraType.Preview)
            return;

        renderer.EnqueuePass(bloomPass);
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(bloomMat);
    }

    private class BloomPass : ScriptableRenderPass
    {
        private readonly Material mat;
        private readonly BloomSettings settings;
        private static readonly int ThresholdId = Shader.PropertyToID("_Threshold");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private static readonly int BlurSpreadId = Shader.PropertyToID("_BlurSpread");
        private static readonly int BloomTexId = Shader.PropertyToID("_BloomTex");

        private class CompositePassData
        {
            public TextureHandle source;
            public TextureHandle bloom;
            public Material material;
        }

        public BloomPass(Material material, BloomSettings settings)
        {
            mat = material;
            this.settings = settings;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            if (resourceData.isActiveTargetBackBuffer)
                return;

            TextureHandle src = resourceData.activeColorTexture;
            TextureDesc desc = renderGraph.GetTextureDesc(src);
            desc.depthBufferBits = DepthBits.None;
            desc.msaaSamples = MSAASamples.None;

            // Keep a copy of the original camera frame for the final composite
            TextureDesc srcCopyDesc = desc;
            srcCopyDesc.name = "_BloomSrcCopy";
            srcCopyDesc.clearBuffer = false;
            TextureHandle srcCopy = renderGraph.CreateTexture(srcCopyDesc);
            renderGraph.AddBlitPass(src, srcCopy, Vector2.one, Vector2.zero, passName: "Bloom Copy Source");

            // Downsampled ping-pong targets (Geometry Wars 1/4 res)
            int ds = Mathf.Max(2, settings.downsample);
            desc.width = Mathf.Max(1, desc.width / ds);
            desc.height = Mathf.Max(1, desc.height / ds);
            desc.filterMode = FilterMode.Bilinear;
            desc.clearBuffer = false;

            desc.name = "_BloomRT_A";
            TextureHandle rtA = renderGraph.CreateTexture(desc);
            desc.name = "_BloomRT_B";
            TextureHandle rtB = renderGraph.CreateTexture(desc);

            mat.SetFloat(ThresholdId, settings.threshold);
            mat.SetFloat(IntensityId, settings.intensity);
            mat.SetFloat(BlurSpreadId, settings.blurSpread);

            // Pass 0: Bright-Pass extraction
            var brightParams = new RenderGraphUtils.BlitMaterialParameters(srcCopy, rtA, mat, 0);
            renderGraph.AddBlitPass(brightParams, passName: "Bloom Bright Pass");

            // Pass 1 & 2: Separable Gaussian Blur ping-pong
            int iterations = Mathf.Max(1, settings.blurIterations);
            for (int i = 0; i < iterations; i++)
            {
                var blurHParams = new RenderGraphUtils.BlitMaterialParameters(rtA, rtB, mat, 1);
                renderGraph.AddBlitPass(blurHParams, passName: "Bloom Blur H");

                var blurVParams = new RenderGraphUtils.BlitMaterialParameters(rtB, rtA, mat, 2);
                renderGraph.AddBlitPass(blurVParams, passName: "Bloom Blur V");
            }

            // Pass 3: Additive Composite back onto active color buffer
            using (var builder = renderGraph.AddRasterRenderPass<CompositePassData>("Bloom Composite", out var passData))
            {
                passData.source = srcCopy;
                passData.bloom = rtA;
                passData.material = mat;

                builder.UseTexture(srcCopy, AccessFlags.Read);
                builder.UseTexture(rtA, AccessFlags.Read);
                builder.SetRenderAttachment(src, 0, AccessFlags.Write);

                builder.SetRenderFunc((CompositePassData data, RasterGraphContext ctx) =>
                {
                    data.material.SetTexture(BloomTexId, data.bloom);
                    Blitter.BlitTexture(ctx.cmd, data.source, new Vector4(1f, 1f, 0f, 0f), data.material, 3);
                });
            }
        }
    }
}