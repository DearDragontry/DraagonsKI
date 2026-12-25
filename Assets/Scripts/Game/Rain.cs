using UnityEngine;

namespace Villages
{
    /// <summary>
    /// Showers. The host decides when one begins, so it rains for all players at once. How the world looks then is up to World.Light and the shaders,
    /// drops and sound to Fx and Sfx, and the villagers run for a roof.
    /// shortcut: who joins during a shower only sees the next one; send the seconds left with the save if that ever bothers.
    /// </summary>
    public class Rain : MonoBehaviour
    {
        /// <summary>How hard it rains and how wet everything is, from 0 to 1.</summary>
        public static float Now { get; private set; }
        public static float Wet { get; private set; }
        /// <summary>The rainbow while the last drops dry in the sun, from 0 to 1.</summary>
        public static float Bow => over ? Mathf.Clamp01(Wet * 1.6f) * (1 - Now) : 0;
        static bool over; float left, pause; bool praised;
        static readonly int Weather = Shader.PropertyToID("_Weather");
        static Village V => Game.I.V;

        void Awake() { Now = Wet = 0; over = false; pause = V.B.rainPause * Random.Range(0.4f, 1.2f); }
        /// <summary>A shower of so many seconds.</summary>
        public void Begin(float seconds) { left = seconds; over = praised = false; }
        /// <summary>The weather at once, for pictures: raining or just over.</summary>
        public void Set(bool raining) { left = raining ? 999 : 0; Now = raining ? 1 : 0; Wet = 1; over = !raining; praised = true; Show(); }

        /// <summary>Fine and dry again at once.</summary>
        public void Clear() { left = Now = Wet = 0; over = false; Show(); }

        void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0 || Game.I.hud.Title) return;
            if (!V.Guest && !Game.I.saveBlocked && left <= 0 && (pause -= dt) < 0)
            {
                pause = V.B.rainPause * Random.Range(0.6f, 1.4f);
                V.Do(new Op { what = Deed.Rain, who = -1, x = V.B.rainSeconds * Random.Range(0.7f, 1.4f) });
                Game.I.chatter.Near(Game.I.player.transform.position, 25, Talk.Rain, V.me);
            }
            if (left > 0 && (left -= dt) <= 0) over = true;
            Now = Mathf.MoveTowards(Now, left > 0 ? 1 : 0, dt / 9); Wet = Mathf.MoveTowards(Wet, Now > 0.2f ? 1 : 0, dt / (Now > 0.2f ? 14 : 80));
            if (!praised && Bow > 0.8f) { praised = true; Game.I.chatter.Near(Game.I.player.transform.position, 25, Talk.Bow, V.me); }
            Show();
        }

        void Show() => Shader.SetGlobalVector(Weather, new Vector4(Now, Wet, Bow));
        void OnDestroy() => Shader.SetGlobalVector(Weather, Vector4.zero);
    }
}
