using System;
using System.Collections.Generic;
using System.Globalization;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PetModATT.Client
{
    // One fighter, small enough to send as text.
    internal struct Fighter
    {
        public int Kind, Fusion, Level, Outfit;
        public string Write() => $"{Kind},{Fusion},{Level},{Outfit}";
        public static bool TryRead(string text, out Fighter fighter)
        {
            fighter = default;
            var p = text.Split(',');
            var n = new int[4];
            if (p.Length != 4) return false;
            for (int i = 0; i < 4; i++)
                if (!int.TryParse(p[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n[i])) return false;
            if (n[0] < 0 || n[0] >= PetKind.All.Length || n[1] < -1 || n[1] >= PetKind.All.Length || n[1] == n[0] || n[2] < 1 || n[2] > 10 || n[3] < 0) return false;
            fighter = new Fighter { Kind = n[0], Fusion = n[1], Level = n[2], Outfit = n[3] };
            return true;
        }
    }

    // A show fight between two pets. The whole fight follows from one number, so everyone sees the same winner.
    internal sealed class Battle
    {
        public struct Blow
        {
            public float When;
            public bool FromFirst, Special, Dodged;
            public int Damage, FirstLeft, SecondLeft;
        }

        private const float Apart = 1.15f, Intro = 3.2f;
        private readonly Pet[] pets;
        private readonly Vector3 center, axis;
        private readonly List<Blow> blows;
        private readonly Transform[] bars = new Transform[2], fills = new Transform[2];
        private readonly Transform[] shot = new Transform[6];
        private readonly GameObject root;
        private readonly float started;
        private readonly bool ownSecond;
        private readonly float[] shown = { 1, 1 };
        private int next, stage;
        private float shotAt = -9;
        private Blow shotBlow;

        public Pet First => pets[0];
        public Pet Second => pets[1];
        public bool FirstWins { get; }
        public bool Involves(Pet pet) => pets[0] == pet || pets[1] == pet;

        // The complete fight, worked out before it starts. Levels help a little, luck decides a lot.
        public static List<Blow> Script(int seed, Fighter a, Fighter b)
        {
            uint state = (uint)seed * 2654435761u + 97u;
            float Next()
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                return (state & 0xffffff) / 16777216f;
            }
            for (int i = 0; i < 5; i++) Next();
            float edge = Mathf.Clamp((a.Level + (a.Fusion >= 0 ? 1 : 0) - b.Level - (b.Fusion >= 0 ? 1 : 0)) * .011f, -.12f, .12f);
            int first = 100, second = 100, sinceSpecial = 0;
            float when = Intro;
            bool turn = Next() < .5f + edge * .5f;
            var list = new List<Blow>();
            while (first > 0 && second > 0 && list.Count < 40)
            {
                bool special = ++sinceSpecial > 2 && Next() < .42f;
                if (special) sinceSpecial = 0;
                bool dodged = Next() < .16f - (turn ? edge : -edge) * .3f;
                int damage = dodged ? 0 : Mathf.RoundToInt((special ? 21 + 14 * Next() : 9 + 9 * Next()) * (1 + (turn ? edge : -edge)));
                if (turn) second = Mathf.Max(0, second - damage);
                else first = Mathf.Max(0, first - damage);
                list.Add(new Blow { When = when, FromFirst = turn, Special = special, Dodged = dodged, Damage = damage, FirstLeft = first, SecondLeft = second });
                when += special ? 2.7f : 1.75f;
                // Mostly in turns, sometimes twice in a row.
                if (Next() < .86f) turn = !turn;
            }
            return list;
        }

        public Battle(Pet first, Pet second, Fighter a, Fighter b, int seed, Vector3 place, float angle, bool ownsSecond)
        {
            pets = new[] { first, second };
            ownSecond = ownsSecond;
            center = place;
            axis = Quaternion.Euler(0, angle, 0) * Vector3.forward;
            blows = Script(seed, a, b);
            FirstWins = blows[^1].SecondLeft <= 0;
            started = Time.time;
            root = new GameObject("Pet battle");
            Object.DontDestroyOnLoad(root);
            for (int i = 0; i < 2; i++)
            {
                bars[i] = Piece("Bar", PetBody.Quad(), Effects.Glow("soft", new Color(0, 0, 0, 1)));
                fills[i] = Piece("Health", PetBody.Box(), PetBody.Plain(i == 0 ? new Color(.25f, .95f, .35f) : new Color(1f, .55f, .15f), .9f));
                pets[i].EnterFight(Spot(i), Spot(1 - i));
            }
            for (int i = 0; i < shot.Length; i++)
            {
                shot[i] = Piece("Shot", PetBody.Quad(), Effects.Glow(i == 0 ? "soft" : "spark", i % 2 == 0 ? Color.white : new Color(1f, .85f, .4f)));
                shot[i].localScale = Vector3.zero;
            }
        }

        private Transform Piece(string name, Mesh mesh, Material paint)
        {
            var piece = new GameObject(name) { layer = 2 };
            piece.transform.SetParent(root.transform, false);
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            PetBody.Dress(piece.AddComponent<MeshRenderer>(), paint);
            return piece.transform;
        }

        private Vector3 Spot(int side) => center + axis * (side == 0 ? -Apart : Apart);

        // False when the fight is over and everyone may go home.
        public bool Tick()
        {
            // The rival belongs to this fight. Nobody else moves it.
            if (ownSecond && !pets[1].Tick()) return false;
            if (!pets[0].Fighting || !pets[1].Fighting || !QuestGame.Current || !QuestGame.Head(QuestGame.Current)) return false;
            float t = Time.time - started;
            var view = QuestGame.Head(QuestGame.Current).rotation;
            if (stage == 0 && t > .9f)
            {
                stage = 1;
                pets[0].Shout("fight");
            }
            else if (stage == 1 && t > 2)
            {
                stage = 2;
                pets[1].Shout("fight");
            }
            while (next < blows.Count && t >= blows[next].When) Strike(blows[next++]);
            Fly(t);
            float end = blows[^1].When + 1.6f;
            if (stage == 2 && t > end)
            {
                stage = 3;
                int winner = FirstWins ? 0 : 1;
                pets[winner].Win();
                pets[1 - winner].Lose();
            }
            for (int i = 0; i < 2; i++)
            {
                float left = next == 0 ? 1 : (i == 0 ? blows[next - 1].FirstLeft : blows[next - 1].SecondLeft) / 100f;
                // The bar drops when the blow lands, not when it starts.
                if (Time.time > shotAt + .55f) shown[i] = Mathf.MoveTowards(shown[i], left, Time.deltaTime * .9f);
                var above = pets[i].Position + Vector3.up * (pets[i].Tall + .22f);
                float open = Mathf.Clamp01(t * 2) * Mathf.Clamp01((end + 4 - t) * 2);
                bars[i].position = above + view * Vector3.forward * .02f;
                bars[i].rotation = view;
                bars[i].localScale = new Vector3(.82f, .17f, 1) * open;
                fills[i].position = above - view * Vector3.right * (.25f * (1 - shown[i]));
                fills[i].rotation = view;
                fills[i].localScale = new Vector3(Mathf.Max(.002f, .5f * shown[i]), .05f, .012f) * open;
            }
            return t < end + 6;
        }

        private void Strike(Blow blow)
        {
            int from = blow.FromFirst ? 0 : 1;
            shotBlow = blow;
            shotAt = Time.time;
            pets[from].Attack(blow.Special);
            if (blow.Dodged) pets[1 - from].Dodge();
        }

        // The attack travels across as glowing sparks and bursts at the other pet.
        private void Fly(float t)
        {
            float age = Time.time - shotAt;
            int from = shotBlow.FromFirst ? 0 : 1;
            var view = QuestGame.Head(QuestGame.Current).rotation;
            var a = pets[from].Position + Vector3.up * pets[from].Tall * .6f;
            var b = pets[1 - from].Position + Vector3.up * pets[1 - from].Tall * .55f;
            for (int i = 0; i < shot.Length; i++)
            {
                shot[i].rotation = view;
                float reach = (age - .25f - i * .02f) / .3f, burst = (age - .55f) / .4f;
                if (reach is > 0 and < 1)
                {
                    shot[i].position = Vector3.Lerp(a, b, reach) + Vector3.up * (.22f * Mathf.Sin(reach * Mathf.PI)) + UnityEngine.Random.insideUnitSphere * .03f * i;
                    shot[i].localScale = Vector3.one * ((shotBlow.Special ? .55f : .26f) * (1 - i * .1f));
                }
                else if (burst is > 0 and < 1 && !shotBlow.Dodged)
                {
                    float around = i * 1.05f;
                    shot[i].position = b + view * new Vector3(Mathf.Cos(around), Mathf.Sin(around), -.1f) * (i == 0 ? 0 : .42f * burst);
                    shot[i].localScale = Vector3.one * ((shotBlow.Special ? 1 : .55f) * (1 - burst) * (i == 0 ? 1.5f : .6f));
                }
                else shot[i].localScale = Vector3.zero;
            }
            if (age >= .55f && !shotBlow.Dodged && !struck && shotBlow.Damage > 0)
            {
                struck = true;
                pets[1 - from].Struck(shotBlow.Special);
            }
            if (age < .5f) struck = false;
        }

        private bool struck = true;

        public void End()
        {
            if (root) Object.Destroy(root);
            pets[0].LeaveFight();
            if (ownSecond) pets[1].Destroy();
            else pets[1].LeaveFight();
        }
    }
}
