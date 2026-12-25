using UnityEngine;
using Object = UnityEngine.Object;

namespace PetModATT.Client
{
    // Each pet's own show: solid shapes, soft glowing sprites, a magic circle on the ground and light.
    // Everything is made once and only moves while a show is on.
    internal sealed class Effects
    {
        public enum Show { Stars, Foxfire, Hearts, Wall, Storm, Galaxy }

        private const int Count = 50, TrailCount = 16;
        private readonly Transform root, circle, disc;
        private readonly Transform[] pieces = new Transform[Count], trail = new Transform[TrailCount];
        private readonly Vector4[] seeds = new Vector4[Count];
        private readonly bool[] flat = new bool[Count];
        private readonly float[] trailBorn = new float[TrailCount], trailSize = new float[TrailCount];
        private readonly GameObject trailRoot;
        private readonly Show show;
        private readonly Color main;
        private float started, seconds, nextTrail, alertAt = -9;
        private int trailNext;
        private bool trailOn;

        public bool Playing { get; private set; }
        // Extra light on the surroundings, 0 to about 3.
        public float Light { get; private set; }

        private static readonly Mesh[] Shapes = new Mesh[6];
        private static readonly Material[] Solids = new Material[14];
        private static readonly System.Collections.Generic.Dictionary<string, Material> Glows = new();
        private static readonly System.Collections.Generic.Dictionary<string, Texture2D> Pictures = new();

        private static Mesh Shape(int index)
        {
            if (Shapes[index]) return Shapes[index];
            if (index == 0) return Shapes[0] = PetBody.Sphere();
            if (index == 5) return Shapes[5] = PetBody.Box();
            var data = PetData.Load(new[] { "", "star", "flame", "heart", "bolt" }[index] + "-fx.pet");
            return Shapes[index] = PetBody.BuildMesh("Effect", data.Vertices, data.Normals, data.Uv, data.Triangles);
        }

        private static Material Solid(int index)
        {
            if (Solids[index]) return Solids[index];
            return Solids[index] = index switch
            {
                0 => PetBody.Plain(new Color(1f, .78f, .18f), .8f),
                1 => PetBody.Plain(new Color(1f, .95f, .7f), 1),
                2 => PetBody.Plain(new Color(.2f, .75f, 1f), 1),
                3 => PetBody.Plain(new Color(.75f, .95f, 1f), 1),
                4 => PetBody.Plain(new Color(1f, .35f, .55f), .7f),
                5 => PetBody.Plain(new Color(.72f, .55f, 1f), .7f),
                6 => PetBody.Plain(new Color(.66f, .24f, .16f), .12f),
                7 => PetBody.Plain(new Color(.24f, .26f, .33f), .08f),
                8 => PetBody.Plain(new Color(.45f, 1f, .4f), 1),
                9 => PetBody.Plain(new Color(.55f, .30f, 1f), .5f),
                10 => PetBody.Plain(new Color(1f, .55f, .30f), .4f),
                _ => PetBody.Plain(new Color(.25f, .8f, .95f), .5f)
            };
        }

        // A soft see-through picture in one colour.
        public static Material Glow(string picture, Color color)
        {
            string key = picture + (int)(color.r * 20) + "," + (int)(color.g * 20) + "," + (int)(color.b * 20) + "," + (int)(color.a * 20);
            if (Glows.TryGetValue(key, out var paint) && paint) return paint;
            if (!Pictures.TryGetValue(picture, out var texture) || !texture) Pictures[picture] = texture = PetBody.Layer(PetPicture.Load(picture + "-glow.tex"));
            return Glows[key] = PetBody.Clear(texture, color);
        }

        private static Transform Make(string name, Transform parent, Mesh mesh, Material paint)
        {
            var piece = new GameObject(name) { layer = 2 };
            piece.transform.SetParent(parent, false);
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            PetBody.Dress(piece.AddComponent<MeshRenderer>(), paint);
            return piece.transform;
        }

