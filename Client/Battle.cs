using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace PetModATT.Client
{
    // One fighter, small enough to send as text.
    internal struct Fighter
    {
        public int Kind, Fusion, Level, Outfit, Color;
        public string Write() => $"{Kind},{Fusion},{Level},{Outfit},{Color}";
        public static bool TryRead(string text, out Fighter fighter)
        {
            fighter = default;
            var p = text.Split(',');
            var n = new int[5];
            if (p.Length != 5) return false;
            for (int i = 0; i < 5; i++)
                if (!int.TryParse(p[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n[i])) return false;
            if (n[0] < 0 || n[0] >= PetKind.All.Length || n[1] < -1 || n[1] >= PetKind.All.Length || n[1] == n[0] || n[2] < 1 || n[2] > 10 || n[3] < 0 || n[4] < 0 || n[4] >= Rare.Count) return false;
            fighter = new Fighter { Kind = n[0], Fusion = n[1], Level = n[2], Outfit = n[3], Color = n[4] };
            return true;
        }
    }

    // A show fight. Who hits, with which move, and who wins all follow from one number, so everyone sees the same fight.
    internal sealed class Battle
    {
        public struct Blow
        {
            public float When;
            // To is -1 when it reaches everyone. Dodged has one bit for each fighter.
            public int From, To, Move, Dodged;
            public int[] Left;
        }

        // The same dice on every headset.
        private struct Dice
        {
            private uint state;
            public Dice(int seed)
            {
                state = (uint)seed * 2654435761u + 97u;
                for (int i = 0; i < 5; i++) Next();
            }
            public float Next()
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                return (state & 0xffffff) / 16777216f;
            }
        }

        private const float Intro = 2.9f;
        private const int MostBlows = 90;

        private static float Strength(Fighter x) => x.Level + (x.Fusion >= 0 ? 1 : 0);

        // Quick moves most of the time. The big one needs a few quick ones first.
        private static int Pick(ref Dice dice, Fighter who, ref int sinceBig)
        {
            bool big = ++sinceBig > 2 && dice.Next() < .5f;
            if (big) sinceBig = 0;
            bool other = who.Fusion >= 0 && dice.Next() < .5f;
            return (big ? 2 : dice.Next() < .5f ? 0 : 1) + (other ? 3 : 0);
        }

        // The complete duel, worked out before it starts. Levels help a little, luck decides a lot.
        public static List<Blow> Script(int seed, Fighter a, Fighter b)
        {
            var dice = new Dice(seed);
            float edge = Mathf.Clamp((Strength(a) - Strength(b)) * .011f, -.12f, .12f);
            var left = new[] { 100, 100 };
            var since = new int[2];
            float when = Intro;
            int turn = dice.Next() < .5f + edge * .5f ? 0 : 1;
            var list = new List<Blow>();
            while (left[0] > 0 && left[1] > 0 && list.Count < MostBlows)
            {
                float better = turn == 0 ? edge : -edge;
                var who = turn == 0 ? a : b;
                int move = Pick(ref dice, who, ref since[turn]);
                bool big = move % 3 == 2, dodged = dice.Next() < (big ? .13f : .19f) - better * .3f;
                int damage = dodged ? 0 : Mathf.RoundToInt((big ? 24 + 13 * dice.Next() : 9 + 8 * dice.Next()) * (1 + better));
                left[1 - turn] = Mathf.Max(0, left[1 - turn] - damage);
                list.Add(new Blow { When = when, From = turn, To = 1 - turn, Move = move, Dodged = dodged ? 1 << 1 - turn : 0, Left = (int[])left.Clone() });
                when += Moves.Get(who, move).Length + .10f + .45f * dice.Next();
                // A dodge often opens the door for an answer.
                if (dice.Next() < (dodged ? .95f : .80f)) turn = 1 - turn;
            }
            return list;
        }

        // Up to four pets against a giant, which is always the last fighter. The pets attack almost at the same time.
        public static List<Blow> Script(int seed, IReadOnlyList<Fighter> team, Fighter giant)
        {
            var dice = new Dice(seed);
            int n = team.Count, boss = n;
            var left = new int[n + 1];
            for (int i = 0; i <= n; i++) left[i] = 100;
            var since = new int[n];
            var list = new List<Blow>();
            float when = Intro + .8f, share = n switch { 1 => 1.2f, 2 => .95f, 3 => .60f, _ => .46f };
            float health = 100;
            bool Up()
            {
                for (int i = 0; i < n; i++) if (left[i] > 0) return true;
                return false;
            }
            for (int round = 0; health > 0 && Up() && list.Count < MostBlows; round++)
            {
                float ends = when;
                // Alone, a pet gets two attacks for every one of the giant.
                for (int k = 0; k < (n == 1 ? 2 : n) && health > 0; k++)
                {
                    int i = n == 1 ? 0 : (k + round) % n;
                    if (left[i] <= 0) continue;
                    int move = Pick(ref dice, team[i], ref since[i]);
                    bool missed = dice.Next() < .08f;
                    if (!missed) health -= (move % 3 == 2 ? 11 + 5 * dice.Next() : 5 + 3 * dice.Next()) * share * (1 + .025f * Strength(team[i]));
                    left[boss] = Mathf.Max(0, Mathf.CeilToInt(health));
                    list.Add(new Blow { When = when, From = i, To = boss, Move = move, Dodged = missed ? 1 << boss : 0, Left = (int[])left.Clone() });
                    float done = when + Moves.Get(team[i], move).Length;
                    ends = Mathf.Max(ends, done);
                    when = n == 1 ? done + .2f : when + .75f + .3f * dice.Next();
                }
                when = ends + .25f;
                if (health <= 0) break;
                int answer = (int)(dice.Next() * 3), target = -1, dodges = 0;
                if (answer == 1)
                {
                    int skip = (int)(dice.Next() * n);
                    for (int i = 0; i < n && target < 0; i++) if (left[(i + skip) % n] > 0) target = (i + skip) % n;
                }
                for (int i = 0; i < n; i++)
                {
                    float luck = dice.Next(), hard = dice.Next();
                    if (left[i] <= 0 || target >= 0 && target != i) continue;
                    if (luck < .30f + .012f * Strength(team[i])) dodges |= 1 << i;
                    else left[i] = Mathf.Max(0, left[i] - Mathf.RoundToInt((answer == 1 ? 30 : 17) + 10 * hard));
                }
                list.Add(new Blow { When = when, From = boss, To = target, Move = answer, Dodged = dodges, Left = (int[])left.Clone() });
                when += Moves.BossMoves[answer].Length + .2f + .3f * dice.Next();
            }
            return list;
        }

        // ---- the show
        private sealed class Fly
        {
            public Shot Kind;
            public Dancer By, To;
            public Vector3 From, Aim;
            public float Age, Wait, Seconds, Bend, Rise, Size, Angle, NextTrail;
            public Transform Core, Glow;
        }

        // A part that is only seen while a move asks for it in every frame.
        private sealed class Prop
        {
            public Transform Place;
            public Renderer Skin;
            public int Frame;
        }

        private readonly Dancer[] all;
        private readonly bool boss;
        private readonly bool[] owned;
        private readonly List<Blow> blows;
        private readonly Vector3 center;
        private readonly GameObject root;
        private readonly Transform[] bars, fills;
        private readonly List<Fly> flying = new();
        private readonly Stack<(Transform, Transform)> spare = new();
        private readonly Dictionary<string, Prop> props = new();
        private readonly Blow[] running;
        private readonly int[] starts;
        private readonly float end;
        private int next, stage, frame;
        private float clock;

        public bool Involves(Pet pet) => Array.Exists(all, x => x.Pet == pet);
        public bool FirstWins { get; }
        public bool Boss => boss;
        public IReadOnlyList<Dancer> Fighters => all;
        public float Clock => clock;

        public Battle(IReadOnlyList<Pet> pets, IReadOnlyList<Fighter> cards, int seed, Vector3 place, float angle, bool giant, params int[] own)
        {
            boss = giant;
            center = place;
            int n = pets.Count;
            all = new Dancer[n];
            owned = new bool[n];
            running = new Blow[n];
            starts = new int[n];
            foreach (int i in own) owned[i] = true;
            if (giant)
            {
                var team = new List<Fighter>(cards);
                team.RemoveAt(n - 1);
                blows = Script(seed, team, cards[n - 1]);
                FirstWins = blows[^1].Left[n - 1] <= 0;
            }
            else
            {
                blows = Script(seed, cards[0], cards[1]);
                FirstWins = blows[^1].Left[1] <= 0;
            }
            var last = blows[^1];
            end = last.When + (giant && last.From == n - 1 ? Moves.BossMoves[last.Move].Length : Moves.Get(cards[last.From], last.Move).Length) + .9f;
            root = new GameObject("Pet battle");
            Object.DontDestroyOnLoad(root);
            bars = new Transform[n];
            fills = new Transform[n];
            var axis = Quaternion.Euler(0, angle, 0) * Vector3.forward;
            for (int i = 0; i < n; i++)
            {
                bool big = giant && i == n - 1;
                var spot = big ? center : giant ? center + Quaternion.Euler(0, angle + 180 + (i - (n - 2) / 2f) * 42, 0) * Vector3.forward * (pets[n - 1].Wide + 1.7f) : center + axis * (i == 0 ? -1.35f : 1.35f);
                all[i] = new Dancer
                {
                    Pet = pets[i], Card = cards[i], Index = i, Boss = big, At = spot, From = spot, Side = i % 2 == 0 ? 1 : -1,
                    Girth = Mathf.Max(.2f, pets[i].Wide), Tall = pets[i].Tall, Facing = big ? -axis : (center - spot).normalized
                };
                if (big || giant) continue;
                all[i].Facing = i == 0 ? axis : -axis;
            }
            for (int i = 0; i < n; i++)
            {
                all[i].Foe = giant ? all[i == n - 1 ? 0 : n - 1] : all[1 - i];
                bars[i] = Piece("Bar", PetBody.Quad(), Effects.Glow("soft", new Color(0, 0, 0, 1)));
                fills[i] = Piece("Health", PetBody.Box(), PetBody.Tone(all[i].Boss ? new Color(1f, .16f, .20f) : giant || i == 0 ? new Color(.25f, .95f, .35f) : new Color(1f, .55f, .15f)));
                pets[i].EnterFight(all[i].At, all[i].Foe.At);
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

        private static bool Mine(Dancer x) => !x.Pet.Remote;

        // False when the fight is over and everyone may go home.
        public bool Tick()
        {
            frame++;
            for (int i = 0; i < all.Length; i++)
                // A rival that belongs to this fight. Nobody else moves it.
                if (owned[i] && !all[i].Pet.Tick()) return false;
            foreach (var one in all) if (!one.Pet.Fighting) return false;
            var player = QuestGame.Current;
            var head = player ? QuestGame.Head(player) : null;
            if (!head) return false;
            float dt = Mathf.Min(Time.deltaTime, .05f) * Sparks.Rate;
            float before = clock;
            clock += dt;
            bool Now(float moment) => before < moment && clock >= moment;

            // Hello, growl, go.
            if (Now(1.35f)) all[0].Pet.Shout("fight");
            if (Now(2.05f)) all[^1].Pet.Shout("fight");
            if (Now(.3f) && boss) Sign.Above(Sign.Text.Boss, new Color(1f, .35f, .3f), all[^1].Pet.Body, all[^1].Tall + .5f, 2.4f, .30f);
            while (next < blows.Count && clock >= blows[next].When) Begin(blows[next++]);
            foreach (var one in all)
            {
                Move(one, dt);
                one.Facing.y = 0;
                one.Facing = one.Facing.sqrMagnitude > .0001f ? one.Facing.normalized : one.Way;
            }
            Shots(dt, head.rotation);
            foreach (var one in all)
            {
                one.Act.At = one.At;
                one.Act.Lift = one.Lift;
                one.Act.Facing = one.Facing;
                one.Act.Flash = clock < one.FlashUntil;
                one.Pet.Perform(one.Act);
            }
            Bars(head.rotation);
            foreach (var prop in props.Values)
                if (prop.Frame != frame && prop.Place.localScale != Vector3.zero) prop.Place.localScale = Vector3.zero;
            if (stage == 0 && clock > end) Finish();
            return clock < end + 5.5f;
        }

        private void Finish()
        {
            stage = 1;
            int mine = Array.FindIndex(all, Mine);
            for (int i = 0; i < all.Length; i++)
            {
                bool won = boss ? FirstWins != all[i].Boss : FirstWins == (i == 0);
                all[i].Down &= !won;
                if (won) all[i].Pet.Win(boss ? 10 : 6);
                else all[i].Pet.Lose();
                if (won) Sparks.Confetti(all[i].Middle + Vector3.up * all[i].Tall * .4f, Palette.Of(all[i].Card.Kind));
            }
            if (mine >= 0)
            {
                bool won = boss ? FirstWins : FirstWins == (mine == 0);
                Sparks.Sound(won ? "win" : "hum", all[mine].Middle, .8f);
                Sign.Above(boss ? FirstWins ? Sign.Text.BossDown : Sign.Text.BossWon : won ? Sign.Text.Win : Sign.Text.Close, won ? new Color(1f, .86f, .3f) : new Color(.7f, .8f, 1f), all[mine].Pet.Body, all[mine].Tall + .35f, 3.2f, boss ? .2f : .14f);
                Egg.Earn(won ? boss ? 8 : 4 : 2);
            }
        }

        private void Begin(Blow blow)
        {
            var one = all[blow.From];
            if (one.Down) return;
            running[blow.From] = blow;
            starts[blow.From] = 0;
            one.Move = blow.Move;
            one.Since = 0;
            one.From = one.At;
            one.Side = Random.value < .5f ? 1 : -1;
            one.HitFor = 0;
            if (blow.To >= 0) one.Foe = all[blow.To];
            else if (one.Boss)
                foreach (var other in all) if (!other.Boss && !other.Down) { one.Foe = other; break; }
            var way = one.Foe.At - one.At;
            way.y = 0;
            one.Way = way.sqrMagnitude > .01f ? way.normalized : one.Facing;
            one.Missed = blow.To >= 0 && (blow.Dodged >> blow.To & 1) != 0;
            one.Pet.Attack(Moves.Get(one).Big);
        }

        public IEnumerable<Dancer> Others(Dancer me)
        {
            foreach (var one in all) if (one != me && !one.Down) yield return one;
        }

        private void Move(Dancer me, float dt)
        {
            me.Act = new Act { Pace = 1 };
            if (stage == 1)
            {
                // It is over: the winner dances, the other one gets up again.
                if (me.Down && clock < end + 1.3f)
                {
                    Lie(me, dt);
                    return;
                }
                me.Lift = Mathf.MoveTowards(me.Lift, me.Rest, dt * 3);
                var look = QuestGame.Feet(QuestGame.Current) - me.At;
                look.y = 0;
                if (look.sqrMagnitude > .01f) me.Facing = Vector3.Slerp(me.Facing, look.normalized, Mathf.Clamp01(dt * 4));
                return;
            }
            if (me.Move >= 0)
            {
                float before = me.Since;
                me.Since += dt;
                var move = Moves.Get(me);
                var blow = running[me.Index];
                // Step aside just before it lands.
                if (before < move.Impacts[0] - .26f && me.Since >= move.Impacts[0] - .26f)
                    foreach (var other in Others(me))
                        if ((blow.Dodged >> other.Index & 1) != 0) Dodge(other, me);
                Moves.Play(me, before, me.Since, this);
                for (int i = 0; i < move.Impacts.Length; i++)
                    if (before < move.Impacts[i] && me.Since >= move.Impacts[i]) Impact(me, blow, i, move);
                if (me.Since < move.Length) return;
                me.Move = -1;
                me.From = me.At;
                me.Act.Hidden = false;
                me.TurnSide = clock + Random.Range(1.2f, 2.6f);
                return;
            }
            if (me.Down)
            {
                Lie(me, dt);
                return;
            }
            if (Time.time < me.HeldUntil)
            {
                // Caught by the black hole.
                me.At = Vector3.Lerp(me.At, new Vector3(me.HeldAt.x, me.At.y, me.HeldAt.z), dt * 5);
                me.Lift = Mathf.Lerp(me.Lift, me.HeldAt.y - me.At.y, dt * 5);
                me.LiftSpeed = 0;
                me.HitFor = .3f;
                me.Act.Clip = PetAnimator.Bump;
                me.Act.Pace = .5f;
                me.Act.Spin = clock * 420 % 360;
                me.Act.Roll = 24 * Mathf.Sin(clock * 5);
                return;
            }
            if (me.HitFor > 0 || me.Lift > me.Rest + .02f && clock > me.DodgeAt + .6f)
            {
                me.HitFor -= dt;
                me.At += me.Push * dt;
                me.Push *= Mathf.Exp(-4.2f * dt);
                me.LiftSpeed -= 13 * dt;
                me.Lift += me.LiftSpeed * dt;
                if (me.Lift <= me.Rest)
                {
                    if (me.LiftSpeed < -2.2f) Sparks.Dust(me.At, .6f);
                    me.Lift = me.Rest;
                    me.LiftSpeed = me.LiftSpeed < -2.2f ? -me.LiftSpeed * .32f : 0;
                }
                me.Act.Clip = me.Lift > me.Rest + .1f ? PetAnimator.Jump : PetAnimator.Bump;
                me.Act.Pitch = me.Boss ? -9 * Mathf.Clamp01(me.HitFor * 4) : me.Lift > me.Rest + .12f ? -200 * Mathf.Clamp01(me.Lift - me.Rest) : -22 * Mathf.Clamp01(me.HitFor * 4);
                return;
            }
            if (clock < me.DodgeAt + .55f)
            {
                Evade(me, (clock - me.DodgeAt) / .55f, dt);
                return;
            }
            Circle(me, dt);
        }

        // Never stands still: circles the other one, changes direction, comes closer and backs off, with little hops.
        private void Circle(Dancer me, float dt)
        {
            if (clock > me.TurnSide)
            {
                me.TurnSide = clock + Random.Range(1.1f, 2.6f);
                if (Random.value < .6f) me.Side = -me.Side;
            }
            var foe = me.Foe;
            if (!me.Boss && foe.Down)
                foreach (var other in Others(me)) if (other.Boss) foe = me.Foe = other;
            var from = me.At - foe.At;
            from.y = 0;
            float far = from.magnitude;
            from = far > .05f ? from / far : -me.Facing;
            Vector3 want;
            float speed;
            if (me.Boss)
            {
                want = center;
                speed = 1.1f;
            }
            else
            {
                float range = foe.Girth + me.Girth + 1.05f + .32f * Mathf.Sin(clock * 1.7f + me.Index * 2.4f);
                want = foe.At + Quaternion.Euler(0, me.Side * 48, 0) * from * range;
                // Teammates keep room between them.
                foreach (var mate in all)
                {
                    if (mate == me || mate == foe) continue;
                    var gap = me.At - mate.At;
                    gap.y = 0;
                    if (gap.sqrMagnitude < 1.1f) want += (gap.sqrMagnitude > .001f ? gap.normalized : Vector3.right) * .8f;
                }
                speed = clock < 1.9f ? 1.6f : 2.1f;
            }
            float limit = boss ? all[^1].Girth + 2.6f : 2.1f;
            var out_ = want - center;
            out_.y = 0;
            if (out_.magnitude > limit) want = center + out_.normalized * limit;
            var step = want - me.At;
            step.y = 0;
            // Both wait on their marks until the fight is on.
            if (clock < Intro - .5f && !me.Boss) step = Vector3.zero;
            var go = Vector3.ClampMagnitude(step * 4, speed) * dt;
            me.At += go;
            me.Act.Running = dt > 0 ? go.magnitude / dt : 0;
            me.Facing = Vector3.Slerp(me.Facing, -from, Mathf.Clamp01(dt * 9));
            float beat = (clock * 1.15f + me.Index * .5f) % 1;
            me.Lift = me.Rest + (me.Boss ? 0 : me.Flies ? .10f * Mathf.Sin(clock * 3 + me.Index) : beat < .32f && clock > Intro - .5f ? .13f * Mathf.Sin(beat / .32f * Mathf.PI) : 0);
        }

        private void Dodge(Dancer me, Dancer from)
        {
            if (me.Move >= 0) return;
            me.DodgeAt = clock;
            me.DodgeSide = Random.value < .5f ? 1 : -1;
            var way = me.At - from.At;
            way.y = 0;
            way = way.sqrMagnitude > .01f ? way.normalized : -me.Facing;
            me.Push = new Vector3(way.z, 0, -way.x) * me.DodgeSide;
            me.HitFor = 0;
            var tone = Palette.Of(me.Card.Kind);
            if (me.Card.Kind == 1) Moves.Blink(me.Middle, tone);
            else if (me.Card.Kind == 3)
            {
                // He does not run. He builds.
                var place = me.At - way * (me.Girth + .25f);
                for (int i = 0; i < 9; i++) Sparks.Add(Palette.Brick, place + new Vector3(way.z, 0, -way.x) * ((i % 3 - 1) * .2f) + Vector3.up * (.08f + i / 3 * .12f), Vector3.up * .1f, .75f, .20f, .9f, Sparks.Way.Solid);
                Sparks.Add(tone.Ring, place + Vector3.up * .3f, Vector3.zero, .4f, .5f, 1.9f);
                Sparks.Sound("hit2", place, .7f, .9f);
            }
            else Sparks.Sound("whoosh2", me.Middle, .5f, 1.3f);
        }

        // Every species gets out of the way like itself.
        private void Evade(Dancer me, float t, float dt)
        {
            float bump = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
            me.Act.Clip = PetAnimator.Jump;
            switch (me.Card.Kind)
            {
                case 0:
                    me.At += me.Push * (1.9f * dt);
                    me.Act.Roll = -me.DodgeSide * 360 * t;
                    me.Lift = me.Rest + .3f * bump;
                    break;
                case 1:
                    me.Act.Hidden = t < .45f;
                    if (me.Push != Vector3.zero && t >= .42f)
                    {
                        me.At += me.Push * 1.15f;
                        me.Push = Vector3.zero;
                        me.Act.Jump = true;
                        Moves.Blink(me.At + Vector3.up * .3f, Palette.Of(1));
                    }
                    break;
                case 2:
                    me.Lift = me.Rest + 1.25f * bump;
                    me.Act.Pitch = 360 * t;
                    break;
                case 3:
                    me.Act.Clip = PetAnimator.EmoteB;
                    me.Lift = me.Rest;
                    break;
                case 5:
                    me.Lift = me.Rest + 1.1f * bump;
                    me.At += me.Push * (.8f * dt);
                    me.Act.Roll = me.DodgeSide * -40 * bump;
                    break;
                default:
                    me.At += me.Push * (2.1f * dt);
                    me.Act.Pitch = 34 * bump;
                    me.Act.Squash = .25f * bump;
                    me.Lift = me.Rest;
                    break;
            }
            if (t > .97f) me.Lift = me.Rest;
        }

        private void Impact(Dancer me, Blow blow, int hit, Move move)
        {
            bool last = hit == move.Impacts.Length - 1;
            int order = 0;
            foreach (var other in all)
            {
                if (other == me || other.Down) continue;
                if (blow.To >= 0 ? other.Index != blow.To : other.Boss) continue;
                // Falling rocks come down one after the other.
                bool now = me.Boss && me.Move == 2 ? order++ % 3 == hit : true;
                if (!now) continue;
                bool final = last || me.Boss;
                if ((blow.Dodged >> other.Index & 1) == 0) Hurt(me, other, blow.Left[other.Index] <= 0, final, move, (hit + 1f) / move.Impacts.Length, blow.Left[other.Index] / 100f);
            }
        }

        private void Hurt(Dancer from, Dancer to, bool lethal, bool last, Move move, float part, float left)
        {
            bool knocked = lethal && last;
            float power = knocked ? 2 : last && move.Big ? 1.7f : last ? 1.1f : .7f;
            var way = to.At - from.At;
            way.y = 0;
            way = way.sqrMagnitude > .02f ? way.normalized : from.Facing;
            var tone = from.Tone;
            Sparks.Hit(tone, to.Middle - way * to.Girth * .6f, to.At.y, power * (to.Boss ? 1.5f : 1));
            Sparks.Sound("hit" + (move.Big || knocked ? 1 : Random.Range(2, 4)), to.Middle, Mathf.Min(1.2f, .55f + .3f * power), Random.Range(.92f, 1.1f));
            to.FlashUntil = clock + (last ? .07f : .045f);
            to.Health = last ? left : Mathf.Lerp(to.Health, left, part);
            if (Mine(from) || Mine(to)) QuestGame.Buzz(Mathf.Clamp01(.22f + .3f * power), knocked ? .35f : .05f + .06f * power);
            if (last) to.Pet.Struck(move.Big);
            // Whoever is in the middle of a move of its own keeps going. In a giant fight that happens often.
            if (to.Move < 0 || knocked)
            {
                float push = to.Boss ? .25f : knocked ? 4.6f : last ? move.Big ? 3.8f : 2.4f : .8f;
                to.Push = way * push;
                to.LiftSpeed = to.Boss ? 0 : knocked ? 4.4f : last && move.Big ? 3.8f : last ? 1.7f : .5f;
                to.HitFor = to.Boss ? .3f : last ? .5f : .28f;
                to.Lift = Mathf.Max(to.Lift, to.Rest + .01f);
                to.HeldUntil = -9;
            }
            if (!knocked) return;
            to.Down = true;
            to.Move = -1;
            to.DownSince = clock;
            // The last blow of the fight: everything slows down for a moment.
            bool over = next >= blows.Count;
            if (over)
            {
                Sparks.Slow(.22f, .95f);
                Sparks.Boom(tone, to.Middle, to.At.y, to.Boss ? 3.2f : 1.5f);
                Sparks.Sound("boom", to.Middle, 1.1f, .8f);
            }
            if (over || boss) Sign.At(Sign.Text.Knockout, new Color(1f, .4f, .3f), to.At + Vector3.up * (to.Tall + .4f), 1.9f, to.Boss ? .42f : .2f);
        }

        // Flies back, lands, and lies there with stars around its head.
        private void Lie(Dancer me, float dt)
        {
            me.At += me.Push * dt;
            me.Push *= Mathf.Exp(-2.6f * dt);
            me.LiftSpeed -= 11 * dt;
            me.Lift = Mathf.Max(0, me.Lift + me.LiftSpeed * dt);
            if (me.Lift <= 0)
            {
                if (me.LiftSpeed < -2)
                {
                    Sparks.Dust(me.At, me.Boss ? 3 : 1);
                    Sparks.Sound(me.Boss ? "stomp" : "hit1", me.At, .8f, .8f);
                }
                me.LiftSpeed = me.LiftSpeed < -2 ? -me.LiftSpeed * .35f : 0;
            }
            float since = clock - me.DownSince, fall = Mathf.Clamp01(since * (me.Boss ? 1.1f : 2.6f));
            me.Act.Clip = PetAnimator.Bump;
            me.Act.Pace = .15f;
            me.Act.Pitch = me.Boss ? 0 : -360 * Mathf.Clamp01(since * 1.7f);
            me.Act.Roll = 84 * fall * fall;
            if (since < .7f || (int)(since * 7) == (int)((since - dt) * 7)) return;
            float a = since * 4.2f;
            Sparks.Add(Palette.GoldStar, me.At + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * me.Girth * 1.1f + Vector3.up * (me.Girth * 1.6f + .15f), Vector3.zero, .6f, .07f * Mathf.Max(1, me.Girth * 2), .4f, Sparks.Way.Solid, 0, 0, 0, 260);
        }

        // ---- things that fly, and things that a move shows in every frame
        public void Shoot(Shot kind, Vector3 from, Dancer by, Dancer to, float seconds, float bend, float rise, float size, float wait = 0, float angle = 0)
        {
            if (flying.Count >= 14) return;
            var (core, glow) = spare.Count > 0 ? spare.Pop() : (Piece("Shot", PetBody.Quad(), Palette.Flash.Paint(1)), Piece("Shot glow", PetBody.Quad(), Palette.Flash.Paint(1)));
            var look = kind switch { Shot.Flame => Palette.Blue, Shot.Brick => Palette.Brick, Shot.Bomb => Palette.Bomb, Shot.Star => Palette.GoldStar, _ => Palette.Meteor };
            core.GetComponent<MeshFilter>().sharedMesh = look.Mesh;
            core.GetComponent<MeshRenderer>().sharedMaterial = look.Paint(1);
            glow.GetComponent<MeshRenderer>().sharedMaterial = (kind is Shot.Meteor or Shot.Bomb ? Palette.Fire : by.Tone.Soft).Paint(1);
            var way = to.At - by.At;
            way.y = 0;
            way = way.sqrMagnitude > .01f ? way.normalized : by.Facing;
            bool missed = by.Boss ? (running[by.Index].Dodged >> to.Index & 1) != 0 : by.Missed;
            flying.Add(new Fly
            {
                Kind = kind, By = by, To = missed ? null : to, From = from, Wait = wait, Seconds = seconds, Bend = bend, Rise = rise, Size = size, Angle = angle, Core = core, Glow = glow,
                // A miss goes on past the place where the other one was.
                Aim = to.At + (kind == Shot.Meteor ? new Vector3(way.z, 0, -way.x) * .35f : way * .8f) + Vector3.up * .1f
            });
        }

        private void Shots(float dt, Quaternion view)
        {
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                var one = flying[i];
                float before = one.Age;
                one.Age += dt;
                float q = (one.Age - one.Wait) / one.Seconds;
                var tone = one.By.Tone;
                Vector3 at;
                if (q < 0)
                {
                    // Waiting behind the one who throws, like a fan of flames.
                    float open = Mathf.Clamp01(one.Age * 3), a = (one.Angle + clock * 95) * Mathf.Deg2Rad;
                    var side = new Vector3(one.By.Facing.z, 0, -one.By.Facing.x);
                    at = one.By.Middle - one.By.Facing * .25f + (side * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * (.62f * open);
                    one.From = at;
                }
                else
                {
                    q = Mathf.Min(q, 1);
                    float go = one.Kind is Shot.Meteor or Shot.Flame ? q * q : q;
                    var aim = one.To != null ? one.To.Middle : one.Aim;
                    var way = aim - one.From;
                    var side = new Vector3(way.z, 0, -way.x).normalized;
                    at = Vector3.Lerp(one.From, aim, go) + (side * one.Bend + Vector3.up * one.Rise) * Mathf.Sin(q * Mathf.PI);
                }
                if (q >= 1)
                {
                    if (one.Kind == Shot.Meteor) Sparks.Boom(tone, at, one.By.At.y, one.Size * 2.4f);
                    else if (one.Kind == Shot.Brick) for (int k = 0; k < 4; k++) Sparks.Add(Palette.Brick, at, Random.onUnitSphere * 1.6f + Vector3.up * 1.4f, .8f, .08f, .5f, Sparks.Way.Solid, .3f, 8, 0, 600, 1, true, one.By.At.y);
                    else if (one.Kind != Shot.Bomb) Sparks.Burst(one.Kind == Shot.Flame ? Palette.Blue : tone.Star, at, 5, 1.7f, .32f, .13f);
                    one.Core.localScale = one.Glow.localScale = Vector3.zero;
                    spare.Push((one.Core, one.Glow));
                    flying.RemoveAt(i);
                    continue;
                }
                float grown = Mathf.Clamp01(one.Age * 6);
                one.Core.position = one.Glow.position = at;
                one.Core.rotation = one.Kind == Shot.Flame ? Quaternion.Euler(0, clock * 300, 0) : Quaternion.Euler(clock * 500, clock * 340, 0);
                one.Core.localScale = one.Size * grown * (one.Kind == Shot.Brick ? new Vector3(1.3f, .7f, .65f) : one.Kind == Shot.Flame ? new Vector3(.8f, 1.35f + .2f * Mathf.Sin(clock * 40 + i), .8f) : Vector3.one);
                one.Glow.rotation = view;
                one.Glow.localScale = Vector3.one * (one.Kind == Shot.Brick ? 0 : one.Size * 2.7f * grown);
                if (one.Age < one.NextTrail || q < 0) continue;
                one.NextTrail = one.Age + .035f;
                if (one.Kind == Shot.Meteor) Sparks.Add(Random.value < .5f ? Palette.Fire : Palette.Smoke, at, Vector3.up * .5f, .38f, one.Size * 1.5f);
                else Sparks.Add(one.Kind == Shot.Bomb ? Palette.Ember : one.Kind == Shot.Brick ? Palette.Dust : tone.Soft, at, Vector3.zero, .26f, one.Size * 1.2f);
            }
        }

        private Prop Shown(string name, Func<Mesh> mesh, Material paint)
        {
            if (!props.TryGetValue(name, out var prop))
            {
                var place = Piece(name, mesh(), paint);
                props[name] = prop = new Prop { Place = place, Skin = place.GetComponent<MeshRenderer>() };
            }
            if (prop.Skin.sharedMaterial != paint) prop.Skin.sharedMaterial = paint;
            prop.Frame = frame;
            return prop;
        }

        private static Quaternion View() => QuestGame.Head(QuestGame.Current).rotation;

        public void Wall(Vector3 place, Vector3 way, float built, bool visible, float t)
        {
            if (!visible) return;
            var turn = Quaternion.LookRotation(way);
            for (int i = 0; i < 20; i++)
            {
                float land = Mathf.Clamp01(built * 24 - i);
                if (land <= 0) continue;
                int row = i / 5;
                float x = (i % 5 - 2 + (row % 2) * .5f - .25f) * .235f;
                var brick = Shown("Brick " + i, PetBody.Box, Effects.Solid(6)).Place;
                brick.position = place + turn * new Vector3(x, .07f + row * .135f + (1 - land) * .5f, .02f * Mathf.Sin(t * 30 + i) * (built >= 1 ? 1 : 0));
                brick.rotation = turn * Quaternion.Euler((1 - land) * 90, 0, 0);
                brick.localScale = new Vector3(.222f, .124f, .12f);
            }
        }

        public void Charge(Vector3 at, Palette tone, float size)
        {
            var soft = Shown("Charge", PetBody.Quad, tone.Soft.Paint(1)).Place;
            var core = Shown("Charge core", PetBody.Quad, Palette.Flash.Paint(1)).Place;
            soft.position = core.position = at;
            soft.rotation = core.rotation = View();
            float beat = 1 + .14f * Mathf.Sin(clock * 34);
            soft.localScale = Vector3.one * (size * 2.2f * beat);
            core.localScale = Vector3.one * (size * .9f * beat);
        }

        public void Beam(Vector3 from, Vector3 to, Palette tone, float wide)
        {
            var way = to - from;
            var ahead = View() * Vector3.forward;
            var up = Vector3.Cross(ahead, way);
            if (up.sqrMagnitude < .0001f || wide <= 0) return;
            var turn = Quaternion.LookRotation(ahead, up);
            for (int i = 0; i < 2; i++)
            {
                var ray = Shown("Beam " + i, PetBody.Quad, (i == 0 ? tone.Beam : Palette.WhiteBeam).Paint(1)).Place;
                ray.position = (from + to) / 2 - ahead * (.02f * i);
                ray.rotation = turn;
                ray.localScale = new Vector3(way.magnitude + .1f, wide * (i == 0 ? 1.5f : .6f), 1);
            }
            var end_ = Shown("Beam end", PetBody.Quad, tone.Burst.Paint(1)).Place;
            end_.position = to - ahead * .05f;
            end_.rotation = View() * Quaternion.Euler(0, 0, clock * 500);
            end_.localScale = Vector3.one * (wide * 2.4f);
            Charge(from, tone, wide * .7f);
        }

        public void Hole(Vector3 at, Palette tone, float size, float t)
        {
            for (int i = 0; i < 2; i++)
            {
                var disc = Shown("Hole " + i, PetBody.Tile, tone.Swirl.Paint(1)).Place;
                disc.position = at + Vector3.up * (.03f * i);
                disc.rotation = Quaternion.Euler(14, 0, 8) * Quaternion.Euler(0, -t * (240 + 120 * i), 0);
                disc.localScale = new Vector3(size * (1 - .35f * i), 1, size * (1 - .35f * i));
            }
            var core = Shown("Hole core", PetBody.Sphere, PetBody.Tone(new Color(.03f, .01f, .06f))).Place;
            core.position = at;
            core.localScale = Vector3.one * (size * .24f);
            var rim = Shown("Hole rim", PetBody.Quad, tone.Ring.Paint(1)).Place;
            rim.position = at;
            rim.rotation = View();
            rim.localScale = Vector3.one * (size * .36f * (1 + .06f * Mathf.Sin(t * 20)));
        }

        // Felt in both hands. The view itself never shakes, that would make people sick.
        public void Shake(float power)
        {
            var player = QuestGame.Current;
            if (!player) return;
            float far = (QuestGame.Feet(player) - center).magnitude;
            if (far < 14) QuestGame.Buzz(Mathf.Clamp01(power * (1.1f - far / 14)), .3f);
        }

        private void Bars(Quaternion view)
        {
            float open = Mathf.Clamp01((clock - 1) * 2) * Mathf.Clamp01((end + 2 - clock) * 2);
            for (int i = 0; i < all.Length; i++)
            {
                var one = all[i];
                one.Shown = Mathf.MoveTowards(one.Shown, one.Health, Time.deltaTime * .8f);
                float big = one.Boss ? 2.6f : .62f;
                var above = one.At + Vector3.up * (one.Tall + (one.Boss ? .45f : .16f) + Mathf.Min(one.Lift, 1.3f));
                bars[i].position = above + view * Vector3.forward * .02f;
                fills[i].position = above - view * Vector3.right * (.25f * big * (1 - one.Shown));
                bars[i].rotation = fills[i].rotation = view;
                bars[i].localScale = new Vector3(.82f, .17f, 1) * (open * big);
                fills[i].localScale = new Vector3(Mathf.Max(.002f, .5f * one.Shown), .05f, .012f) * (open * big);
            }
        }

        public void End()
        {
            if (root) Object.Destroy(root);
            for (int i = 0; i < all.Length; i++)
                if (owned[i]) all[i].Pet.Destroy();
                else all[i].Pet.LeaveFight();
        }
    }
}
