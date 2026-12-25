using System;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace PetModATT.Client
{
    // Two pets run to a place someone pointed at. One number decides the winner and every change of the lead.
    internal sealed class Race
    {
        public const float Shortest = 4, Longest = 25;
        private const float Start = 4.4f;
        private readonly Pet[] pets;
        private readonly bool ownSecond;
        private readonly Vector3 from, goal, side;
        private readonly GameObject root;
        private readonly Transform[] marks = new Transform[3];
        private readonly float[] boost = new float[2], wave = new float[6];
        private readonly bool[] home = new bool[2];
        private readonly float seconds, second;
        private float clock, finished = -1;
        private int count;

        public bool FirstWins { get; }
        public bool Involves(Pet pet) => pets[0] == pet || pets[1] == pet;
        public float Seconds => seconds;

        // How far along each runner is, from 0 to 1. The winner reaches 1 first, but may well be behind before that.
        public static float Progress(float t, float total, float late, bool winner, float[] wave)
        {
            float u = Mathf.Clamp01(t / (winner ? total : total + late)), way = u * u * (1.6f - .6f * u) * .35f + u * .65f;
            int k = winner ? 0 : 3;
            float wobble = Mathf.Sin(u * Mathf.PI) * (.075f * Mathf.Sin(u * 7 + wave[k] * 6.28f) + .04f * Mathf.Sin(u * 15 + wave[k + 1] * 6.28f));
            return Mathf.Clamp01(way + wobble * (1 - u * u));
        }

        public Race(Pet first, Pet other, Fighter a, Fighter b, int seed, Vector3 start, Vector3 finish, bool owns)
        {
            pets = new[] { first, other };
            ownSecond = owns;
            from = start;
            goal = finish;
            var way = goal - from;
            way.y = 0;
            side = new Vector3(way.z, 0, -way.x).normalized;
            uint state = (uint)seed * 2654435761u + 31u;
            float Next()
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                return (state & 0xffffff) / 16777216f;
            }
            for (int i = 0; i < 6; i++) Next();
            FirstWins = Next() < .5f + Mathf.Clamp((a.Level - b.Level) * .015f, -.12f, .12f);
            for (int i = 0; i < 6; i++) wave[i] = Next();
            seconds = way.magnitude / 3.7f + .8f;
            second = .25f + .5f * Next();
            root = new GameObject("Pet race");
            Object.DontDestroyOnLoad(root);
            var gold = Palette.Of(0);
            marks[0] = Piece("Finish", PetBody.Tile(), gold.Ring.Paint(1));
            marks[1] = Piece("Finish glow", PetBody.Quad(), gold.Beam.Paint(.5f));
            marks[2] = Piece("Finish star", Effects.Shape(1), Effects.Solid(0));
            for (int i = 0; i < 2; i++) pets[i].EnterFight(Line(i), goal);
        }

        private Transform Piece(string name, Mesh mesh, Material paint)
        {
            var piece = new GameObject(name) { layer = 2 };
            piece.transform.SetParent(root.transform, false);
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            PetBody.Dress(piece.AddComponent<MeshRenderer>(), paint);
            return piece.transform;
        }

        private Vector3 Line(int i) => from + side * (i == 0 ? -.55f : .55f);
        private Vector3 End_(int i) => goal + side * (i == 0 ? -.45f : .45f);

        public bool Tick()
        {
            if (ownSecond && !pets[1].Tick()) return false;
            if (!pets[0].Fighting || !pets[1].Fighting || !QuestGame.Current || !QuestGame.Head(QuestGame.Current)) return false;
            float before = clock;
            clock += Mathf.Min(Time.deltaTime, .05f);
            bool Now(float moment) => before < moment && clock >= moment;
            var view = QuestGame.Head(QuestGame.Current).rotation;
            var ahead = (goal - from).normalized;
            float open = Mathf.Clamp01(clock * 2) * (finished < 0 ? 1 : Mathf.Clamp01((3 - finished) * 2));
            marks[0].position = goal + Vector3.up * .03f;
            marks[0].localScale = new Vector3(1, 1, 1) * (open * (1.5f + .15f * Mathf.Sin(clock * 5)));
            marks[1].position = goal + Vector3.up * 1.1f;
            marks[1].rotation = Quaternion.Euler(0, view.eulerAngles.y, 0) * Quaternion.Euler(0, 0, 90);
            marks[1].localScale = new Vector3(2.2f, .5f, 1) * open;
            marks[2].position = goal + Vector3.up * (1.75f + .07f * Mathf.Sin(clock * 3));
            marks[2].rotation = Quaternion.Euler(0, clock * 130, 0);
            marks[2].localScale = Vector3.one * (.34f * open);

            for (int i = 0; i < 3; i++)
                if (Now(Start - 2.4f + i * .8f))
                {
                    Sign.At(Sign.Text.Three + i, new Color(1f, .8f, .3f), from + Vector3.up * 1.05f, .72f, .30f);
                    Sparks.Sound("beep", from, .7f);
                }
            if (Now(Start - 2.2f)) pets[0].Shout("fight");
            if (Now(Start))
            {
                Sign.At(Sign.Text.Go, new Color(.4f, 1f, .5f), from + Vector3.up * 1.05f, 1, .34f);
                Sparks.Sound("go", from, .9f);
                for (int i = 0; i < 2; i++) Sparks.Dust(Line(i), 1);
            }
            float t = clock - Start;
            for (int i = 0; i < 2; i++)
            {
                bool winner = FirstWins == (i == 0);
                if (t < 0)
                {
                    pets[i].Run(Line(i), goal, 3.2f);
                    continue;
                }
                float at = Progress(t, seconds, second, winner, wave), soon = Progress(t + .25f, seconds, second, winner, wave);
                float speed = (soon - at) / .25f * (goal - from).magnitude;
                pets[i].Run(Vector3.Lerp(Line(i), End_(i), soon), goal + ahead * 3, Mathf.Clamp(speed * 1.5f, 2.2f, 9), at > .97f);
                // A trail in the pet's own colour, thicker when it pushes ahead.
                if (at < 1 && clock > boost[i])
                {
                    boost[i] = clock + .055f;
                    var tone = Palette.Of(pets[i].Kind);
                    bool fast = speed > 4.6f;
                    Sparks.Add(fast ? tone.Streak : tone.Soft, pets[i].Position + Vector3.up * (.18f + Random.value * .25f), -ahead * (fast ? 1.4f : .3f), .5f, fast ? .22f : .26f, 0, fast ? Sparks.Way.Along : Sparks.Way.Facing, 1, 0, 0, 0, fast ? 3 : 1);
                    if (fast && Random.value < .3f) Sparks.Add(Palette.Dust, pets[i].Position + Vector3.up * .06f, Vector3.up * .3f, .45f, .16f, 1.9f);
                }
                if (home[i] || at < 1) continue;
                home[i] = true;
                if (count++ > 0) continue;
                Sparks.Confetti(goal + Vector3.up * .6f, Palette.Of(pets[i].Kind));
                Sparks.Sound("win", goal, .9f);
                if (!pets[i].Remote) QuestGame.Buzz(.5f, .25f);
            }
            if (count < 2) return clock < Start + seconds + 12;
            if (finished < 0)
            {
                finished = 0;
                for (int i = 0; i < 2; i++)
                {
                    bool won = FirstWins == (i == 0);
                    if (won) pets[i].Win(4);
                    else pets[i].Lose();
                    if (pets[i].Remote) continue;
                    Sign.Above(won ? Sign.Text.Win : Sign.Text.Close, won ? new Color(1f, .86f, .3f) : new Color(.7f, .8f, 1f), pets[i].Body, pets[i].Tall + .35f, 3, .14f);
                    Egg.Earn(won ? 3 : 2);
                }
            }
            finished += Time.deltaTime;
            return finished < 4.5f;
        }

        public void End()
        {
            if (root) Object.Destroy(root);
            pets[0].LeaveFight();
            if (ownSecond) pets[1].Destroy();
            else pets[1].LeaveFight();
        }
    }
}