        public Effects(Show kind, Transform body)
        {
            show = kind;
            main = kind switch
            {
                Show.Stars => new Color(1f, .78f, .25f), Show.Foxfire => new Color(.25f, .80f, 1f), Show.Hearts => new Color(1f, .45f, .70f),
                Show.Wall => new Color(1f, .30f, .28f), Show.Storm => new Color(.40f, 1f, .35f), _ => new Color(.68f, .40f, 1f)
            };
            root = new GameObject("Show").transform;
            root.SetParent(body, false);
            for (int i = 0; i < Count; i++)
            {
                (int shape, int solid, string glow, Color color) = Piece(i);
                flat[i] = glow != null;
                pieces[i] = glow == null ? Make("Piece", root, Shape(shape), Solid(solid)) : Make("Glow", root, PetBody.Quad(), Glow(glow, color));
            }
            var ring = main;
            ring.a = .85f;
            circle = Make("Circle", root, PetBody.Tile(), Glow("circle" + (int)kind, ring));
            disc = Make("Disc", root, PetBody.Tile(), Glow(kind == Show.Galaxy ? "swirl" : "ring", kind == Show.Galaxy ? new Color(.82f, .62f, 1f, .95f) : ring));
            root.gameObject.SetActive(false);

            trailRoot = new GameObject("Pet trail");
            Object.DontDestroyOnLoad(trailRoot);
            for (int i = 0; i < TrailCount; i++)
            {
                trail[i] = Make("Spark", trailRoot.transform, PetBody.Quad(), Glow(kind == Show.Hearts || i % 3 == 0 ? "soft" : "spark", Color.Lerp(main, Color.white, i % 2 * .5f)));
                trail[i].localScale = Vector3.zero;
            }
            trailRoot.SetActive(false);
        }

        // What each of the pieces is: a solid shape, or a glowing sprite.
        private (int, int, string, Color) Piece(int i)
        {
            Color white = Color.white, soft = main;
            soft.a = .55f;
            switch (show)
            {
                case Show.Stars: return i < 22 ? (1, i % 3 == 0 ? 1 : 0, null, white) : i < 38 ? (0, 0, "spark", i % 2 == 0 ? white : main) : i < 44 ? (0, 0, "streak", main) : (0, 0, "soft", soft);
                case Show.Foxfire: return i < 9 ? (2, 2, null, white) : i < 18 ? (2, 3, null, white) : i < 27 ? (0, 0, "soft", soft) : (0, 0, "spark", i % 2 == 0 ? white : main);
                case Show.Hearts: return i == 0 ? (3, 4, null, white) : i < 20 ? (3, i % 3 == 0 ? 5 : 4, null, white) : i < 34 ? (0, 0, "soft", i % 2 == 0 ? soft : new Color(.8f, .6f, 1f, .5f)) : (0, 0, "spark", white);
                case Show.Wall: return i < 28 ? (5, 6, null, white) : (0, 0, i % 3 == 0 ? "soft" : "spark", ((i - 28) / 8) switch { 0 => new Color(1f, .25f, .25f), 1 => white, _ => new Color(.35f, .55f, 1f) });
                case Show.Storm: return i < 9 ? (0, 7, null, white) : i < 16 ? (0, 0, "smoke", new Color(.30f, .33f, .42f, .85f)) : i < 23 ? (4, 8, null, white) : i < 30 ? (0, 0, "soft", soft) : (0, 0, "streak", new Color(.65f, .9f, 1f, .7f));
                default: return i < 3 ? (0, 9 + i, null, white) : i < 6 ? (0, 0, "ring", new Color(1f, .85f, .7f, .8f)) : i < 40 ? (0, 0, "spark", (i % 4) switch { 0 => new Color(1f, .5f, .9f), 1 => new Color(.45f, .85f, 1f), _ => white }) : i < 46 ? (0, 0, "streak", white) : (0, 0, "soft", soft);
            }
        }

        public void Play()
        {
            for (int i = 0; i < Count; i++) seeds[i] = new Vector4(Random.value, Random.value, Random.value, Random.value);
            started = Time.time;
            seconds = show == Show.Wall ? 8 : show == Show.Galaxy ? 7 : 6;
            Playing = true;
            Tick(Quaternion.identity);
            root.gameObject.SetActive(true);
        }

        public void Stop()
        {
            Playing = false;
            Light = 0;
            root.gameObject.SetActive(false);
            trailRoot.SetActive(false);
            trailOn = false;
        }

        public void Destroy()
        {
            if (trailRoot) Object.Destroy(trailRoot);
        }

