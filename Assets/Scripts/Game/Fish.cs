using UnityEngine;

namespace Villages
{
    /// <summary>Now and then a fish leaps where the player can see water: up, over and in again, with rings of drops at both ends.</summary>
    public class Fish : MonoBehaviour
    {
        const float Air = 0.95f, Long = 1.5f, High = 0.75f;
        Transform fish; float wait = 6, time = -1, turn;
        Vector3 from;

        void Awake() { fish = Art.Make("fish", transform, Vector3.zero).transform; fish.gameObject.SetActive(false); }

        void Update()
        {
            if (time >= 0) { Leap(); return; }
            if ((wait -= Time.deltaTime) > 0) return;
            wait = Random.Range(5f, 16); var eye = Game.I.player.cam.transform;
            for (int i = 0; i < 14; i++)
            {
                turn = Random.value * 360; from = eye.position + Quaternion.Euler(0, eye.eulerAngles.y + Random.Range(-45, 45f), 0) * Vector3.forward * Random.Range(6, 28f); from.y = Lake.Level;
                var to = from + Way * Long;
                if (Land.FromWater(from.x, from.z) < -1.2f && Land.FromWater(to.x, to.z) < -1.2f) { time = 0; fish.gameObject.SetActive(true); Splash(from); return; }
            }
        }

        Vector3 Way => Quaternion.Euler(0, turn, 0) * Vector3.forward;

        void Leap()
        {
            time += Time.deltaTime; float k = Mathf.Min(1, time / Air), slope = 4 * High * (1 - 2 * k) / Long;
            fish.SetPositionAndRotation(from + Way * (Long * k) + Vector3.up * (4 * High * k * (1 - k) - 0.1f), Quaternion.Euler(-Mathf.Atan(slope) * Mathf.Rad2Deg, turn, 25 * Mathf.Sin(k * 9)));
            if (k < 1) return;
            time = -1; fish.gameObject.SetActive(false); Splash(from + Way * Long);
        }

        static void Splash(Vector3 at) { for (int i = 0; i < 2; i++) Fx.Splash(at); Sfx.At("splash", at, 0.4f); }
    }
}
