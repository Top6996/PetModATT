using System;
using System.Globalization;
using System.Threading.Tasks;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PetModATT.Client
{
    // A little home for the pets. Every server remembers its own place, only on this headset.
    internal sealed class House
    {
        private static Mesh mesh;
        private static Material paint;
        private static Task<(PetData, PetPicture)> files;

        public static void Preload() => files ??= Task.Run(() => (PetData.Load("house-kit.pet"), PetPicture.Load("house-kit.tex")));

        private readonly GameObject root;
        private readonly Light lamp;
        private readonly Transform[] smoke = new Transform[5];
        private readonly Transform glow;
        private readonly Pet[] residents = new Pet[2];
        private readonly bool mine;
        private float nextLook, flicker;

        public Vector3 Place { get; }
        public float Angle { get; }

        public House(Vector3 place, float angle, bool own)
        {
            Place = place;
            Angle = angle;
            mine = own;
            root = new GameObject("Pet house");
            Object.DontDestroyOnLoad(root);
            root.transform.position = place;
            root.transform.rotation = Quaternion.Euler(0, angle, 0);
            if (!mesh)
            {
                Preload();
                var (data, picture) = files.GetAwaiter().GetResult();
                mesh = PetBody.BuildMesh("House", data.Vertices, data.Normals, data.Uv, data.Triangles);
                paint = PetBody.Coat(picture);
            }
            Piece("Walls", mesh, paint, Vector3.zero, Vector3.one);
            var shade = PetBody.Shadow(root.transform, 2.7f, 2.7f);
            if (shade) shade.transform.localPosition = new Vector3(0, .008f, .1f);
            glow = Piece("Lamp glow", PetBody.Quad(), Effects.Glow("soft", new Color(1f, .8f, .4f, .9f)), new Vector3(.80f, .895f, .98f), Vector3.one * .4f);
            for (int i = 0; i < smoke.Length; i++) smoke[i] = Piece("Smoke", PetBody.Quad(), Effects.Glow("smoke", new Color(.92f, .92f, .95f, .5f)), Vector3.zero, Vector3.zero);
            var bulb = new GameObject("Lamp");
            bulb.transform.SetParent(root.transform, false);
            bulb.transform.localPosition = new Vector3(.80f, .9f, 1.05f);
            lamp = bulb.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, .80f, .48f);
            lamp.range = 4.5f;
            lamp.shadows = LightShadows.None;
        }

        private Transform Piece(string name, Mesh shape, Material coat, Vector3 at, Vector3 size)
        {
            var piece = new GameObject(name) { layer = 2 };
            piece.transform.SetParent(root.transform, false);
            piece.transform.localPosition = at;
            piece.transform.localScale = size;
            piece.AddComponent<MeshFilter>().sharedMesh = shape;
            PetBody.Dress(piece.AddComponent<MeshRenderer>(), coat);
            return piece.transform;
        }

        private Vector3 At(float x, float y, float z) => root.transform.TransformPoint(new Vector3(x, y, z));

        // The bed inside, and the porch.
        public Vector3 Bed => At(0, .16f, -.12f);
        public Vector3 Porch => At(.60f, .01f, 1.5f);
        public Quaternion Facing => root.transform.rotation;

        public void Tick(Pet out_, Func<int, Pet> make)
        {
            var player = QuestGame.Current;
            if (!root || !player || !QuestGame.Head(player)) return;
            float now = Time.time, distance = (QuestGame.Feet(player) - Place).magnitude;
            bool near = distance < 45;
            if (root.activeSelf != near) root.SetActive(near);
            if (near)
            {
                var view = QuestGame.Head(player).rotation;
                flicker = Mathf.Lerp(flicker, UnityEngine.Random.Range(.85f, 1.1f), Time.deltaTime * 6);
                float power = QuestGame.IsNight ? 1.7f : .25f;
                lamp.intensity = power * flicker;
                glow.rotation = view;
                glow.localScale = Vector3.one * (QuestGame.IsNight ? .75f : .28f) * flicker;
                for (int i = 0; i < smoke.Length; i++)
                {
                    float life = (now * .16f + i / (float)smoke.Length) % 1;
                    smoke[i].position = At(-.50f + .10f * Mathf.Sin(now * .7f + i), 1.86f + life * .95f, -.35f) + Vector3.right * life * .25f;
                    smoke[i].rotation = view * Quaternion.Euler(0, 0, i * 70 + now * 12);
                    smoke[i].localScale = Vector3.one * ((.16f + .42f * life) * Mathf.Sin(Mathf.Sqrt(life) * Mathf.PI));
                }
            }
            if (!mine) return;
            if (now >= nextLook)
            {
                nextLook = now + 1.5f;
                // Two pets that are not with the player stay at home. They exist only while someone can see them.
                for (int i = 0; i < residents.Length; i++)
                {
                    bool wanted = distance < 22;
                    if (residents[i] != null && (!wanted || !residents[i].Exists || out_ != null && residents[i].Kind == out_.Kind))
                    {
                        residents[i].Destroy();
                        residents[i] = null;
                    }
                    if (residents[i] != null || !wanted) continue;
                    int kind = Choose(out_, i);
                    var pet = residents[i] = make(kind);
                    pet.Remote = true;
                    pet.Show(player);
                    pet.Dress(1 + (kind * 7919 + DateTime.Now.DayOfYear * 31) % 99991);
                    pet.Rest(i == 0 ? Bed : Porch, Facing, i == 0);
                    // One new pet per look is enough work.
                    break;
                }
            }
            for (int i = 0; i < residents.Length; i++)
            {
                if (residents[i] == null || residents[i].Tick()) continue;
                // The player respawned. They come back at the next look.
                residents[i].Destroy();
                residents[i] = null;
            }
        }

        private int Choose(Pet out_, int place)
        {
            // Favourites first: the pets with the strongest friendship live here.
            int best = -1;
            float most = -1;
            for (int k = 0; k < PetKind.All.Length; k++)
            {
                if (out_ != null && out_.Kind == k || residents[1 - place] != null && residents[1 - place].Kind == k) continue;
                float bond = Memory.Of(PetKind.All[k].File)["bond"] + (k == (DateTime.Now.DayOfYear + place) % PetKind.All.Length ? 25 : 0);
                if (bond <= most) continue;
                most = bond;
                best = k;
            }
            return best;
        }

        public void Destroy()
        {
            for (int i = 0; i < residents.Length; i++)
            {
                residents[i]?.Destroy();
                residents[i] = null;
            }
            if (root) Object.Destroy(root);
        }

        // ---- remembered places
        public string Write() => FormattableString.Invariant($"{Place.x:F2}|{Place.y:F2}|{Place.z:F2}|{Angle:F0}");

        public static bool TryRead(string text, out Vector3 place, out float angle)
        {
            place = default;
            angle = 0;
            var p = text?.Split('|');
            if (p == null || p.Length != 4) return false;
            var n = new float[4];
            for (int i = 0; i < 4; i++)
                if (!float.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out n[i]) || !(Math.Abs(n[i]) < 100000)) return false;
            place = new Vector3(n[0], n[1], n[2]);
            angle = n[3];
            return true;
        }
    }
}
