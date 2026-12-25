using System;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PetModATT.Client
{
    // Glowing prints from one small reused pool. They fade in a few seconds, so they can never pile up.
    internal static class Footprints
    {
        private const int Count = 72, Steps = 8;
        private const float Life = 8, FadeAfter = 2.5f;

        private struct Print
        {
            public Transform Place;
            public Renderer Renderer;
            public float Born;
            public int Kind, Level;
            public bool Used;
        }

        private static readonly Print[] Prints = new Print[Count];
        private static readonly Material[,] Paints = new Material[8, Steps];
        private static GameObject root;
        private static int next, alive;
        private static bool failed;

        // Distance outside a rounded shape, in picture units from -1 to 1.
        private static float Oval(float x, float y, float cx, float cy, float rx, float ry)
        {
            float dx = (x - cx) / rx, dy = (y - cy) / ry;
            return (Mathf.Sqrt(dx * dx + dy * dy) - 1) * Mathf.Min(rx, ry);
        }

        private static float Shape(int kind, float x, float y)
        {
            float a = Mathf.Abs(x);
            switch (kind)
            {
                case 0: // round cat paw
                    return Mathf.Min(Oval(a, y, .0f, -.28f, .42f, .34f), Mathf.Min(Oval(a, y, .22f, .42f, .17f, .23f), Oval(a, y, .62f, .10f, .16f, .22f)));
                case 1: // narrow fox paw with claws and a flame
                    return Mathf.Min(Mathf.Min(Oval(a, y, 0, -.32f, .30f, .26f), Oval(a, y, .17f, .22f, .13f, .24f)),
                        Mathf.Min(Oval(a, y, .44f, -.02f, .12f, .22f), Mathf.Min(Oval(a, y, .17f, .62f, .035f, .12f), Oval(a, y, 0, .80f, .06f, .16f))));
                case 2: // bunny: long hind foot with a heart
                    return Mathf.Min(Oval(a, y, 0, -.15f, .30f, .55f), Mathf.Min(Oval(a, y, .17f, .56f, .14f, .16f), Oval(a, y, 0, .66f, .13f, .16f)));
                case 3: // dress shoe: sole and separate heel
                    return y < -.38f ? Mathf.Max(Oval(a, y, 0, -.62f, .30f, .30f), y + .42f) : Mathf.Max(Oval(a, y, 0, .22f, .36f, .66f), -y - .28f);
                case 5: // a falling star
                    float point = Mathf.Atan2(x, y);
                    return Mathf.Sqrt(x * x + y * y) - (.42f + .30f * Mathf.Pow(Mathf.Max(0, Mathf.Cos(5 * point)), 2));
                default: // sneaker with grip lines
                    float sole = Mathf.Min(Oval(a, y, 0, .36f, .40f, .50f), Oval(a, y, 0, -.50f, .32f, .38f));
                    return Mathf.Max(sole, .035f - Mathf.Abs(Mathf.Repeat(y + .1f, .24f) - .12f));
            }
        }

        private static void Build()
        {
            var shader = Shader.Find("Sprites/Default");
            if (!shader) throw new InvalidOperationException("The see-through shader is missing.");
            root = new GameObject("Pet footprints");
            Object.DontDestroyOnLoad(root);
            for (int kind = 0; kind < PetKind.All.Length; kind++)
            {
                const int size = 64;
                var picture = PetBody.Keep(new Texture2D(size, size, TextureFormat.RGBA32, false));
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float d = Shape(kind, (x + .5f) / size * 2 - 1, (y + .5f) / size * 2 - 1);
                        // Solid print with a soft glow around it.
                        float strength = Mathf.Max(Mathf.Clamp01(.5f - d * 16), .38f * Mathf.Clamp01(1 - d * 5));
                        picture.SetPixel(x, y, new Color(1, 1, 1, x == 0 || y == 0 || x == size - 1 || y == size - 1 ? 0 : strength));
                    }
                picture.wrapMode = TextureWrapMode.Clamp;
                picture.Apply();
                for (int level = 0; level < Steps; level++)
                {
                    var color = PetKind.All[kind].Trail;
                    color.a = (level + 1f) / Steps;
                    var paint = PetBody.Keep(new Material(shader) { color = color });
                    paint.mainTexture = picture;
                    Paints[kind, level] = paint;
                }
            }
            var mesh = PetBody.Tile();
            for (int i = 0; i < Count; i++)
            {
                var print = new GameObject("Print") { layer = 2 };
                print.transform.SetParent(root.transform, false);
                print.AddComponent<MeshFilter>().sharedMesh = mesh;
                Prints[i].Renderer = print.AddComponent<MeshRenderer>();
                PetBody.Dress(Prints[i].Renderer, Paints[0, 0]);
                Prints[i].Place = print.transform;
                print.SetActive(false);
            }
        }

        public static void Add(int kind, Vector3 position, Quaternion heading, float size)
        {
            if (failed) return;
            try
            {
                if (!root) Build();
                ref var print = ref Prints[next];
                next = (next + 1) % Count;
                if (!print.Used) alive++;
                print.Used = true;
                print.Born = Time.time;
                print.Kind = kind;
                print.Level = -1;
                print.Place.position = position + Vector3.up * .014f;
                print.Place.rotation = heading;
                print.Place.localScale = new Vector3(size, 1, size);
                print.Place.gameObject.SetActive(true);
            }
            catch (Exception error)
            {
                failed = true;
                MelonLogger.Warning("Pet Mod ATT | Footprints unavailable: " + error.GetBaseException().Message);
            }
        }

        public static void Tick()
        {
            if (alive == 0) return;
            for (int i = 0; i < Count; i++)
            {
                ref var print = ref Prints[i];
                if (!print.Used) continue;
                float age = Time.time - print.Born;
                if (age > Life || !print.Place)
                {
                    print.Used = false;
                    alive--;
                    if (print.Place) print.Place.gameObject.SetActive(false);
                    continue;
                }
                int level = Mathf.Clamp((int)(Steps * (1 - (age - FadeAfter) / (Life - FadeAfter))), 0, Steps - 1);
                if (level == print.Level) continue;
                print.Level = level;
                print.Renderer.sharedMaterial = Paints[print.Kind, level];
            }
        }

        public static int Alive => alive;
    }
}
