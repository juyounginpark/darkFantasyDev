using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;

// 화면을 '고정 세로 해상도'로 다운샘플한 뒤 Nearest(점) 업스케일해,
// 화면 해상도와 무관하게 일정한 픽셀 크기의 픽셀아트 렌더를 만드는 URP 렌더러 피처.
// (URP 17 / Unity 6 RenderGraph 기반)
public class PixelRenderFeature : ScriptableRendererFeature
{
    [System.Serializable]
    public class Settings
    {
        [Tooltip("렌더할 세로 픽셀 수. 작을수록 픽셀이 굵어진다. (예: 240, 180, 144)")]
        [Range(32, 1080)] public int verticalResolution = 180;

        [Tooltip("효과 적용 시점. 포스트프로세싱 결과까지 픽셀화하려면 AfterRenderingPostProcessing.")]
        public RenderPassEvent renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
    }

    [SerializeField] private Settings settings = new Settings();
    private PixelPass pass;

    public override void Create()
    {
        pass = new PixelPass(settings)
        {
            renderPassEvent = settings.renderPassEvent,
            // 백버퍼가 아닌 중간 컬러 텍스처를 보장해 읽기/쓰기 블릿이 가능하게 함
            requiresIntermediateTexture = true
        };
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (renderingData.cameraData.cameraType == CameraType.Game && settings.verticalResolution > 0)
            renderer.EnqueuePass(pass);
    }

    private class PixelPass : ScriptableRenderPass
    {
        private readonly Settings settings;

        public PixelPass(Settings s) { settings = s; }

        private class PassData
        {
            public TextureHandle source;
            public bool bilinear;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resourceData = frameData.Get<UniversalResourceData>();
            var cameraData = frameData.Get<UniversalCameraData>();

            TextureHandle camColor = resourceData.activeColorTexture;
            if (!camColor.IsValid())
                return;

            RenderTextureDescriptor camDesc = cameraData.cameraTargetDescriptor;
            int h = Mathf.Clamp(settings.verticalResolution, 8, Mathf.Max(8, camDesc.height));
            float aspect = camDesc.height > 0 ? (float)camDesc.width / camDesc.height : 16f / 9f;
            int w = Mathf.Max(8, Mathf.RoundToInt(h * aspect));

            // 저해상도 텍스처 (카메라 컬러의 포맷을 복사하고 크기/필터만 변경)
            TextureDesc lowDesc = renderGraph.GetTextureDesc(camColor);
            lowDesc.name = "PixelLowRes";
            lowDesc.width = w;
            lowDesc.height = h;
            lowDesc.clearBuffer = false;
            lowDesc.filterMode = FilterMode.Point;
            TextureHandle lowRes = renderGraph.CreateTexture(lowDesc);

            // 1) 다운샘플: camColor -> lowRes (bilinear 로 평균내어 저해상도 생성)
            AddBlit(renderGraph, camColor, lowRes, true, "Pixel_Downsample");
            // 2) 업샘플: lowRes -> camColor (point 로 또렷한 픽셀 경계)
            AddBlit(renderGraph, lowRes, camColor, false, "Pixel_Upsample");
        }

        private static void AddBlit(RenderGraph rg, TextureHandle src, TextureHandle dst, bool bilinear, string passName)
        {
            using var builder = rg.AddRasterRenderPass<PassData>(passName, out var data);
            data.source = src;
            data.bilinear = bilinear;

            builder.UseTexture(src, AccessFlags.Read);
            builder.SetRenderAttachment(dst, 0, AccessFlags.Write);
            builder.AllowGlobalStateModification(true);

            builder.SetRenderFunc((PassData d, RasterGraphContext ctx) =>
                Blitter.BlitTexture(ctx.cmd, d.source, new Vector4(1f, 1f, 0f, 0f), 0f, d.bilinear));
        }
    }
}