        // Glowing dust left in the air behind a moving pet.
        public void Trail(Vector3 at, float speed, float size, Quaternion view)
        {
            float now = Time.time;
            if (speed > .4f && now >= nextTrail)
            {
                nextTrail = now + .07f;
                trailBorn[trailNext] = now;
                trailSize[trailNext] = size * Random.Range(.05f, .13f);
                trail[trailNext].position = at + Random.insideUnitSphere * .12f * size;
                trailNext = (trailNext + 1) % TrailCount;
                if (!trailOn) trailRoot.SetActive(trailOn = true);
            }
            if (!trailOn) return;
            bool any = false;
            for (int i = 0; i < TrailCount; i++)
            {
                float age = (now - trailBorn[i]) / 1.1f;
                if (age is < 0 or > 1)
                {
                    trail[i].localScale = Vector3.zero;
                    continue;
                }
                any = true;
                trail[i].rotation = view;
                trail[i].localScale = Vector3.one * (trailSize[i] * Mathf.Sin(Mathf.Sqrt(age) * Mathf.PI) * (1 + .4f * Mathf.Sin(now * 17 + i)));
            }
            if (!any) trailRoot.SetActive(trailOn = false);
        }

        // Guard alarm: a quick double flash of light.
        public void Alert() => alertAt = Time.time;

