using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static Villages.Lang;

namespace Villages
{
    /// <summary>Everything the player can put on a key or mouse button. The order is part of the options file.</summary>
    public enum Act { Forward, Back, Left, Right, Jump, Use, Help, Drop, Village, Build, Turn, Wave, Throw, Map }

    /// <summary>All settings of the player, kept in optionen.json next to the save.</summary>
    [Serializable]
    public class Options
    {
        /// <summary>What villagers and friends call the player.</summary>
        public string name = "";
        /// <summary>The figure as which friends see the player, an index of Looks.</summary>
        public int look;
        /// <summary>The figures to choose from: from the second on, each is the villager with the number 200 + index.</summary>
        public static readonly string[] Looks = { "Any", "Man 1", "Woman 1", "Old man", "Woman 2", "Man 2", "Woman 3", "Man 3", "Old woman" };
        /// <summary>By this a host knows a returning friend again, and the address visited last.</summary>
        public string id = "", address = "";
        public static Options I { get; private set; } = new Options();

        public float sensitivity = 1, fov = 72;
        public bool invertY, headBob = true, vsync = true, clouds = true, bounce = true, film = true;   // clouds, bounce, film: nothing at quality 0
        public float master = 0.8f, music = 0.35f, effects = 0.9f, ambience = 0.7f;
        public int language;   // 0 English, 1 German
        public int quality = 2, fps = 2, uiScale = 1, slot;   // slot: zuletzt gespieltes Dorf
        public bool window; public int width, height;   // 0 = Auflösung des Bildschirms
        public int[] keys = DefaultKeys();

        /// <summary>Codes from here on are mouse buttons, below are values of <see cref="Key"/>.</summary>
        public const int Mouse0 = 1000;
        public static readonly string[] ActNames = { "Forward", "Back", "Left", "Right", "Jump", "Harvest, take, set", "Help at a workplace", "Drop the load", "Manage the village", "Choose a building", "Turn the building", "Wave", "Throw a stick", "Map" };
        public static readonly string[] Qualities = { "Low", "Medium", "High" }, FpsNames = { "30", "60", "120", "144", "Unlimited" }, ScaleNames = { "80 %", "100 %", "115 %", "130 %" };
        static readonly int[] FpsValues = { 30, 60, 120, 144, -1 };
        static readonly float[] Scales = { 0.8f, 1, 1.15f, 1.3f };

        static int[] DefaultKeys() => new[] { (int)Key.W, (int)Key.S, (int)Key.A, (int)Key.D, (int)Key.Space, Mouse0, Mouse0 + 1, (int)Key.Q, (int)Key.Tab, (int)Key.B, (int)Key.R, (int)Key.F, (int)Key.T, (int)Key.M };
        static string FilePath => Path.Combine(Game.Folder, "optionen.json");
        public Vector2Int UiSize => new Vector2Int(Mathf.RoundToInt(1920 / Scales[uiScale]), Mathf.RoundToInt(1080 / Scales[uiScale]));

        public static void Load()
        {
            // Werte der ersten Fassung übernehmen
            I = new Options { sensitivity = PlayerPrefs.GetFloat("sensitivity", 1), master = PlayerPrefs.GetFloat("volume", 0.8f) };
            if (ShotRun.Requested) { I = new Options { id = Guid.NewGuid().ToString("N") }; return; }
            try { if (File.Exists(FilePath)) JsonUtility.FromJsonOverwrite(File.ReadAllText(FilePath), I); }
            catch (Exception e) { Debug.LogWarning("Options not readable: " + e.Message); I = new Options(); }
            I.Check();
            if (I.id == "") { I.id = Guid.NewGuid().ToString("N"); Save(); }
        }

        /// <summary>Brings values from an edited or older file back into range.</summary>
        public void Check()
        {
            name ??= ""; id ??= ""; address ??= ""; look = Mathf.Clamp(look, 0, Looks.Length - 1); sensitivity = Mathf.Clamp(sensitivity, 0.2f, 3); fov = Mathf.Clamp(fov, 60, 100);
            master = Mathf.Clamp01(master); music = Mathf.Clamp01(music); effects = Mathf.Clamp01(effects); ambience = Mathf.Clamp01(ambience);
            language = Mathf.Clamp(language, 0, Lang.Names.Length - 1); quality = Mathf.Clamp(quality, 0, Qualities.Length - 1); fps = Mathf.Clamp(fps, 0, FpsNames.Length - 1); uiScale = Mathf.Clamp(uiScale, 0, ScaleNames.Length - 1); slot = Mathf.Clamp(slot, 0, Game.Slots - 1);
            if (keys != null && keys.Length < ActNames.Length)   // from a version with fewer actions: the new ones get their own keys, if those are free
                keys = keys.Concat(DefaultKeys().Skip(keys.Length)).ToArray();
            if (keys == null || keys.Length != ActNames.Length || keys.Distinct().Count() != keys.Length || !keys.All(Valid)) keys = DefaultKeys();
        }
        static bool Valid(int code) => code >= Mouse0 ? code < Mouse0 + 5 : code != 0 && Enum.IsDefined(typeof(Key), code);

