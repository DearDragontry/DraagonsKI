using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Villages
{
    /// <summary>
    /// The surface of the lake and the camera that sees the world mirrored in it. That camera stands under the water, as deep as the player's eye
    /// is above it, and looks up upside down. So it is an ordinary camera: nothing has to be culled the other way round.
    /// </summary>
    [DefaultExecutionOrder(100)]   // after the title screen has moved the camera
    public class Lake : MonoBehaviour
    {
        public const float Level = -0.18f;
        /// <summary>Layers the mirror leaves out: the lake itself, tufts of grass, and what hangs on the player's camera.</summary>
        public const int Water = 4, Tufts = 8, InHand = 9;

        Camera mirror; Renderer surface; RenderTexture picture; Texture2D currents;
        readonly Plane[] frustum = new Plane[6];

        public static Lake Create(MeshRenderer surface)
        {
            surface.gameObject.layer = Water; surface.shadowCastingMode = ShadowCastingMode.Off;
            var m = surface.sharedMaterial = new Material(Resources.Load<Material>("Water")) { name = "See" };
            m.SetColor("_BaseColor", Art.Col("water") * 0.8f); m.SetColor("_ShoreColor", Color.Lerp(Art.Col("water"), Art.Col("linen"), 0.45f));
            m.SetVector("_Waves", new Vector4(World.ShoreZ + 1, 12, 0.16f));
            var lake = surface.gameObject.AddComponent<Lake>(); lake.surface = surface;
            return lake;
        }

        /// <summary>Takes the currents of the lake and of river, brook and pond.</summary>
        public void SetFlow(Color[] map, Color[] stream)
        {
            Texture2D Picture(int w, int h, Color[] from) { var t = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true) { name = "Strömung", wrapMode = TextureWrapMode.Clamp }; t.SetPixels(from); t.Apply(false); return t; }
            var m = surface.sharedMaterial; m.SetTexture("_FlowMap", Picture(Flow.Width, Flow.Depth, map)); currents = Picture(Flow.StreamWidth, Flow.StreamDepth, stream); m.SetTexture("_StreamMap", currents);
            var area = new Vector4(Flow.StreamCorner.x, Flow.StreamCorner.y, 1 / (Flow.StreamWidth * Flow.StreamTexel), 1 / (Flow.StreamDepth * Flow.StreamTexel)); m.SetVector("_StreamArea", area);
            Shader.SetGlobalTexture("_HazeStream", currents); Shader.SetGlobalVector("_HazeStreamArea", area);   // mist lies over the same water
            m.SetColor("_FoamColor", Art.Col("white"));
            m.SetVector("_FlowArea", new Vector4(Flow.Corner.x, Flow.Corner.y, 1 / (Flow.Width * Flow.Texel), 1 / (Flow.Depth * Flow.Texel)));
        }

        /// <summary>Foam around something new in river or brook, such as the piles of a bridge.</summary>
        public void Foam(Flow.Thing t)
        {
            var area = Flow.Reach(t); if (area.width <= 0 || area.height <= 0) return;
            var part = currents.GetPixels(area.x, area.y, area.width, area.height); Flow.Stand(part, area, t);
            currents.SetPixels(area.x, area.y, area.width, area.height, part); currents.Apply(false);
        }

        void Awake()
        {
            var go = new GameObject("Spiegel") { layer = Water }; go.transform.SetParent(transform);
            mirror = go.AddComponent<Camera>();
            mirror.enabled = false; mirror.depth = -10; mirror.clearFlags = CameraClearFlags.Skybox;
            mirror.cullingMask = ~(1 << Water | 1 << Tufts | 1 << InHand);
            var extra = mirror.GetUniversalAdditionalCameraData();
            extra.renderPostProcessing = false; extra.renderShadows = false;
            // its own volume, because without any URP would switch ambient occlusion on
            extra.volumeLayerMask = 1 << Water;
            var volume = go.AddComponent<Volume>(); volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.profile.Add<ScreenSpaceAmbientOcclusionVolumeOverride>(true).intensity = 0;
        }

        /// <summary>Follows the player's camera, after everything has moved it.</summary>
        void LateUpdate()
        {
            var eye = Game.I.player.cam; var t = eye.transform; int quality = Options.I.quality;
            GeometryUtility.CalculateFrustumPlanes(eye, frustum);
            mirror.enabled = quality > 0 && t.position.y > Level && InView(t.position);
            var at = t.position; at.y = 2 * Level - at.y;
            Shader.SetGlobalVector("_MirrorEye", new Vector4(at.x, at.y, at.z, mirror.enabled ? 1 : 0));
            if (!mirror.enabled) return;

            int share = quality > 1 ? 2 : 4, w = Mathf.Max(1, Screen.width / share), h = Mathf.Max(1, Screen.height / share);
            if (picture == null || picture.width != w || picture.height != h)
            {
                Free();
                picture = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR) { name = "Spiegelbild", antiAliasing = 2 };
                mirror.targetTexture = picture;
                Shader.SetGlobalTexture("_MirrorTexture", picture);
            }
            Vector3 ahead = Vector3.Reflect(t.forward, Vector3.up), up = -Vector3.Reflect(t.up, Vector3.up);
            mirror.transform.SetPositionAndRotation(at, Quaternion.LookRotation(ahead, up));
            mirror.nearClipPlane = eye.nearClipPlane; mirror.farClipPlane = eye.farClipPlane;
            mirror.fieldOfView = Mathf.Min(eye.fieldOfView + 6, 120); mirror.aspect = eye.aspect;   // a little wider, the waves look past the edge
            mirror.ResetProjectionMatrix();
            var straight = mirror.projectionMatrix * mirror.worldToCameraMatrix;
            Shader.SetGlobalMatrix("_MirrorView", straight);
            mirror.cullingMatrix = straight;
            // the near plane lies on the water, a little lower so that no gap opens under the waves
            var toMirror = mirror.worldToCameraMatrix; var normal = toMirror.MultiplyVector(Vector3.up);
            var point = toMirror.MultiplyPoint(new Vector3(0, Level - 0.1f, 0));
            mirror.projectionMatrix = mirror.CalculateObliqueMatrix(new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(point, normal)));
        }

        /// <summary>Asks for strips of the lake, a box as large as the whole is never outside, and for the river, the brook and the pond only close by: from afar the sky is mirror enough.</summary>
        bool InView(Vector3 eye)
        {
            bool Sees(float x, float z, float wide, float deep) => GeometryUtility.TestPlanesAABB(frustum, new Bounds(new Vector3(x, Level, z), new Vector3(wide, 0.4f, deep)));
            for (int i = 0; i < 12; i++) if (Sees(-198 + i * 36, Land.ShoreZ - 98, 36, 200)) return true;
            for (float z = Mathf.Max(Land.ShoreZ, eye.z - 42); z < eye.z + 42; z += 7)
            {
                if (Mathf.Abs(Land.RiverX(z) - eye.x) < 42 && Sees(Land.RiverX(z), z, 13, 7)) return true;
                if (z < Land.Pond.z && Mathf.Abs(Land.BrookX(z) - eye.x) < 26 && Sees(Land.BrookX(z), z, 4, 7)) return true;
            }
            if ((eye - Land.Pond).magnitude < 50 && Sees(Land.Pond.x, Land.Pond.z, 24, 24)) return true;
            return false;
        }

        void Free() { if (picture == null) return; mirror.targetTexture = null; picture.Release(); Destroy(picture); }
        void OnDestroy() { if (mirror != null) Free(); }
    }
}
