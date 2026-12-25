using System;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace PetModATT.Client
{
    // One look for many small pieces: a glowing picture or a solid shape, with a few steps of see-through.
    internal sealed class Look
    {
        private const int Steps = 5;
        private readonly string picture;
        private readonly Color color;
        private readonly int shape, solid;
        private readonly Material[] fades = new Material[Steps];

        public Look(string picture, Color color)
        {
            this.picture = picture;
            this.color = color;
        }

        // Shapes: 0 ball, 1 star, 2 flame, 3 heart, 4 bolt, 5 brick.
        public Look(int shape, int solid)
        {
            this.shape = shape;
            this.solid = solid;
        }

        public bool Solid => picture == null;
        public Mesh Mesh => Solid ? Effects.Shape(shape) : null;

        public Material Paint(float strength)
        {
            if (Solid) return Effects.Solid(solid);
            int step = Mathf.Clamp((int)(strength * Steps), 0, Steps - 1);
            if (fades[step]) return fades[step];
            var tone = color;
            tone.a *= (step + 1f) / Steps;
            return fades[step] = Effects.Glow(picture, tone);
        }
    }

    // Every pet's own colours for sparks, fire, smoke and rings.
    internal sealed class Palette
    {
        public readonly Color Main, Second;
        public readonly Look Soft, Spark, Star, Streak, Ring, Burst, Halo, Slash, Beam, Swirl;
        public static readonly Look Dust = new("smoke", new Color(.80f, .74f, .64f, .55f)), Smoke = new("smoke", new Color(.20f, .20f, .26f, .9f)), Flash = new("soft", Color.white),
            Crack = new("crack", new Color(.10f, .08f, .10f, .95f)), Drop = new("drop", new Color(.62f, .86f, 1f, .9f)), Ripple = new("ring", new Color(.80f, .94f, 1f, .8f)),
            Fire = new("soft", new Color(1f, .55f, .15f, .95f)), Ember = new("spark", new Color(1f, .75f, .3f)), White = new("spark", Color.white), Gold = new("spark", new Color(1f, .82f, .3f)),
            WhiteBeam = new("beam", Color.white), Brick = new(5, 6), GoldStar = new(1, 0), Heart = new(3, 4), Bolt = new(4, 8), Blue = new(2, 2), Bomb = new(0, 7), Meteor = new(0, 10);

        private Palette(Color main, Color second)
        {
            Main = main;
            Second = second;
            Color Fade(Color c, float a) => new(c.r, c.g, c.b, a);
            Soft = new("soft", Fade(main, .85f));
            Spark = new("spark", main);
            Star = new("spark", second);
            Streak = new("streak", second);
            Ring = new("ring", main);
            Burst = new("burst", Color.Lerp(main, Color.white, .45f));
            Halo = new("halo", Fade(main, .38f));
            Slash = new("slash", Color.Lerp(second, Color.white, .3f));
            Beam = new("beam", main);
            Swirl = new("swirl", Color.Lerp(main, Color.white, .3f));
        }

        private static readonly Palette[] All =
        {
            new(new Color(1f, .78f, .25f), new Color(1f, .96f, .75f)), new(new Color(.25f, .75f, 1f), new Color(.75f, .97f, 1f)), new(new Color(1f, .45f, .72f), new Color(.86f, .68f, 1f)),
            new(new Color(1f, .30f, .28f), new Color(1f, .86f, .40f)), new(new Color(.35f, 1f, .32f), new Color(1f, .72f, .25f)), new(new Color(.68f, .40f, 1f), new Color(.45f, .88f, 1f))
        };

        public static Palette Of(int kind) => All[Mathf.Clamp(kind, 0, All.Length - 1)];
    }

    // All loose effect pieces of the mod come from this one pool. When it is full the oldest piece is used again,
    // so even the wildest fight can never pile up more work for the headset.
    internal static class Sparks
    {
        public enum Way { Facing, Along, Flat, Solid }

        private struct Bit
        {
            public Transform Place;
            public MeshFilter Shape;
            public Renderer Skin;
            public Look Look;
            public Way Way;
            public Vector3 At, Speed, Axis;
            public float Age, Life, Size, Grow, Drag, Fall, Roll, Spin, Stretch, Ground;
            public int Shown;
            public bool Used, Bounces;
        }

        public const int Count = 150;
        private static readonly Bit[] Bits = new Bit[Count];
        private static GameObject root;
        private static int next;
        private static bool failed;
        // Slow motion. Fights run on this clock too.
        private static float rate = 1, slowUntil;

        public static int Alive { get; private set; }
        public static float Rate => Time.time < slowUntil ? rate : 1;

        public static void Slow(float to, float seconds)
        {
            rate = to;
            slowUntil = Time.time + seconds;
        }

        private static void Build()
        {
            root = new GameObject("Pet sparks");
            Object.DontDestroyOnLoad(root);
            for (int i = 0; i < Count; i++)
            {
                var piece = new GameObject("Spark") { layer = 2 };
                piece.transform.SetParent(root.transform, false);
                Bits[i] = new Bit { Place = piece.transform, Shape = piece.AddComponent<MeshFilter>(), Skin = piece.AddComponent<MeshRenderer>() };
                PetBody.Dress(Bits[i].Skin, Palette.Flash.Paint(1));
                piece.SetActive(false);
            }
        }

        // Size is in metres. Grow is the size at the end compared with the start.
        public static void Add(Look look, Vector3 at, Vector3 speed, float life, float size, float grow = 0, Way way = Way.Facing, float drag = 0, float fall = 0, float roll = 0, float spin = 0, float stretch = 1, bool bounces = false, float ground = -9999)
        {
            if (failed) return;
            try
            {
                if (!root) Build();
                ref var bit = ref Bits[next];
                next = (next + 1) % Count;
                if (!bit.Used) Alive++;
                bit.Used = true;
                bit.Look = look;
                bit.Way = look.Solid ? Way.Solid : way;
                bit.At = at;
                bit.Speed = speed;
                bit.Age = 0;
                bit.Life = Mathf.Max(.02f, life);
                bit.Size = size;
                bit.Grow = grow;
                bit.Drag = drag;
                bit.Fall = fall;
                bit.Roll = roll;
                bit.Spin = spin;
                bit.Stretch = stretch;
                bit.Bounces = bounces;
                bit.Ground = ground;
                bit.Axis = look.Solid ? Random.onUnitSphere : Vector3.up;
                bit.Shown = -1;
                bit.Shape.sharedMesh = look.Solid ? look.Mesh : way == Way.Flat ? PetBody.Tile() : PetBody.Quad();
                bit.Place.position = at;
                bit.Place.localScale = Vector3.zero;
                bit.Place.gameObject.SetActive(true);
            }
            catch (Exception error)
            {
                failed = true;
                MelonLogger.Warning("Pet Mod ATT | Effects unavailable: " + error.GetBaseException().Message);
            }
        }

        public static void Tick()
        {
            if (Alive == 0 || !root) return;
            var player = QuestGame.Current;
            var head = player ? QuestGame.Head(player) : null;
            var view = head ? head.rotation : Quaternion.identity;
            var ahead = view * Vector3.forward;
            float dt = Mathf.Min(Time.deltaTime, .05f) * Rate;
            for (int i = 0; i < Count; i++)
            {
                ref var bit = ref Bits[i];
                if (!bit.Used) continue;
                bit.Age += dt;
                float t = bit.Age / bit.Life;
                if (t >= 1 || !bit.Place)
                {
                    bit.Used = false;
                    Alive--;
                    if (bit.Place) bit.Place.gameObject.SetActive(false);
                    continue;
                }
                bit.Speed *= Mathf.Exp(-bit.Drag * dt);
                bit.Speed.y -= bit.Fall * dt;
                bit.At += bit.Speed * dt;
                if (bit.Bounces && bit.At.y < bit.Ground + bit.Size * .3f)
                {
                    bit.At.y = bit.Ground + bit.Size * .3f;
                    bit.Speed = new Vector3(bit.Speed.x * .6f, Mathf.Abs(bit.Speed.y) * .35f, bit.Speed.z * .6f);
                    bit.Spin *= .5f;
                }
                bit.Roll += bit.Spin * dt;
                // Appears quickly, then changes towards its last size.
                float open = Mathf.Clamp01(t * 9 + .25f), size = bit.Size * open * Mathf.Lerp(1, bit.Grow, bit.Grow > 1 ? 1 - (1 - t) * (1 - t) : t * t);
                bit.Place.position = bit.At;
                switch (bit.Way)
                {
                    case Way.Solid:
                        bit.Place.rotation = Quaternion.AngleAxis(bit.Roll, bit.Axis);
                        bit.Place.localScale = bit.Look == Palette.Brick ? new Vector3(size, size * .55f, size * .5f) : new Vector3(size, size * bit.Stretch, size);
                        break;
                    case Way.Flat:
                        bit.Place.rotation = Quaternion.Euler(0, bit.Roll, 0);
                        bit.Place.localScale = new Vector3(size, 1, size);
                        break;
                    case Way.Along:
                        // Drawn out along its flight.
                        var side = Vector3.Cross(ahead, bit.Speed);
                        if (side.sqrMagnitude > .0001f) bit.Place.rotation = Quaternion.LookRotation(ahead, side);
                        bit.Place.localScale = new Vector3(size * bit.Stretch, size, 1);
                        break;
                    default:
                        bit.Place.rotation = view * Quaternion.Euler(0, 0, bit.Roll);
                        bit.Place.localScale = new Vector3(size * bit.Stretch, size, 1);
                        break;
                }
                if (bit.Look.Solid && bit.Shown >= 0) continue;
                // Pieces that grow fade away. Pieces that shrink only need the last part.
                float strength = bit.Grow > 1 ? 1 - t * t : Mathf.Clamp01((1 - t) * 3);
                int step = (int)(strength * 5);
                if (step == bit.Shown) continue;
                bit.Shown = step;
                bit.Skin.sharedMaterial = bit.Look.Paint(strength);
            }
        }

        public static void Clear()
        {
            for (int i = 0; i < Count; i++)
            {
                if (Bits[i].Used && Bits[i].Place) Bits[i].Place.gameObject.SetActive(false);
                Bits[i].Used = false;
            }
            Alive = 0;
            slowUntil = 0;
        }

        // ---- ready-made effects
        public static void Burst(Look look, Vector3 at, int count, float speed, float life, float size, float fall = 0, float up = 0, Way way = Way.Facing, float stretch = 1, float drag = 2.5f)
        {
            for (int i = 0; i < count; i++)
            {
                var fly = Random.onUnitSphere * speed * Random.Range(.55f, 1.15f);
                fly.y = Mathf.Abs(fly.y) * (up > 0 ? 1 : Random.value < .5f ? -1 : 1) + up;
                Add(look, at + fly * .03f, fly, life * Random.Range(.7f, 1.15f), size * Random.Range(.7f, 1.3f), 0, way, drag, fall, Random.Range(0, 360f), Random.Range(-260f, 260f), stretch);
            }
        }

        // A puff of dust running outwards over the ground.
        public static void Dust(Vector3 ground, float power = 1, Look look = null)
        {
            int count = Mathf.RoundToInt(5 + 4 * power);
            for (int i = 0; i < count; i++)
            {
                float a = (i + Random.value * .6f) / count * 2 * Mathf.PI;
                var way = new Vector3(Mathf.Cos(a), .22f, Mathf.Sin(a));
                Add(look ?? Palette.Dust, ground + way * .08f * power + Vector3.up * .05f, way * (1.1f + 1.3f * power), .5f + .25f * power, .16f + .13f * power, 1.9f, Way.Facing, 3.4f, -.2f, Random.Range(0, 360f), Random.Range(-60f, 60f));
            }
        }

        // The moment something lands: flash, sparks, a ring, and cracks in the ground when it was a big one.
        public static void Hit(Palette tone, Vector3 at, float ground, float power, bool cracks = false)
        {
            Add(Palette.Flash, at, Vector3.zero, .13f, .5f * power, 1.7f);
            Add(tone.Burst, at, Vector3.zero, .24f, .62f * power, 1.7f, Way.Facing, 0, 0, Random.Range(0, 360f), 160);
            int count = Mathf.RoundToInt(5 + 4 * power);
            for (int i = 0; i < count; i++)
            {
                var way = Random.onUnitSphere;
                Add(i % 2 == 0 ? tone.Streak : Palette.White, at + way * .06f, way * (2.4f + 2.2f * power) * Random.Range(.6f, 1.2f), .26f + .1f * power, .10f + .05f * power, 0, Way.Along, 3.5f, 3, 0, 0, 2.6f);
            }
            if (power < 1.2f) return;
            Add(tone.Ring, new Vector3(at.x, ground + .03f, at.z), Vector3.zero, .5f, .5f * power, 3.4f, Way.Flat);
            Dust(new Vector3(at.x, ground, at.z), power);
            if (cracks) Add(Palette.Crack, new Vector3(at.x, ground + .018f, at.z), Vector3.zero, 3.6f, .75f * power, 1, Way.Flat, 0, 0, Random.Range(0, 360f));
        }

        public static void Boom(Palette tone, Vector3 at, float ground, float power)
        {
            Hit(tone, at, ground, 1.3f * power, true);
            Burst(Palette.Fire, at, 8, 1.7f * power, .42f, .42f * power, -1, 0, Way.Facing, 1, 4);
            Burst(Palette.Smoke, at, 6, 1.1f * power, .95f, .46f * power, -1.1f, .2f, Way.Facing, 1, 3);
            Burst(Palette.Ember, at, 8, 3.2f * power, .7f, .11f * power, 6, 1);
        }

        // Paper stars and hearts raining down on a winner.
        public static void Confetti(Vector3 at, Palette tone)
        {
            for (int i = 0; i < 22; i++)
            {
                var fly = new Vector3(Random.Range(-1f, 1f), Random.Range(2.2f, 3.6f), Random.Range(-1f, 1f));
                Add(i % 4 == 0 ? Palette.GoldStar : i % 4 == 1 ? tone.Spark : i % 4 == 2 ? Palette.Gold : tone.Star, at, fly, Random.Range(1.2f, 1.9f), i % 4 == 0 ? .08f : .15f, 0, Way.Facing, .7f, 3.6f, Random.Range(0, 360f), Random.Range(-300f, 300f));
            }
        }

        public static void Splash(Vector3 surface, float power)
        {
            for (int i = 0; i < 2; i++) Add(Palette.Ripple, surface + Vector3.up * (.01f + .005f * i), Vector3.zero, .8f + .4f * i, .22f * power, 4.2f, Way.Flat);
            int count = Mathf.RoundToInt(6 * power + 3);
            for (int i = 0; i < count; i++)
            {
                float a = Random.value * 6.283f, out_ = Random.Range(.35f, 1.1f) * power;
                Add(Palette.Drop, surface, new Vector3(Mathf.Cos(a) * out_, Random.Range(1.2f, 2.5f) * Mathf.Sqrt(power), Mathf.Sin(a) * out_), .62f, .075f, .6f, Way.Along, .3f, 7, 0, 0, 1.5f);
            }
        }

        // ---- sound effects at a place in the world. A few numbers of their own, so they never cut off a voice.
        private static int voice;

        public static void Sound(string name, Vector3 at, float volume = 1, float pitch = 1)
        {
            var player = QuestGame.Current;
            var ear = player ? QuestGame.Head(player) : null;
            if (!ear) return;
            voice = (voice + 1) % 6;
            var local = ear.InverseTransformDirection(at - ear.position);
            PetSound.Move(-10 - voice, new SoundPlace(local.x, local.y, local.z));
            PetSound.Play(-10 - voice, "fx-" + name, volume, pitch * (Rate < 1 ? .7f : 1));
        }
    }

    // Floating words. All of them are painted on one picture.
    internal static class Sign
    {
        public enum Text
        {
            Waiting, No, NeedMod, NoPet, Nobody, PointPlayer, PointFinish, Three, Two, One, Go, Win, Close, Level, Knockout, Boss, BossDown, BossWon,
            Egg, Hatched, Gold, Shadow, Crystal, Sunset, NewColor, TooFar, AskBoss, AskBattle, AskRace, MaxLevel, Busy, NoRoom
        }

        private sealed class Board
        {
            public Transform Place, Follows;
            public Vector3 At;
            public float Born, Life, Size;
            public bool InView;
        }

        private static readonly Mesh[] Meshes = new Mesh[32];
        private static readonly Dictionary<int, Material> Paints = new();
        private static readonly List<Board> Boards = new();
        private static Texture2D words;
        private static bool failed;

        public static int Count => Boards.Count;
        public static Text? Last { get; private set; }

        private static Mesh Row(int index)
        {
            if (Meshes[index]) return Meshes[index];
            float u = index % 2 * .5f, v = 1 - (index / 2 + 1) / 16f;
            return Meshes[index] = PetBody.BuildMesh("Sign", new float[] { -4, -.5f, 0, -4, .5f, 0, 4, .5f, 0, 4, -.5f, 0 }, new float[] { 0, 0, -1, 0, 0, -1, 0, 0, -1, 0, 0, -1 },
                new[] { u, v, u, v + 1 / 16f, u + .5f, v + 1 / 16f, u + .5f, v }, new[] { 0, 1, 2, 0, 2, 3 });
        }

        public static GameObject Make(Text text, Color color)
        {
            if (!words) words = PetBody.Layer(PetPicture.Load("words-glow.tex"));
            if (!Paints.TryGetValue(PetBody.Number(color), out var paint) || !paint)
            {
                Paints[PetBody.Number(color)] = paint = PetBody.Clear(words, color);
                // In front of the glows behind it.
                paint.renderQueue += 20;
            }
            var sign = new GameObject("Sign") { layer = 2 };
            sign.AddComponent<MeshFilter>().sharedMesh = Row((int)text);
            PetBody.Dress(sign.AddComponent<MeshRenderer>(), paint);
            return sign;
        }

        private static void Put(Text text, Color color, Transform follows, Vector3 at, float seconds, float size, bool view)
        {
            Last = text;
            if (failed) return;
            try
            {
                // One message in front of the eyes at a time.
                if (view) Hide();
                if (Boards.Count >= 6) Remove(0);
                var sign = Make(text, color);
                Object.DontDestroyOnLoad(sign);
                sign.transform.localScale = Vector3.zero;
                Boards.Add(new Board { Place = sign.transform, Follows = follows, At = at, Born = Time.time, Life = seconds, Size = size, InView = view });
            }
            catch (Exception error)
            {
                failed = true;
                MelonLogger.Warning("Pet Mod ATT | Signs unavailable: " + error.GetBaseException().Message);
            }
        }

        public static void Above(Text text, Color color, Transform follows, float height, float seconds = 2, float size = .13f) => Put(text, color, follows, Vector3.up * height, seconds, size, false);
        public static void At(Text text, Color color, Vector3 place, float seconds = 2, float size = .16f) => Put(text, color, null, place, seconds, size, false);
        // Follows the view softly, for the player only.
        public static void Tell(Text text, float seconds = 3) => Put(text, Color.white, null, Vector3.zero, seconds, .045f, true);

        public static void Hide()
        {
            for (int i = Boards.Count - 1; i >= 0; i--)
                if (Boards[i].InView) Remove(i);
        }

        private static void Remove(int index)
        {
            if (Boards[index].Place) Object.Destroy(Boards[index].Place.gameObject);
            Boards.RemoveAt(index);
        }

        public static void Tick()
        {
            if (Boards.Count == 0) return;
            var player = QuestGame.Current;
            var head = player ? QuestGame.Head(player) : null;
            for (int i = Boards.Count - 1; i >= 0; i--)
            {
                var board = Boards[i];
                float age = Time.time - board.Born;
                if (!head || !board.Place || age > board.Life || !board.InView && board.Follows == null && board.At.y < -9000)
                {
                    Remove(i);
                    continue;
                }
                // Pops in, stays, shrinks away.
                float pop = age < .22f ? 1.18f * Mathf.Sin(age / .22f * 1.75f) : 1, end = Mathf.Clamp01((board.Life - age) * 5);
                Vector3 at;
                if (board.InView)
                {
                    var ahead = head.forward;
                    ahead.y *= .4f;
                    var want = head.position + ahead.normalized * 1.15f + Vector3.up * .02f;
                    at = age < .02f || (board.Place.position - want).sqrMagnitude > 4 ? want : Vector3.Lerp(board.Place.position, want, Mathf.Clamp01(Time.deltaTime * 5));
                }
                else at = (board.Follows ? board.Follows.position : Vector3.zero) + board.At + Vector3.up * (.12f * Mathf.Clamp01(age));
                board.Place.position = at;
                var look = at - head.position;
                if (look.sqrMagnitude > .001f) board.Place.rotation = Quaternion.LookRotation(look);
                // Far signs grow a little, so they stay readable.
                board.Place.localScale = Vector3.one * (board.Size * pop * end * (board.InView ? 1 : Mathf.Clamp(look.magnitude / 3, .8f, 2.2f)));
            }
        }

        public static void Release()
        {
            for (int i = Boards.Count - 1; i >= 0; i--) Remove(i);
        }
    }
}