        private static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3 - 2 * t);
        }

        public void Tick(Quaternion view)
        {
            float sinceAlert = Time.time - alertAt;
            float alarm = sinceAlert is >= 0 and < 1.2f ? 2.6f * Mathf.Abs(Mathf.Sin(sinceAlert * 5.2f)) : 0;
            if (!Playing)
            {
                Light = alarm;
                return;
            }
            float t = Time.time - started;
            if (t > seconds)
            {
                Stop();
                return;
            }
            float fade = Mathf.Clamp01(Mathf.Min(t * 2.5f, (seconds - t) * 1.6f));
            // Sprites face the player. The view is given in world space.
            var facing = Quaternion.Inverse(root.rotation) * view;
            float grow = Smooth(t * 1.4f) * Smooth((seconds - t) * 1.5f);
            float reach = show == Show.Wall ? 1.5f : show == Show.Galaxy ? 1.7f : 1.35f;
            circle.localPosition = new Vector3(0, .02f + (show == Show.Galaxy ? 0 : 0), 0);
            circle.localRotation = Quaternion.Euler(0, t * 38, 0);
            circle.localScale = new Vector3(reach * grow, 1, reach * grow);
            float wave = t * .55f % 1;
            disc.localPosition = new Vector3(0, .03f, 0);
            disc.localRotation = Quaternion.identity;
            disc.localScale = new Vector3(1, 1, 1) * (reach * 1.5f * wave * (wave < .85f ? 1 : (1 - wave) / .15f)) * fade;
            Light = alarm + fade * (1.3f + .35f * Mathf.Sin(t * 9));

            for (int i = 0; i < Count; i++)
            {
                var s = seeds[i];
                Vector3 at = Vector3.zero, size = Vector3.zero;
                var turn = Quaternion.identity;
                switch (show)
                {
                    case Show.Stars: Stars(i, t, s, ref at, ref size, ref turn); break;
                    case Show.Foxfire: Foxfire(i, t, s, ref at, ref size, ref turn); break;
                    case Show.Hearts: Hearts(i, t, s, ref at, ref size, ref turn); break;
                    case Show.Wall: Wall(i, t, s, ref at, ref size, ref turn); break;
                    case Show.Storm: Storm(i, t, s, ref at, ref size, ref turn); break;
                    default: Galaxy(i, t, s, ref at, ref size, ref turn); break;
                }
                pieces[i].localPosition = at;
                pieces[i].localScale = size * (show == Show.Wall && i < 28 ? 1 : fade);
                pieces[i].localRotation = flat[i] ? facing * turn : turn;
            }
        }

        private static Vector3 Ring(float angle, float radius, float height) => new(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);

        // Stars rise in a spiral, gather overhead and burst like fireworks.
        private void Stars(int i, float t, Vector4 s, ref Vector3 at, ref Vector3 size, ref Quaternion turn)
        {
            const float Burst = 2.6f;
            if (i < 22)
            {
                float climb = Smooth((t - i * .05f) / 1.9f), angle = t * 3.2f + i * .857f;
                var orbit = Ring(angle, Mathf.Lerp(.55f, .10f, climb * climb), .06f + 1.05f * climb);
                if (t < Burst) at = orbit;
                else
                {
                    float f = t - Burst, a = s.x * 6.283f, up = s.y * 2 - .5f;
                    var way = new Vector3(Mathf.Cos(a), up, Mathf.Sin(a)).normalized * (.9f + s.z * .7f);
                    at = new Vector3(0, 1.1f, 0) + way * (1 - Mathf.Exp(-f * 2.4f)) * .85f + Vector3.down * (.42f * f * f * .6f);
                    at.y = Mathf.Max(at.y, .05f);
                }
                size = Vector3.one * (.055f + .05f * s.w) * (t < Burst ? climb > 0 ? 1 : 0 : Mathf.Clamp01(1.4f - (t - Burst) * .45f));
                turn = Quaternion.Euler(0, t * 240 + s.x * 360, 20 * Mathf.Sin(t * 5 + i));
            }
            else if (i < 38)
            {
                float life = (t * .9f + s.x) % 1;
                at = Ring(s.y * 6.283f, .2f + .5f * s.z, .1f + 1.25f * s.w);
                size = Vector3.one * (.20f * Mathf.Pow(Mathf.Sin(life * Mathf.PI), 6));
            }
            else if (i < 44)
            {
                float f = (t - Burst) * 1.5f, a = (i - 38) * 60 + s.x * 25;
                turn = Quaternion.Euler(0, 0, a);
                at = Quaternion.identity * new Vector3(0, 1.1f, 0);
                size = f is > 0 and < 1 ? new Vector3(1.3f * Smooth(f * 2), .30f * (1 - f), 1) : Vector3.zero;
            }
            else
            {
                at = new Vector3(0, t < Burst ? .2f + .9f * Smooth(t / 1.9f) : 1.1f, 0);
                float flash = Mathf.Max(0, 1 - Mathf.Abs(t - Burst) * 3);
                size = Vector3.one * (i == 44 ? .5f + 1.6f * flash : i == 45 ? .25f + .8f * flash : 0);
            }
        }

        // Nine flames circle the fox, one for every tail, then join into a pillar of blue fire.
        private void Foxfire(int i, float t, Vector4 s, ref Vector3 at, ref Vector3 size, ref Quaternion turn)
        {
            if (i < 27)
            {
                int flame = i % 9;
                float join = Smooth((t - 3.1f) / .8f), leave = Smooth((t - 4.7f) / .9f), born = Smooth((t - flame * .13f) * 3);
                float angle = flame * .698f + t * Mathf.Lerp(1.5f, 7, join);
                at = Ring(angle, Mathf.Lerp(.62f, .20f, join), Mathf.Lerp(.42f + .10f * Mathf.Sin(t * 2.4f + flame), .20f + flame * .15f, join) + leave * 1.2f);
                float flicker = 1 + .16f * Mathf.Sin(t * 17 + flame * 3), big = born * (1 - leave);
                if (i < 9) size = new Vector3(.15f, .24f * flicker, .15f) * big;
                else if (i < 18)
                {
                    size = new Vector3(.08f, .13f * flicker, .08f) * big;
                    at.y -= .02f;
                }
                else size = Vector3.one * (.52f * flicker * big);
                turn = i < 18 ? Quaternion.Euler(8 * Mathf.Sin(t * 5 + flame), -angle * Mathf.Rad2Deg, 0) : Quaternion.identity;
                return;
            }
            float life = (t * (.45f + .3f * s.w) + s.x) % 1;
            at = Ring(s.y * 6.283f + t * 1.4f, .15f + .55f * s.z, .05f + 1.5f * life);
            size = Vector3.one * (.13f * Mathf.Sin(life * Mathf.PI) * (1 + .5f * Mathf.Sin(t * 21 + i)));
        }

        // A whirl of hearts under one big beating heart.
        private void Hearts(int i, float t, Vector4 s, ref Vector3 at, ref Vector3 size, ref Quaternion turn)
        {
            if (i == 0)
            {
                float beat = 1 + .16f * Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * 7)), 3);
                at = new Vector3(0, 1.12f + .03f * Mathf.Sin(t * 2), 0);
                size = Vector3.one * (.30f * beat * Smooth((t - .6f) * 2));
                turn = Quaternion.Euler(0, 26 * Mathf.Sin(t * 1.5f), 0);
            }
            else if (i < 20)
            {
                float climb = (t * .30f + i / 19f) % 1, angle = t * 2.2f + i * 1.984f;
                at = Ring(angle, .30f + .36f * climb, .06f + 1.25f * climb);
                size = Vector3.one * ((.06f + .05f * s.w) * Mathf.Sin(climb * Mathf.PI) * (1 + .18f * Mathf.Sin(t * 8 + i)));
                turn = Quaternion.Euler(0, -angle * Mathf.Rad2Deg + 90, 12 * Mathf.Sin(t * 3 + i));
            }
            else if (i < 34)
            {
                float life = (t * .28f + s.x) % 1;
                at = Ring(s.y * 6.283f + life * 2, .25f + .5f * s.z, 1.5f * (1 - life) + .05f);
                size = Vector3.one * ((.14f + .22f * s.w) * Mathf.Sin(life * Mathf.PI));
            }
            else
            {
                float life = (t * .8f + s.x) % 1;
                at = Ring(s.y * 6.283f, .15f + .6f * s.z, .1f + 1.3f * s.w);
                size = Vector3.one * (.16f * Mathf.Pow(Mathf.Sin(life * Mathf.PI), 6));
            }
        }

        // The wall goes up brick by brick, with red, white and blue fireworks above it.
        private void Wall(int i, float t, Vector4 s, ref Vector3 at, ref Vector3 size, ref Quaternion turn)
        {
            if (i < 28)
            {
                int row = i / 7, column = i % 7;
                var place = new Vector3((column - 3 + (row % 2) * .5f - .25f) * .165f, .045f + row * .092f, -.42f);
                float land = Mathf.Clamp01((t - i * .085f) / .35f), fall = Mathf.Clamp01((t - 7.1f - s.x * .3f) / .6f);
                land = 1 - (1 - land) * (1 - land);
                at = place + new Vector3((s.x - .5f) * 1.2f, 1.1f, .5f * s.y) * (1 - land);
                size = new Vector3(.155f, .084f, .08f) * (land > 0 ? 1 - fall : 0);
                turn = Quaternion.Euler(0, (1 - land) * 260 * (s.z - .5f), (1 - land) * 300 * (s.w - .5f));
                return;
            }
            int shot = Mathf.Min((i - 28) / 8, 2);
            float when = (t - 2.9f - shot * .75f) % 2.6f, f = when - .4f;
            if (t < 2.9f + shot * .75f || when < 0) return;
            var center = new Vector3((shot - 1) * .55f, 1.05f + .18f * (shot % 2), -.42f);
            if (f < 0)
            {
                // The rocket goes up.
                at = new Vector3(center.x, Mathf.Lerp(.35f, center.y, when / .4f), center.z);
                size = Vector3.one * ((i - 28) % 8 == 0 ? .16f : 0);
                return;
            }
            float a = s.x * 6.283f + i;
            var way = new Vector3(Mathf.Cos(a), s.y * 2 - .8f, Mathf.Sin(a) * .7f).normalized;
            at = center + way * (.52f * (1 - Mathf.Exp(-f * 4))) + Vector3.down * (.35f * f * f);
            size = Vector3.one * (.24f * Mathf.Clamp01(1 - f / 1.3f) * (1 + .5f * Mathf.Sin(t * 26 + i)));
        }

        // A dark cloud, rain and green lightning that lights up the ground.
        private void Storm(int i, float t, Vector4 s, ref Vector3 at, ref Vector3 size, ref Quaternion turn)
        {
            float gather = Smooth(t * 1.3f);
            if (i < 9)
            {
                float angle = i * .785f;
                at = i == 8 ? new Vector3(0, 1.16f, 0) : Ring(angle, .21f * gather, 1.09f + .03f * Mathf.Sin(t * 2 + i));
                size = Vector3.one * ((i == 8 ? .30f : .18f + .06f * s.x) * gather);
            }
            else if (i < 16)
            {
                at = Ring(i * .9f + t * .35f, .26f, 1.12f + .05f * Mathf.Sin(t + i));
                size = Vector3.one * ((.42f + .16f * s.x) * gather);
                turn = Quaternion.Euler(0, 0, t * 14 + i * 50);
            }
            else if (i < 30)
            {
                // Seven bolts. Each one strikes, stays for a blink, and hits a new place next time.
                int bolt = (i - 16) % 7;
                float beat = t * 1.25f + bolt * .37f, part = beat % 1;
                float around = (Mathf.Floor(beat) * 2.399f + bolt) * 1.7f;
                var foot = Ring(around, .22f + .28f * ((bolt * 7 % 5) / 5f), 0);
                bool lit = t > .9f && part < .22f && (part < .09f || part > .13f);
                if (i < 23)
                {
                    at = foot + Vector3.up * .55f;
                    size = lit ? new Vector3(.26f, 1.05f, .16f) : Vector3.zero;
                    turn = Quaternion.Euler(0, around * 57, 0);
                }
                else
                {
                    at = foot + Vector3.up * .06f;
                    size = lit ? Vector3.one * .75f : Vector3.zero;
                }
                if (lit) Light = Mathf.Max(Light, 3.2f);
            }
            else
            {
                float life = (t * 1.9f + s.x) % 1;
                at = Ring(s.y * 6.283f, .30f * Mathf.Sqrt(s.z), Mathf.Lerp(1.05f, .03f, life));
                size = new Vector3(.16f, .05f, 1) * gather;
                turn = Quaternion.Euler(0, 0, 90);
            }
        }

        // A small spiral galaxy turns around the dragon, with planets and shooting stars, and ends in a supernova.
        private void Galaxy(int i, float t, Vector4 s, ref Vector3 at, ref Vector3 size, ref Quaternion turn)
        {
            const float Nova = 5.4f;
            float open = Smooth(t / 1.4f), shrink = 1 - Smooth((t - Nova + .5f) / .5f);
            var tilt = Quaternion.Euler(16, 0, 9);
            var middle = new Vector3(0, .34f, 0);
            if (i == 0)
            {
                disc.localPosition = middle;
                disc.localRotation = tilt * Quaternion.Euler(0, -t * 55, 0);
                disc.localScale = Vector3.one * (2.3f * open * shrink);
            }
            if (i < 6)
            {
                int planet = i % 3;
                float angle = t * (1.5f - planet * .35f) + planet * 2.1f;
                at = middle + tilt * Ring(angle, (.55f + planet * .24f) * open, .05f);
                size = Vector3.one * ((i < 3 ? .10f + planet * .025f : planet == 1 ? .34f : 0) * open * shrink);
                if (i >= 3) turn = Quaternion.Euler(68, 0, 20);
            }
            else if (i < 40)
            {
                // Stars on the two arms. Those far out turn more slowly, like the real thing.
                float far = .16f + .95f * ((i - 6) / 34f), arm = i % 2 * Mathf.PI, angle = arm - far * 3.6f + t * (1.1f + .35f / far);
                at = middle + tilt * Ring(angle, far * open, .07f * (s.x - .5f));
                if (t > Nova) at = middle + (at - middle).normalized * (1.7f * Smooth((t - Nova) / .9f));
                size = Vector3.one * ((.08f + .11f * s.y) * open * (.65f + .35f * Mathf.Sin(t * (5 + 6 * s.z) + i)));
            }
            else if (i < 46)
            {
                float life = (t * .8f + s.x) % 1;
                float a = s.y * 360;
                turn = Quaternion.Euler(0, 0, a);
                at = new Vector3(0, .8f, 0) + new Vector3((s.z - .5f) * 1.5f, (s.w - .3f) * 1.1f, 0) + Quaternion.Euler(0, 0, a) * Vector3.right * (life * .9f - .45f);
                size = life < .35f ? new Vector3(.55f, .10f, 1) * Mathf.Sin(life / .35f * Mathf.PI) : Vector3.zero;
            }
            else if (i < 48)
            {
                float flash = Mathf.Clamp01(1 - Mathf.Abs(t - Nova - .1f) * 2.2f);
                at = middle;
                size = Vector3.one * (i == 46 ? .65f * open * shrink + 3 * flash : 1.4f * flash);
                if (flash > 0) Light = Mathf.Max(Light, 1 + 3 * flash);
            }
        }
    }
}
