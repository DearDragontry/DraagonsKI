using UnityEngine;
using UnityEngine.Rendering;

namespace Villages
{
    /// <summary>
    /// Clouds with a body, see Clouds.shader. Too dear for every picture, so the whole sky is drawn strip by strip over sixteen frames into a texture,
    /// while the sky fades from the last finished one but one to the last. The sky of the lake's mirror shows the same.
    /// </summary>
    public class Clouds : MonoBehaviour
    {
        /// <summary>Off: Sky.shader draws its flat clouds. Set by Options.Apply.</summary>
        public static bool On;

        const int Size = 1536, Strips = 16, Grain = 128;
        static readonly int Dome = Shader.PropertyToID("_CloudDome"), Fade = Shader.PropertyToID("_CloudFade"), Now = Shader.PropertyToID("_CloudNow"), Before = Shader.PropertyToID("_CloudBefore"),
            Clock = Shader.PropertyToID("_CloudTime"), Layer = Shader.PropertyToID("_CloudLayer"), Noise = Shader.PropertyToID("_CloudNoise"), SunAt = Shader.PropertyToID("_SunAt"), Lit = Shader.PropertyToID("_CloudLit");

        Material material; RenderTexture noise; CommandBuffer commands;
        readonly RenderTexture[] skies = new RenderTexture[3];   // before, now, being drawn
        int strip; Vector3 sun;

        /// <summary>After Game has set the time of day.</summary>
        void LateUpdate()
        {
            bool seen = On && Shader.GetGlobalVector(Lit).w > 0;   // none at night
            Shader.SetGlobalFloat(Dome, seen ? 1 : 0);
            if (!seen) { sun = Vector3.zero; return; }

            commands ??= new CommandBuffer { name = "Clouds" }; commands.Clear();
            bool fresh = noise == null || !noise.IsCreated() || !skies[0].IsCreated();
            if (fresh) Prepare();
            Vector3 at = Shader.GetGlobalVector(SunAt);
            if (fresh || Vector3.Angle(at, sun) > 1)   // another time of day all at once: no fading from the old one
            {
                Shader.SetGlobalFloat(Clock, Time.time);
                for (int i = 1; i < 3; i++) Draw(skies[i], 0, Strips);
                strip = Strips;
            }
            sun = at;
            if (strip == Strips)
            {
                (skies[0], skies[1], skies[2]) = (skies[1], skies[2], skies[0]); strip = 0;
                commands.SetGlobalFloat(Clock, Time.time);
            }
            Draw(skies[2], strip, 1);
            Graphics.ExecuteCommandBuffer(commands);
            strip++;
            Shader.SetGlobalTexture(Before, skies[0]); Shader.SetGlobalTexture(Now, skies[1]);
            Shader.SetGlobalFloat(Fade, strip / (float)Strips);
        }

        void Draw(RenderTexture sky, int first, int count)
        {
            const int tall = Size / Strips;
            commands.SetRenderTarget(sky);
            commands.EnableScissorRect(new Rect(0, first * tall, Size, count * tall));
            commands.DrawProcedural(Matrix4x4.identity, material, 1, MeshTopology.Triangles, 3);
            commands.DisableScissorRect();
        }

        void Prepare()
        {
            Free();
            material = Resources.Load<Material>("Clouds");
            noise = new RenderTexture(Grain, Grain, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) { name = "Wolkenrauschen", dimension = TextureDimension.Tex3D, volumeDepth = Grain, wrapMode = TextureWrapMode.Repeat };
            noise.Create();
            for (int i = 0; i < Grain; i++)
            {
                commands.SetRenderTarget(noise, 0, CubemapFace.Unknown, i);
                commands.SetGlobalFloat(Layer, (i + 0.5f) / Grain);
                commands.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3);
            }
            Shader.SetGlobalTexture(Noise, noise);
            for (int i = 0; i < 3; i++) { skies[i] = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGBHalf) { name = "Wolken", wrapMode = TextureWrapMode.Clamp }; skies[i].Create(); }
        }

        void Free() { if (noise == null) return; Destroy(noise); foreach (var s in skies) Destroy(s); }
        void OnDestroy() { Free(); commands?.Release(); Shader.SetGlobalFloat(Dome, 0); }
    }
}
