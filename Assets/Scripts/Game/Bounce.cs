using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Villages
{
    /// <summary>
    /// Light that grass, clay and roofs throw on what stands beside them. Between the depth pictures and the surfaces it gathers the colours of the last
    /// frame at half size, the lit shader adds them to the ambient light with the true colour of every surface, see Bounce.hlsl.
    /// URP 17.7 has a Surface Cache GI, but that traces rays, replaces the whole ambient light and knows one colour per material, wrong for villagers.
    /// </summary>
    public class Bounce : ScriptableRendererFeature
    {
        /// <summary>Set by Options.Apply.</summary>
        public static bool On;

        public Shader shader;   // set by Setup, so the build has it
        Material material; Pass gather, keep; readonly Past past = new Past();

        class Past { public RTHandle picture; public Matrix4x4 view; public int frame = -1; }

        public override void Create()
        {
            if (shader == null) return;
            material = CoreUtils.CreateEngineMaterial(shader);
            gather = new Pass { material = material, past = past, renderPassEvent = RenderPassEvent.AfterRenderingPrePasses };
            gather.ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
            keep = new Pass { material = material, past = past, keeps = true, renderPassEvent = RenderPassEvent.BeforeRenderingTransparents };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            var cam = data.cameraData.camera;
            if (!On || gather == null || cam.cameraType != CameraType.Game || cam.targetTexture != Film.Page) return;   // not in the mirror of the lake
            renderer.EnqueuePass(gather); renderer.EnqueuePass(keep);
        }

        protected override void Dispose(bool disposing) { CoreUtils.Destroy(material); past.picture?.Release(); past.picture = null; past.frame = -1; }

        class Pass : ScriptableRenderPass
        {
            public Material material; public Past past; public bool keeps;

            class Data { public Material material; public int index; public TextureHandle from, past; public Matrix4x4 view; public Vector4 size; public Vector2 step; public float on; }

            const float Strength = 3f;   // more than 1: what stands outside the picture is missing
            static readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            static readonly int Picture = Shader.PropertyToID("_BouncePicture"), PastPicture = Shader.PropertyToID("_BouncePast"), PastView = Shader.PropertyToID("_BouncePastView"),
                Size = Shader.PropertyToID("_BounceSize"), Step = Shader.PropertyToID("_BounceStep"), Light = Shader.PropertyToID("_BounceLight"), Shown = Shader.PropertyToID("_BounceOn");

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var screen = frame.Get<UniversalResourceData>(); var camera = frame.Get<UniversalCameraData>(); var view = camera.cameraTargetDescriptor;
                int w = Mathf.Max(1, view.width / 2), h = Mathf.Max(1, view.height / 2); var size = new Vector4(w, h, 1f / w, 1f / h);
                var small = new TextureDesc(w, h) { format = GraphicsFormat.R16G16B16A16_SFloat, filterMode = FilterMode.Point, name = "Bounce" };
                if (keeps)
                {
                    if (RenderingUtils.ReAllocateHandleIfNeeded(ref past.picture, new RenderTextureDescriptor(w, h, GraphicsFormat.B10G11R11_UFloatPack32, 0), FilterMode.Bilinear, TextureWrapMode.Clamp, name: "Last frame")) past.frame = -1;
                    Draw(graph, 2, screen.activeColorTexture, TextureHandle.nullHandle, graph.ImportTexture(past.picture), size, Vector2.zero, 0);
                    past.view = GL.GetGPUProjectionMatrix(camera.GetProjectionMatrix(), true) * camera.GetViewMatrix(); past.frame = Time.frameCount;
                    return;
                }
                if (past.picture == null || past.frame < Time.frameCount - 1) return;   // nothing to look at yet
                TextureHandle a = graph.CreateTexture(small), b = graph.CreateTexture(small), c = graph.CreateTexture(small), d = graph.CreateTexture(small), e = graph.CreateTexture(small);
                Draw(graph, 0, TextureHandle.nullHandle, graph.ImportTexture(past.picture), a, size, Vector2.zero, 0);
                Draw(graph, 1, a, TextureHandle.nullHandle, b, size, Vector2.right, 0);
                Draw(graph, 1, b, TextureHandle.nullHandle, c, size, Vector2.up, 0);
                Draw(graph, 1, c, TextureHandle.nullHandle, d, size, 3 * Vector2.right, 0);
                Draw(graph, 1, d, TextureHandle.nullHandle, e, size, 3 * Vector2.up, Strength);
            }

            /// <summary>One step. <paramref name="on"/>: how much of it the surfaces drawn afterwards take in, 0 for none.</summary>
            void Draw(RenderGraph graph, int index, TextureHandle from, TextureHandle old, TextureHandle to, Vector4 size, Vector2 step, float on)
            {
                using var builder = graph.AddRasterRenderPass<Data>("Bounce", out var data);
                data.material = material; data.index = index; data.from = from; data.past = old; data.view = past.view; data.size = size; data.step = step; data.on = on;
                if (from.IsValid()) builder.UseTexture(from);
                if (old.IsValid()) builder.UseTexture(old);
                builder.UseAllGlobalTextures(true);   // depth and normals
                builder.AllowGlobalStateModification(true);
                builder.SetRenderAttachment(to, 0, AccessFlags.WriteAll);
                if (on > 0) builder.SetGlobalTextureAfterPass(to, Light);
                builder.SetRenderFunc(static (Data d, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalVector(Size, d.size); if (d.on > 0) context.cmd.SetGlobalFloat(Shown, d.on);
                    block.Clear(); block.SetVector(Step, d.step); block.SetMatrix(PastView, d.view);
                    if (d.from.IsValid()) block.SetTexture(Picture, d.from);
                    if (d.past.IsValid()) block.SetTexture(PastPicture, d.past);
                    context.cmd.DrawProcedural(Matrix4x4.identity, d.material, d.index, MeshTopology.Triangles, 3, 1, block);
                    if (d.index == 2) context.cmd.SetGlobalFloat(Shown, 0);   // the next picture may be the mirror's
                });
            }
        }
    }
}
