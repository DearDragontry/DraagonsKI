using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Villages
{
    /// <summary>
    /// Light in the air: beams of the sun, mist at dawn, the glow around the campfire. Drawn small, blurred and laid over the picture, see Haze.shader.
    /// URP 17.7 carries a volumetric fog of its own, but it is switched off in the package (VOLUMETRIC_FOG is defined nowhere).
    /// </summary>
    public class Haze : ScriptableRendererFeature
    {
        /// <summary>The small picture is the screen divided by this, 0 for no haze. Set by Options.Apply.</summary>
        public static int Share;
        /// <summary>Nothing to see in the air, so nothing is drawn. Set by World.Light.</summary>
        public static bool Clear;

        public Shader shader;   // set by Setup, so the build has it
        Material material; Pass pass;

        public override void Create()
        {
            if (shader == null) return;
            material = CoreUtils.CreateEngineMaterial(shader);
            pass = new Pass { material = material, renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
            pass.ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            var cam = data.cameraData.camera;
            if (Share > 0 && !Clear && pass != null && cam.cameraType == CameraType.Game && cam.targetTexture == Film.Page) renderer.EnqueuePass(pass);   // not in the mirror of the lake
        }

        protected override void Dispose(bool disposing) => CoreUtils.Destroy(material);

        class Pass : ScriptableRenderPass
        {
            public Material material;

            class Data { public Material material; public int index; public TextureHandle from; public Vector4 size; public Vector2 step; }

            static readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            static readonly int Picture = Shader.PropertyToID("_HazePicture"), Size = Shader.PropertyToID("_HazeSize"), Step = Shader.PropertyToID("_HazeStep");

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var screen = frame.Get<UniversalResourceData>(); var view = frame.Get<UniversalCameraData>().cameraTargetDescriptor;
                int w = Mathf.Max(1, view.width / Share), h = Mathf.Max(1, view.height / Share); var size = new Vector4(w, h, 1f / w, 1f / h);
                var small = new TextureDesc(w, h) { format = GraphicsFormat.R16G16B16A16_SFloat, filterMode = FilterMode.Point, name = "Haze" };
                TextureHandle a = graph.CreateTexture(small), b = graph.CreateTexture(small), c = graph.CreateTexture(small);
                Draw(graph, 0, TextureHandle.nullHandle, a, size, Vector2.zero);
                Draw(graph, 1, a, b, size, Vector2.right);
                Draw(graph, 1, b, c, size, Vector2.up);
                Draw(graph, 2, c, screen.activeColorTexture, size, Vector2.zero);
            }

            void Draw(RenderGraph graph, int index, TextureHandle from, TextureHandle to, Vector4 size, Vector2 step)
            {
                using var builder = graph.AddRasterRenderPass<Data>("Haze", out var data);
                data.material = material; data.index = index; data.from = from; data.size = size; data.step = step;
                if (from.IsValid()) builder.UseTexture(from);
                builder.UseAllGlobalTextures(true);   // depth and shadows
                builder.SetRenderAttachment(to, 0, index == 2 ? AccessFlags.ReadWrite : AccessFlags.WriteAll);
                builder.SetRenderFunc(static (Data d, RasterGraphContext context) =>
                {
                    block.Clear(); block.SetVector(Size, d.size); block.SetVector(Step, d.step);
                    if (d.from.IsValid()) block.SetTexture(Picture, d.from);
                    context.cmd.DrawProcedural(Matrix4x4.identity, d.material, d.index, MeshTopology.Triangles, 3, 1, block);
                });
            }
        }
    }
}
