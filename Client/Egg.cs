using System;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace PetModATT.Client
{
    // A mystery egg. Battles, races and new levels earn one. Carried around long enough it hatches into a rare colour.
    internal static class Egg
    {
        public const int Price = 12;
        private const float Walk = 420, Warmth = 420;
        private static Mesh shape;
        private static Transform root, shell, light, crackBox;
        private static Renderer cracks;
        private static readonly Material[] stages = new Material[3];
        private static float wobbleAt, hatchAt = -1, lastSave, rolling;
        private static Vector3 lastFeet, last;
        private static string holding;
        private static int stage = -1;
        private static bool failed, gave;
        private static GameObject prize;
        private static float prizeUntil;
        // Called with the pet and the colour that came out.
        public static Action<int, int> Hatched;
        public static Func<int, int, GameObject> Statue;

        private static Memory Store => Memory.Of("egg");
        public static bool Have => Store["have"] > 0;
        // Shown unless the player put it away.
        public static bool Out => Store["away"] <= 0;
        public static float Progress => Mathf.Clamp01(Store["warm"]);
        public static int Points => (int)Store["points"];
        public static bool Shown => root && root.gameObject.activeSelf;
        public static Vector3 Position => root ? root.position : Vector3.zero;

        public static string Title => Have ? hatchAt >= 0 ? "Hatching!" : $"Egg {Mathf.Min(99, (int)(Progress * 100))}% " + (Out ? "warm" : "(put away)") : $"Next egg: {Points} of {Price}";

        // Points for the next egg. A winner also warms the one that is already there.
        public static void Earn(int points)
        {
            if (Store["started"] == 0)
            {
                // The first one comes sooner.
                Store["started"] = 1;
                Store["points"] = 5;
            }
            if (Have) Store["warm"] = Mathf.Min(1, Store["warm"] + points * .018f);
            Store["points"] = Mathf.Min(Price, Store["points"] + points);
        }

        public static void Toggle()
        {
            if (!Have) return;
            Store["away"] = Out ? 1 : 0;
        }

        private static void Build()
        {
            root = new GameObject("Pet egg").transform;
            Object.DontDestroyOnLoad(root.gameObject);
            if (!shape) shape = Shape();
            shell = Piece("Shell", shape, PetBody.Coat(PetPicture.Load("egg-kit.tex")));
            for (int i = 0; i < 3; i++) stages[i] = PetBody.Clear(PetBody.Layer(PetPicture.Load($"shell{i}-glow.tex"), true), new Color(.26f, .16f, .10f, 1));
            crackBox = Piece("Cracks", shape, stages[0]);
            crackBox.localScale = Vector3.one * 1.012f;
            cracks = crackBox.GetComponent<MeshRenderer>();
            light = Piece("Glow", PetBody.Quad(), Palette.Of(0).Halo.Paint(1));
            stage = -1;
        }

        private static Transform Piece(string name, Mesh mesh, Material paint)
        {
            var piece = new GameObject(name) { layer = 2 };
            piece.transform.SetParent(root, false);
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            PetBody.Dress(piece.AddComponent<MeshRenderer>(), paint);
            return piece.transform;
        }

        // Fourteen centimetres tall, rounder at the bottom.
        private static Mesh Shape()
        {
            const int sides = 20, rings = 14;
            List<float> v = new(), n = new(), uv = new();
            var t = new List<int>();
            for (int r = 0; r <= rings; r++)
                for (int s = 0; s <= sides; s++)
                {
                    float a = Mathf.PI * r / rings, b = 2 * Mathf.PI * s / sides, up = Mathf.Cos(a), wide = Mathf.Sin(a) * (1 - .16f * up);
                    var at = new Vector3(wide * Mathf.Cos(b) * .053f, up * .072f, wide * Mathf.Sin(b) * .053f);
                    var way = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), up * .74f + .16f * Mathf.Sin(a) * Mathf.Sin(a), Mathf.Sin(a) * Mathf.Sin(b)).normalized;
                    v.AddRange(new[] { at.x, at.y, at.z });
                    n.AddRange(new[] { way.x, way.y, way.z });
                    uv.Add(s / (float)sides);
                    uv.Add(1 - r / (float)rings);
                    if (r == rings || s == sides) continue;
                    int i = r * (sides + 1) + s, down = i + sides + 1;
                    t.AddRange(new[] { i, i + 1, down, i + 1, down + 1, down });
                }
            return PetBody.BuildMesh("Egg", v.ToArray(), n.ToArray(), uv.ToArray(), t.ToArray());
        }

        // Beside the left hip, a little in front.
        private static Vector3 Place(Transform head)
        {
            var forward = head.forward;
            forward.y = 0;
            forward = forward.sqrMagnitude > .01f ? forward.normalized : Vector3.forward;
            var right = new Vector3(forward.z, 0, -forward.x);
            return head.position + forward * .26f - right * .36f + Vector3.down * .52f;
        }

        public static void Tick()
        {
            if (failed) return;
            try { Live(); }
            catch (Exception error)
            {
                failed = true;
                if (root) root.gameObject.SetActive(false);
                MelonLogger.Warning("Pet Mod ATT | The egg is not available: " + error.GetBaseException().Message);
            }
        }

        private static void Live()
        {
            var player = QuestGame.Current;
            var head = player ? QuestGame.Head(player) : null;
            if (!head) return;
            float now = Time.time, dt = Mathf.Min(Time.deltaTime, .05f);
            if (prize && now > prizeUntil) Object.Destroy(prize);
            if (prize)
            {
                float left = prizeUntil - now;
                prize.transform.rotation = Quaternion.Euler(0, now * 80, 0);
                prize.transform.localScale = Vector3.one * Mathf.Clamp01(left * 3) * Mathf.Clamp01((6 - left) * 3);
            }
            // The next one arrives when the points are there and no egg is waiting.
            if (!Have && Points >= Price)
            {
                Store["points"] = 0;
                Store["have"] = 1;
                Store["warm"] = 0;
                Store["away"] = 0;
                gave = true;
            }
            bool show = Have && Out;
            if (root && root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
            var feet = QuestGame.Feet(player);
            float went = (feet - lastFeet).magnitude;
            lastFeet = feet;
            if (!show) return;
            if (!root)
            {
                Build();
                root.position = Place(head);
            }
            if (gave)
            {
                gave = false;
                root.position = Place(head);
                Sign.Above(Sign.Text.Egg, new Color(1f, .9f, .6f), root, .16f, 3, .06f);
                Sparks.Burst(Palette.Gold, root.position, 10, 1, .8f, .08f, 1);
                Sparks.Sound("hatch", root.position, .5f, 1.2f);
            }
            var view = head.rotation;
            if (hatchAt >= 0)
            {
                Hatch(now, view);
                return;
            }
            // Carrying: distance on foot counts. Flying and teleports do not.
            if (went is > .001f and < .25f) Store["warm"] += went / Walk;
            bool held = Hold(player, dt);
            var place = Place(head) + Vector3.up * (.012f * Mathf.Sin(now * 1.6f));
            if (!held)
            {
                root.position = (root.position - place).sqrMagnitude > 6 ? place : Vector3.Lerp(root.position, place, 1 - Mathf.Exp(-dt * 6));
                rolling = Mathf.Lerp(rolling, 0, dt * 3);
            }
            root.rotation = Quaternion.Euler(9 * Mathf.Sin(now * .9f), now * 12, 9 * Mathf.Cos(now * 1.1f));
            // The closer it gets, the more often it wiggles.
            float warm = Progress;
            if (now > wobbleAt)
            {
                wobbleAt = now + Mathf.Lerp(15, 2.6f, warm) * Random.Range(.7f, 1.3f);
                last = new Vector3(Random.Range(-1f, 1f), 0, Random.Range(-1f, 1f)).normalized;
                rolling = 1;
                if (warm > .3f) Sparks.Sound("crack", root.position, .25f + .3f * warm, 1.4f);
            }
            rolling = Mathf.Max(0, rolling - dt * 1.4f);
            shell.localRotation = crackBox.localRotation = Quaternion.AngleAxis(26 * rolling * Mathf.Sin(now * 32), last == Vector3.zero ? Vector3.right : last);
            Cracks(warm < .34f ? -1 : warm < .62f ? 0 : warm < .86f ? 1 : 2);
            light.rotation = view;
            light.localScale = Vector3.one * (.13f + .19f * warm) * (1 + .12f * Mathf.Sin(now * (2 + 5 * warm)));
            if (now > lastSave + 1) lastSave = now;
            if (warm < 1) return;
            hatchAt = now;
            Sparks.Sound("charge", root.position, .7f, 1.1f);
        }

        private static void Cracks(int now)
        {
            if (stage == now) return;
            bool more = now > stage && stage >= -1 && now >= 0;
            stage = now;
            cracks.enabled = now >= 0;
            if (now < 0) return;
            cracks.sharedMaterial = stages[now];
            if (!more) return;
            Sparks.Sound("crack", root.position, .8f);
            Sparks.Burst(Palette.Gold, root.position, 5, .6f, .5f, .05f, 1);
        }

        // A closed hand that is empty can take it. Warm hands help.
        private static bool Hold(Component player, float dt)
        {
            foreach (string side in new[] { "RightController", "LeftController" })
            {
                var palm = QuestGame.Palm(player, side);
                if (!palm) continue;
                var hand = QuestGame.Hand(player, side);
                bool closed = QuestGame.Pressed(QuestGame.Button(hand, "Interact")), near = (palm.position - root.position).sqrMagnitude < .13f * .13f;
                if (near) Store["warm"] += dt / Warmth * (holding == side ? 1.6f : 1);
                if (holding == side && !closed) holding = null;
                if (holding == null && closed && near && !QuestGame.IsHolding(QuestGame.Interactor(hand)))
                {
                    holding = side;
                    QuestGame.Buzz(.25f, .06f, side);
                }
                if (holding != side) continue;
                root.position = Vector3.Lerp(root.position, palm.position + palm.forward * .03f, 1 - Mathf.Exp(-dt * 22));
                return true;
            }
            return false;
        }

        private static void Hatch(float now, Quaternion view)
        {
            float t = now - hatchAt;
            var head = QuestGame.Head(QuestGame.Current);
            var forward = head.forward;
            forward.y = 0;
            // Floats up in front of the player, shakes, and bursts.
            var place = head.position + forward.normalized * .8f + Vector3.down * .22f;
            root.position = Vector3.Lerp(root.position, place, Mathf.Clamp01(Time.deltaTime * 4));
            float shake = Mathf.Clamp01(t / 1.9f);
            shell.localRotation = crackBox.localRotation = Quaternion.Euler(20 * shake * Mathf.Sin(now * 47), 0, 20 * shake * Mathf.Cos(now * 41));
            Cracks(2);
            light.rotation = view;
            light.localScale = Vector3.one * (.3f + .8f * shake * shake) * (1 + .15f * Mathf.Sin(now * 30));
            root.localScale = Vector3.one * (1 + .25f * shake);
            if (Random.value < shake * Time.deltaTime * 24) Sparks.Add(Palette.Gold, root.position, Random.onUnitSphere * 1.2f, .5f, .08f);
            if (t < 2) return;
            hatchAt = -1;
            Store["have"] = 0;
            Store["warm"] = 0;
            Store["hatched"]++;
            root.localScale = Vector3.one;
            var at = root.position;
            Sparks.Add(Palette.Flash, at, Vector3.zero, .4f, .9f, 1.8f);
            Sparks.Confetti(at, Palette.Of(0));
            Sparks.Sound("hatch", at, 1);
            QuestGame.Buzz(.6f, .3f);
            var (kind, color) = Choose();
            var tone = color > 0 ? Rare.Glow[color] : Color.white;
            Sparks.Burst(new Look("spark", tone), at, 14, 1.8f, 1.1f, .13f, 1.5f, .4f);
            Sparks.Burst(new Look(0, 1), at, 10, 1.4f, 1, .03f, 6, .8f);
            Hatched?.Invoke(kind, color);
            if (color > 0)
            {
                Memory.Of(PetKind.All[kind].File)[Rare.Key(color)] = 1;
                Sign.At(Sign.Text.Gold + (color - 1), tone, at + Vector3.up * .34f, 6, .11f);
                if (Statue != null)
                {
                    prize = Statue(kind, color);
                    prize.transform.position = at + Vector3.up * .06f;
                    prizeUntil = now + 6;
                }
                MelonLogger.Msg($"Pet Mod ATT | The egg hatched: {Rare.Names[color]} {PetKind.All[kind].Name}.");
            }
            Sign.At(color > 0 ? Sign.Text.NewColor : Sign.Text.Hatched, Color.white, at + Vector3.up * (color > 0 ? .50f : .3f), 6, .07f);
            Memory.Save(false);
            root.gameObject.SetActive(false);
        }

        // Something new, as long as there is something new. Half of the time for the pet that is out.
        public static int Favourite = -1;
        private static (int, int) Choose()
        {
            var open = new List<(int, int)>();
            var mine = new List<(int, int)>();
            for (int k = 0; k < PetKind.All.Length; k++)
                for (int c = 1; c < Rare.Count; c++)
                {
                    if (Rare.Has(PetKind.All[k].File, c)) continue;
                    open.Add((k, c));
                    if (k == Favourite) mine.Add((k, c));
                }
            if (open.Count == 0) return (Mathf.Max(0, Favourite), 0);
            return mine.Count > 0 && Random.value < .5f ? mine[Random.Range(0, mine.Count)] : open[Random.Range(0, open.Count)];
        }

        public static void Release()
        {
            if (root) Object.Destroy(root.gameObject);
            if (prize) Object.Destroy(prize);
            root = null;
            holding = null;
            hatchAt = -1;
        }
    }
}
