using System.Linq;
using UnityEngine;

namespace Villages
{
    /// <summary>
    /// A stick that a player throws for the village dog. It flies the same way for all players, and everybody sees by themselves when the dog has it
    /// and when it is back: only the dog moves by the word of the host.
    /// </summary>
    public class Stick : MonoBehaviour
    {
        static Stick last;
        Someone by; Vector3 from; float t, age; bool landed; Wild dog;
        /// <summary>Where it comes down.</summary>
        public Vector3 Place { get; private set; }
        /// <summary>True while the dog carries it.</summary>
        public bool Held { get; private set; }
        /// <summary>The player who has thrown it.</summary>
        public Someone By => by;

        /// <summary>Lets a player throw a stick to a place. There is only ever one, the one before disappears.</summary>
        public static void Throw(Someone by, Vector3 to)
        {
            if (last != null) Destroy(last.gameObject);
            last = Art.Make("stick", Game.I.world.transform, by.at + Vector3.up * 1.5f).AddComponent<Stick>();
            last.by = by; last.from = last.transform.position; to.y = Game.I.world.Seen(to.x, to.z) + 0.07f; last.Place = to; last.dog = Game.I.world.wild.FirstOrDefault(w => w.Tame);
            Sfx.At("throw", by.at, 0.6f); last.dog?.Fetch(last);
        }

        void Update()
        {
            float dt = Time.deltaTime; age += dt;
            if (age > 45) { Destroy(gameObject); return; }
            if (!landed)
            {
                t += dt * 11 / Mathf.Max(4, (Place - from).magnitude); landed = t >= 1; float k = Mathf.Min(1, t);
                transform.position = Vector3.Lerp(from, Place, k) + Vector3.up * (2.2f * Mathf.Sin(k * Mathf.PI)); transform.rotation = Quaternion.Euler(0, 70, 0) * Quaternion.Euler(landed ? 0 : age * 700, 0, 0);
                if (landed) Sfx.At("wood", Place, 0.35f);
                return;
            }
            if (dog == null) return;
            if (!Held && age < 40 && Flat(dog.transform.position - transform.position) < 2)   // the dog keeps 0.9 m from every trunk, and the stick may lie behind one
            {
                Held = true; age = 0; transform.SetParent(dog.Mouth, false); transform.localPosition = new Vector3(0, 0.05f, 0.22f); transform.localRotation = Quaternion.Euler(0, 90, 0);
            }
            else if (Held && (Flat(dog.transform.position - by.at) < 3.3f || age > 30))
            {
                Held = false; transform.SetParent(Game.I.world.transform, true); var p = dog.transform.position + dog.transform.forward * 0.5f; p.y = Game.I.world.Seen(p.x, p.z) + 0.07f; transform.SetPositionAndRotation(p, Quaternion.Euler(0, dog.transform.eulerAngles.y + 90, 0));
                Sfx.At("bark", p, 0.6f); dog = null; age = 35;   // it lies there for a while
            }
        }

        static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }
    }
}