        public static void Save()
        {
            if (ShotRun.Requested) return;
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(I, true)); }
            catch (Exception e) { Debug.LogWarning(e); }
        }

        public static void Reset() { I = new Options { slot = I.slot, language = I.language, name = I.name, look = I.look, id = I.id, address = I.address }; ApplyScreen(); Apply(); }

        /// <summary>Puts an action on a key. If another action already has it, the two swap.</summary>
        public void Bind(Act act, int code)
        {
            int other = Array.IndexOf(keys, code);
            if (other >= 0) keys[other] = keys[(int)act];
            keys[(int)act] = code;
        }

        public static void ApplyScreen()
        {
            if (Application.isEditor || ShotRun.Requested) return;
            int w = I.width, h = I.height;
            if (w <= 0 || h <= 0) { w = I.window ? Display.main.systemWidth * 3 / 4 : Display.main.systemWidth; h = I.window ? Display.main.systemHeight * 3 / 4 : Display.main.systemHeight; }
            Screen.SetResolution(w, h, I.window ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow);
        }

        static int ShadowMap => Application.isEditor || I.quality < 2 ? 2048 : 4096;

        public static void Apply()
        {
            Lang.German = I.language == 1;
            AudioListener.volume = I.master;
            QualitySettings.vSyncCount = I.vsync ? 1 : 0;
            Application.targetFrameRate = FpsValues[I.fps];
            var cam = Game.I.player.cam;
            cam.fieldOfView = I.fov;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = I.quality > 0;
            Game.I.world.ShowGrass(I.quality);
            Game.I.world.Occlusion(I.quality);
            Game.I.world.Glow(I.quality);
            Shader.SetGlobalFloat("_PatternDetail", I.quality);
            Shader.SetGlobalFloat("_SoftAir", I.quality > 0 ? 1 : 0);
            Clouds.On = I.clouds && I.quality > 0;
            Bounce.On = I.bounce && I.quality > 0;
            Game.I.world.Film(I.film);
            Haze.Share = new[] { 0, 4, 2 }[I.quality];
            Shader.SetGlobalVector("_SunShadow", new Vector4(new[] { 0, 10, 24 }[I.quality], new[] { 0, 16, 40 }[I.quality], ShadowMap));
            // im Editor würde das die Projektdatei ändern
            if (Application.isEditor || !(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) return;
            QualitySettings.lodBias = new[] { 0.5f, 0.8f, 1.2f }[I.quality];
            urp.shadowDistance = new[] { 30f, 55f, 85f }[I.quality];
            urp.mainLightShadowmapResolution = ShadowMap;
            urp.msaaSampleCount = new[] { 1, 2, 4 }[I.quality];
            urp.renderScale = I.quality == 0 ? 0.75f : 1;
        }

        // ---------- Eingabe ----------
        static ButtonControl Control(int code)
        {
            if (code < Mouse0) return Keyboard.current?[(Key)code];
            var m = Mouse.current;
            if (m == null) return null;
            switch (code - Mouse0) { case 0: return m.leftButton; case 1: return m.rightButton; case 2: return m.middleButton; case 3: return m.backButton; default: return m.forwardButton; }
        }
        public static bool Held(Act a) => Control(I.keys[(int)a])?.isPressed ?? false;
        public static bool Pressed(Act a) => Control(I.keys[(int)a])?.wasPressedThisFrame ?? false;

        /// <summary>Key or mouse button that went down in this frame, or -1. Esc is reserved for the menu.</summary>
        public static int AnyPressed()
        {
            for (int i = 0; i < 5; i++) if (Control(Mouse0 + i)?.wasPressedThisFrame ?? false) return Mouse0 + i;
            if (Keyboard.current != null)
                foreach (var k in Keyboard.current.allKeys)
                    if (k != null && k.wasPressedThisFrame && k.keyCode != Key.Escape && Valid((int)k.keyCode)) return (int)k.keyCode;
            return -1;
        }

        /// <summary>What can be done, with the key for it in front. The display shows everything in square brackets as a key.</summary>
        public static string Hint(Act a, string what) => "[" + KeyName(a) + "] " + what;

        /// <summary>Name of the key as printed on the player's keyboard.</summary>
        public static string KeyName(Act a)
        {
            int code = I.keys[(int)a];
            if (code >= Mouse0) return new[] { T("Left mouse button"), T("Right mouse button"), T("Middle mouse button"), T("Mouse button 4"), T("Mouse button 5") }[code - Mouse0];
            if (code == (int)Key.Space) return T("Space");
            if (code == (int)Key.Tab) return "Tab";
            string name = Control(code)?.displayName;
            return string.IsNullOrEmpty(name) ? ((Key)code).ToString() : name.ToUpperInvariant();
        }
    }
}
