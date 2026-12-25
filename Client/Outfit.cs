using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PetModATT.Client
{
    // Where hats, glasses, neckwear and capes sit on one kind of pet, in the pet's own model space.
    internal sealed class Fit
    {
        public string NeckBone, BackBone;
        public Vector3 Hat, Eyes, Neck, Back;       // position
        public float HatSize, EyeSize, NeckSize, BackSize;
        public float HatTilt, NeckTilt, BackTilt;
        public string Never = "";                   // pieces that do not suit this head
        public string RearBone = "hips";            // where a tail grows
        public Vector3 Rear = new(0, .225f, -.095f);
        public float RearSize = .21f, WingSize = .42f, WingGap = .045f;

        public static readonly Fit[] All =
        {
            new() { NeckBone = "body", BackBone = "body", Hat = new(0, .402f, .150f), HatSize = .098f, HatTilt = -8, Eyes = new(0, .312f, .318f), EyeSize = .112f, Neck = new(0, .262f, .165f), NeckSize = .098f, NeckTilt = 42, Back = new(0, .285f, .07f), BackSize = .24f, BackTilt = 58, RearBone = "body", Rear = new(0, .235f, -.185f), RearSize = .19f, WingSize = .44f, WingGap = .05f },
            new() { NeckBone = "neck", BackBone = "chest", Hat = new(0, 1.468f, .655f), HatSize = .152f, HatTilt = -6, Eyes = new(0, 1.352f, .905f), EyeSize = .205f, Neck = new(0, 1.02f, .475f), NeckSize = .215f, NeckTilt = 34, Back = new(0, 1.05f, .22f), BackSize = .62f, BackTilt = 62, Never = "chain bell", Rear = new(0, .90f, -.70f), RearSize = .46f, WingSize = 1.25f, WingGap = .13f },
            new() { NeckBone = "chest", BackBone = "chest", Hat = new(0, .628f, -.004f), HatSize = .152f, HatTilt = -4, Eyes = new(0, .500f, .146f), EyeSize = .116f, Neck = new(0, .372f, .006f), NeckSize = .094f, NeckTilt = 6, Back = new(0, .372f, -.052f), BackSize = .285f, BackTilt = 4 },
            new() { NeckBone = "chest", BackBone = "chest", Hat = new(0, .664f, .040f), HatSize = .176f, HatTilt = 3, Eyes = new(0, .500f, .146f), EyeSize = .116f, Neck = new(0, .378f, .006f), NeckSize = .084f, NeckTilt = 6, Back = new(0, .378f, -.046f), BackSize = .285f, BackTilt = 4 },
            new() { NeckBone = "chest", BackBone = "chest", Hat = new(0, .652f, -.004f), HatSize = .158f, HatTilt = -4, Eyes = new(0, .500f, .146f), EyeSize = .116f, Neck = new(0, .372f, .006f), NeckSize = .094f, NeckTilt = 6, Back = new(0, .372f, -.052f), BackSize = .285f, BackTilt = 4, Never = "patch" },
            new() { NeckBone = "neck", BackBone = "body", Hat = new(0, .402f, .152f), HatSize = .072f, HatTilt = -6, Eyes = new(0, .354f, .252f), EyeSize = .116f, Neck = new(0, .272f, .108f), NeckSize = .064f, NeckTilt = 28, Back = new(0, .262f, .055f), BackSize = .19f, BackTilt = 66, Never = "pack", RearBone = "body", Rear = new(0, .205f, -.12f), RearSize = .19f }
        };
    }

    // A random outfit from one number, so friends see exactly the same clothes.
    internal sealed class Outfit
    {
        private static readonly string[] Hats = { "santa", "crown", "wizard", "tophat", "cowboy", "party", "flowers", "beanie", "pirate", "halo" };
        private static readonly string[] Glasses = { "shades", "round", "hearts", "starry", "patch" };
        private static readonly string[] Necks = { "scarf", "bowtie", "bandana", "chain", "bell" };
        private static readonly string[] Backs = { "cape", "cape", "pack" };
        // These are painted in grey and white, so each colour gives a new look.
        private const string Dyed = "beanie scarf bowtie bandana cape pack";
        private static readonly Color[] Dyes =
        {
            new(.92f, .20f, .24f), new(.20f, .45f, .95f), new(.18f, .72f, .38f), new(1f, .72f, .16f), new(.62f, .30f, .90f),
            new(1f, .47f, .72f), new(.14f, .75f, .80f), new(.98f, .48f, .16f), new(.22f, .22f, .28f), new(.96f, .95f, .92f)
        };
        private static readonly Dictionary<string, Material> Paints = new();
        private static readonly Dictionary<string, Mesh> Shapes = new();
        public static readonly string[] Pieces = { "santa", "crown", "wizard", "tophat", "cowboy", "party", "flowers", "beanie", "pirate", "halo",
            "shades", "round", "hearts", "starry", "patch", "scarf", "bowtie", "bandana", "chain", "bell", "cape", "pack" };

        // Unpacked on another thread while the game loads, so dressing up does not cause a hitch.
        private static readonly Dictionary<string, Task<(PetData, PetPicture)>> Wardrobe = new();

        public static void Preload()
        {
            foreach (string piece in Pieces) Unpacked(piece + "-wear");
            foreach (string piece in Fusion.Parts) Unpacked(piece + "-kit");
        }

        private static Task<(PetData, PetPicture)> Unpacked(string piece)
        {
            if (!Wardrobe.TryGetValue(piece, out var work)) Wardrobe[piece] = work = Task.Run(() => (PetData.Load(piece + ".pet"), PetPicture.Load(piece + ".tex")));
            return work;
        }

        private readonly List<GameObject> worn = new();
        private Transform cape;
        private Quaternion capeRest;
        private float sway;

        public int Seed { get; private set; }
        public int Count => worn.Count;

        // The same number always gives the same choices, on every headset.
        private sealed class Dice
        {
            private uint state;
            public Dice(int seed) => state = (uint)seed * 2654435761u + 12345u;
            public float Next()
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                return (state & 0xffffff) / 16777216f;
            }
            public string Pick(string[] from) => from[(int)(Next() * from.Length)];
        }

        public static List<(string Piece, int Dye)> Choose(int seed, Fit fit, string blocked = "")
        {
            var list = new List<(string, int)>();
            if (seed <= 0) return list;
            var dice = new Dice(seed);
            for (int i = 0; i < 4; i++) dice.Next();
            // One main colour keeps an outfit together. Sometimes a second one joins in.
            int main = (int)(dice.Next() * Dyes.Length), second = dice.Next() < .3f ? (int)(dice.Next() * Dyes.Length) : main;
            void Add(string[] from, float chance, int dye)
            {
                bool wear = dice.Next() < chance;
                string piece = dice.Pick(from);
                if (wear && !(" " + fit.Never + " ").Contains(" " + piece + " ")) list.Add((piece, dye));
            }
            Add(Hats, .82f, main);
            Add(Glasses, .42f, main);
            Add(Necks, .62f, second);
            Add(Backs, .38f, main);
            // Fused features already fill some places.
            if (blocked.Length > 0) list.RemoveAll(x => blocked.Contains(Array.IndexOf(Hats, x.Item1) >= 0 ? "hat" : Array.IndexOf(Glasses, x.Item1) >= 0 ? "glasses" : Array.IndexOf(Necks, x.Item1) >= 0 ? "neck" : "back"));
            // Never naked.
            else if (list.Count == 0) list.Add((dice.Pick(Hats), main));
            return list;
        }

        public void Wear(int seed, Fit fit, PetData data, PetBody model, string blocked = "")
        {
            TakeOff();
            Seed = seed;
            foreach (var (piece, dye) in Choose(seed, fit, blocked))
                try { Put(piece, dye, fit, data, model); }
                catch (Exception error) { MelonLogger.Warning($"Pet Mod ATT | Could not put on {piece}: " + error.GetBaseException().Message); }
        }

        private void Put(string piece, int dye, Fit fit, PetData data, PetBody model)
        {
            bool hat = Array.IndexOf(Hats, piece) >= 0, glasses = Array.IndexOf(Glasses, piece) >= 0, neck = Array.IndexOf(Necks, piece) >= 0;
            string bone = hat || glasses ? "head" : neck ? fit.NeckBone : fit.BackBone;
            var place = hat ? fit.Hat : glasses ? fit.Eyes : neck ? fit.Neck : fit.Back;
            float size = hat ? fit.HatSize : glasses ? fit.EyeSize : neck ? fit.NeckSize : fit.BackSize;
            float tilt = hat ? fit.HatTilt : glasses ? 0 : neck ? fit.NeckTilt : fit.BackTilt;

            bool dyed = Dyed.Contains(piece);
            var item = Attach(model, data, piece + "-wear", bone, place, size, tilt, dyed ? Dyes[dye] : Color.white);
            worn.Add(item.gameObject);
            if (piece != "cape") return;
            cape = item;
            capeRest = item.localRotation;
        }

        // Puts a finished model on a bone, given as a place on the model as it was built.
        public static Transform Attach(PetBody model, PetData data, string piece, string bone, Vector3 place, float size, float tilt, Color tint)
        {
            if (!Shapes.TryGetValue(piece, out var mesh) || !mesh)
            {
                var shape = Unpacked(piece).GetAwaiter().GetResult().Item1;
                Shapes[piece] = mesh = PetBody.BuildMesh(piece, shape.Vertices, shape.Normals, shape.Uv, shape.Triangles);
            }
            string key = piece + tint;
            if (!Paints.TryGetValue(key, out var paint) || !paint) Paints[key] = paint = PetBody.Coat(Unpacked(piece).GetAwaiter().GetResult().Item2, tint);

            // The pose the model was built in tells where this point is, seen from the bone.
            var m = data.BindPoses;
            int b = Array.IndexOf(data.Bones, bone) * 16;
            Vector3 At(Vector3 p) => new(m[b] * p.x + m[b + 4] * p.y + m[b + 8] * p.z + m[b + 12], m[b + 1] * p.x + m[b + 5] * p.y + m[b + 9] * p.z + m[b + 13], m[b + 2] * p.x + m[b + 6] * p.y + m[b + 10] * p.z + m[b + 14]);
            var origin = At(place);
            var item = new GameObject("Wears " + piece) { layer = 2 };
            item.transform.SetParent(model.Bone(bone), false);
            item.transform.localPosition = origin;
            item.transform.localRotation = Quaternion.LookRotation(At(place + Vector3.forward) - origin, At(place + Vector3.up) - origin) * Quaternion.Euler(tilt, 0, 0);
            item.transform.localScale = Vector3.one * size;
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            PetBody.Dress(item.AddComponent<MeshRenderer>(), paint);
            return item.transform;
        }

        // Capes lift with speed and flutter a little.
        public void Tick(float speed, float dt)
        {
            if (!cape) return;
            sway += (Mathf.Clamp(speed * 9, 0, 34) - sway) * Mathf.Clamp01(dt * 4);
            float flutter = Mathf.Sin(Time.time * (3 + speed * 2)) * (1.5f + speed);
            cape.localRotation = capeRest * Quaternion.Euler(sway + flutter, 0, Mathf.Sin(Time.time * 2.3f) * 1.5f);
        }

        public void TakeOff()
        {
            foreach (var item in worn)
                if (item) Object.Destroy(item);
            worn.Clear();
            cape = null;
        }
    }
}
