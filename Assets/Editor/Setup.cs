using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Villages
{
    /// <summary>The pictures of the build window are small and compressed.</summary>
    public class PreviewImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Previews/")) return;
            var t = (TextureImporter)assetImporter; t.maxTextureSize = 512; t.textureCompression = TextureImporterCompression.Compressed; t.alphaIsTransparency = true; t.isReadable = false;
        }
    }

    /// <summary>Creates the scene and project assets from code and builds the Windows game.</summary>
    public static class Setup
    {
        const string ScenePath = "Assets/Scenes/Village.unity", Res = "Assets/Resources/";

        [MenuItem("Villages/1 Projekt einrichten")]
        public static void Create()
        {
            Directory.CreateDirectory("Assets/Scenes"); Directory.CreateDirectory("Assets/Settings");
            PlayerSettings.companyName = "DearDragontry"; PlayerSettings.productName = "Thatchfolk";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var input = settings.FindProperty("activeInputHandler");
            if (input != null) { input.intValue = 1; settings.ApplyModifiedPropertiesWithoutUndo(); }

            const string pipe = "Assets/Settings/Pipeline.asset";
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipe);
            if (urp == null)
            {
                var data = ScriptableObject.CreateInstance<UniversalRendererData>();
                data.renderingMode = RenderingMode.ForwardPlus;
                data.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
                AssetDatabase.CreateAsset(data, "Assets/Settings/Renderer.asset");
                urp = UniversalRenderPipelineAsset.Create(data);
                AssetDatabase.CreateAsset(urp, pipe);
            }
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/Renderer.asset");
            if (!renderer.rendererFeatures.Exists(f => f is ScreenSpaceAmbientOcclusion))
            {
                var ao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>(); ao.name = "ScreenSpaceAmbientOcclusion";   // its settings are in World
                AssetDatabase.AddObjectToAsset(ao, renderer);
                renderer.rendererFeatures.Add(ao);
                EditorUtility.SetDirty(renderer);
                AssetDatabase.SaveAssets();
            }
            if (!renderer.rendererFeatures.Exists(f => f is Haze))
            {
                var haze = ScriptableObject.CreateInstance<Haze>(); haze.name = "Haze"; haze.shader = Shader.Find("Hidden/Villages/Haze");
                AssetDatabase.AddObjectToAsset(haze, renderer);
                renderer.rendererFeatures.Add(haze);
                EditorUtility.SetDirty(renderer);
                AssetDatabase.SaveAssets();
            }
            if (!renderer.rendererFeatures.Exists(f => f is Bounce))
            {
                var bounce = ScriptableObject.CreateInstance<Bounce>(); bounce.name = "Bounce"; bounce.shader = Shader.Find("Hidden/Villages/Bounce");
                AssetDatabase.AddObjectToAsset(bounce, renderer);
                renderer.rendererFeatures.Add(bounce);
                EditorUtility.SetDirty(renderer);
                AssetDatabase.SaveAssets();
            }
            urp.shadowDistance = 85; urp.shadowCascadeCount = 4; urp.shadowDepthBias = 0.4f; urp.shadowNormalBias = 0;   // a normal bias shrinks the parts and lets light through the joints
            var shadows = new SerializedObject(urp);
            foreach (var name in new[] { "m_AdditionalLightShadowsSupported", "m_SoftShadowsSupported" }) shadows.FindProperty(name).boolValue = true;   // for the campfire
            shadows.ApplyModifiedPropertiesWithoutUndo();
             urp.msaaSampleCount = 4; urp.supportsHDR = true;
            EditorUtility.SetDirty(urp);
            GraphicsSettings.defaultRenderPipeline = urp;
            for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = urp; }

            if (!File.Exists(Res + "Lit.mat")) AssetDatabase.CreateAsset(new Material(Shader.Find("Villages/Village")) { enableInstancing = true }, Res + "Lit.mat");
            if (!File.Exists(Res + "Leaf.mat"))
            {
                var m = new Material(Shader.Find("Villages/Village")) { enableInstancing = true, renderQueue = (int)RenderQueue.AlphaTest };
                m.SetFloat("_Smoothness", 0.05f); m.SetFloat("_AlphaClip", 1); m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_Cull", 0); m.SetFloat("_AlphaToMask", 1); m.SetOverrideTag("RenderType", "TransparentCutout");
                AssetDatabase.CreateAsset(m, Res + "Leaf.mat");
            }
            if (!File.Exists(Res + "Water.mat")) AssetDatabase.CreateAsset(new Material(Shader.Find("Villages/Water")), Res + "Water.mat");
            if (!File.Exists(Res + "Fall.mat")) AssetDatabase.CreateAsset(new Material(Shader.Find("Villages/Fall")), Res + "Fall.mat");
            if (!File.Exists(Res + "Sky.mat")) AssetDatabase.CreateAsset(new Material(Shader.Find("Villages/Sky")), Res + "Sky.mat");
            if (!File.Exists(Res + "Clouds.mat")) AssetDatabase.CreateAsset(new Material(Shader.Find("Hidden/Villages/Clouds")), Res + "Clouds.mat");
            if (!File.Exists(Res + "Particle.mat")) AssetDatabase.CreateAsset(new Material(Shader.Find("Villages/Particle")), Res + "Particle.mat");
            if (!File.Exists(Res + "Glow.mat")) { var m = new Material(Shader.Find("Villages/Particle")) { renderQueue = (int)RenderQueue.Geometry }; m.SetFloat("_Glow", 3f); m.SetFloat("_ZWrite", 1); m.SetFloat("_Flame", 1.3f); AssetDatabase.CreateAsset(m, Res + "Glow.mat"); }   // flames and embers
            if (!File.Exists(Res + "Ghost.mat"))
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { renderQueue = 3000 };
                m.SetFloat("_Surface", 1); m.SetFloat("_ZWrite", 0); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                var c = Art.Col("ember"); c.a = 0.24f; m.SetColor("_BaseColor", c);
                AssetDatabase.CreateAsset(m, Res + "Ghost.mat");
            }
            if (!File.Exists(Res + "Panel.asset"))
            {
                var p = ScriptableObject.CreateInstance<PanelSettings>();
                p.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Res + "Theme.tss");
                p.scaleMode = PanelScaleMode.ScaleWithScreenSize; p.referenceResolution = new Vector2Int(1920, 1080);
                AssetDatabase.CreateAsset(p, Res + "Panel.asset");
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Game").AddComponent<Game>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Villages/2 Windows-Spiel bauen")]
        public static void Build()
        {
            // "-to [folder]" baut woanders hin, damit eine laufende Fassung nicht gestört wird
            var args = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(args, "-to") + 1;
            string folder = i > 0 && i < args.Length ? args[i] : "Builds/Windows";
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icon.png");
            PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Standalone, System.Array.ConvertAll(PlayerSettings.GetIconSizes(UnityEditor.Build.NamedBuildTarget.Standalone, IconKind.Application), _ => icon), IconKind.Application);
            var report = BuildPipeline.BuildPlayer(new[] { ScenePath }, folder + "/Thatchfolk.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
            Debug.Log("Build: " + report.summary.result + ", " + report.summary.totalSize / 1048576 + " MB");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>Where every part of every building stands, for the pictures in the build window, see Tools/blender/make_previews.py.</summary>
        [MenuItem("Villages/3 Write slots for previews")]
        public static void Slots()
        {
            Directory.CreateDirectory("Temp/slots");
            foreach (var p in Plans.Catalog)
                File.WriteAllLines("Temp/slots/" + p.id + ".txt", p.slots.ConvertAll(s => System.FormattableString.Invariant($"{s.phase} {s.model} {s.pos.x} {s.pos.y} {s.pos.z} {s.rot.x} {s.rot.y} {s.rot.z} {s.rot.w} {s.scale.x} {s.scale.y} {s.scale.z}")));
        }
    }
}
