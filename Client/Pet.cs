using System;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace PetModATT.Client
{
    internal sealed class PetKind
    {
        public string Name, File, Holder, ShowSound = "magic";
        public bool Hands;
        public Effects.Show Show;
        public Vector3 Hold;
        public Color Glow, Trail;
        public float Size = 1, TouchHeight = .46f, TouchLength = .03f, TouchRadius = .23f, Distance = .8f, HappySeconds = 3, VoiceHeight = .42f, Middle = .32f, Jump = .6f;
        public float Light = .2f, ShadowWidth = .42f, ShadowLength = .4f, StepLength = .34f, StepSide = .06f, StepSize = .16f;
        // What is heard with the two signature moves.
        public string First = "chat", Second = "chat";
        // Height at which it flies beside the player. Zero for pets that walk.
        public float Flies;

        public static readonly PetKind[] All =
        {
            new() { Name = "Cat", File = "cat", Holder = "head", Hold = new Vector3(0, -.075f, .165f), Show = Effects.Show.Stars, First = "happy", Second = "sleep",
                TouchHeight = .26f, TouchLength = .17f, TouchRadius = .21f, Distance = .7f, HappySeconds = 2.5f, VoiceHeight = .3f, Middle = .2f, Jump = .55f, ShadowLength = .62f,
                Glow = new Color(1f, .82f, .62f), Trail = new Color(1f, .74f, .15f), StepLength = .3f, StepSize = .13f },
            new() { Name = "Kitsune", File = "kitsune", Holder = "head", Hold = new Vector3(0, -.035f, .23f), Show = Effects.Show.Foxfire, First = "howl", Second = "hello",
                Size = .4f, TouchHeight = .42f, TouchLength = .3f, TouchRadius = .24f, Distance = .85f, HappySeconds = 1.8f, VoiceHeight = .5f, Middle = .34f, Jump = .75f, Light = .5f,
                ShadowWidth = .5f, ShadowLength = .95f, Glow = new Color(.55f, .86f, 1f), Trail = new Color(.15f, .75f, 1f), StepLength = .42f, StepSide = .07f },
            new() { Name = "Bunny Boy", File = "bunny", Holder = "hand.R", Hands = true, Hold = new Vector3(.0f, .02f, .07f), Show = Effects.Show.Hearts, First = "hello", Second = "happy",
                HappySeconds = 2.2f, Glow = new Color(.9f, .84f, 1f), Trail = new Color(1f, .45f, .8f), StepLength = .32f, StepSide = .055f, StepSize = .15f },
            new() { Name = "Donald Trump", File = "trump", Holder = "hand.R", Hands = true, Hold = new Vector3(.02f, .0f, .06f), Show = Effects.Show.Wall, ShowSound = "bricks", Second = "happy",
                HappySeconds = 4.5f, Jump = .5f, Glow = new Color(1f, .9f, .75f), Trail = new Color(1f, .22f, .18f) },
            new() { Name = "The Grump", File = "hero", Holder = "hand.R", Hands = true, Hold = new Vector3(.02f, .0f, .06f), Show = Effects.Show.Storm, ShowSound = "zap", First = "chat", Second = "laugh",
                HappySeconds = 5, Glow = new Color(.7f, 1f, .7f), Trail = new Color(.3f, 1f, .25f) },
            new() { Name = "Galaxy Dragon", File = "dragon", Holder = "head", Hold = new Vector3(0, -.07f, .15f), Show = Effects.Show.Galaxy, ShowSound = "cosmos", First = "roar", Second = "happy", Flies = 1.05f,
                TouchHeight = .20f, TouchLength = .16f, TouchRadius = .22f, Distance = .95f, HappySeconds = 2.4f, VoiceHeight = .3f, Middle = .2f, Jump = .5f, Light = .7f,
                ShadowWidth = .5f, ShadowLength = .6f, Glow = new Color(.72f, .45f, 1f), Trail = new Color(.72f, .42f, 1f), StepLength = .4f, StepSide = .04f, StepSize = .13f }
        };
    }

    internal enum Errand { None, Go, Visit, Fetch, Bring, Ask, Guard, Fight, Rest }

    // Built once and hidden between summons, so choosing an orb does not cause a hitch.
    internal sealed class Pet
    {
        private const float StepInterval = 1f / 36f;
        private const float SleepAfter = 10;
        // Extra tricks that build on existing clips.
        public const int ShowOff = 15, Special = 16, HighFive = 17, LastTrick = HighFive;
        public static readonly float[] Sizes = { 1, 1.7f, .55f };
        private static int serial;

        private readonly PetKind kind;
        private readonly GameObject root;
        private readonly Transform body, pivot, holder, arm, fore;
        private readonly Effects effects;
        private readonly Outfit outfit = new();
        private readonly Fusion fusion = new();
        private Effects partnerEffects;
        private int fused = -1;
        private bool mounted, restSleeps;
        private Vector3 enemy;
        private float lastHeight, shownAt;
        // Fights, races, entrances and high fives decide every step through an act.
        private Act act;
        private Vector3 stageCenter, stageShift;
        private float actedAt = -9, stageAt, floorY, runSpeed, enterAt, enterSince, grown;
        private bool staged, ran;
        private string greeting;
        private int noteLevel = 1, color, wantedColor;
        private readonly Aura aura;
        private Transform fiveHand;
        private string fiveSide;
        private Vector3 fiveFrom, fiveSpot, palmLast;
        private float fiveAt = -9, fiveNext, raisedFor, fiveHeight, fiveStart;
        private bool fist;
        // Water and what is left of it.
        private float wetAt, wetness, stepSplash, shakeAt = -9, shakeDrop;
        private PetNote? late;
        private readonly Memory memory;
        private readonly Senses senses;
        private readonly PetData data;
        private readonly Fit fit;
        private readonly int index;
        private readonly int id = ++serial;
        private readonly Renderer shadow;
        private readonly Carry carry = new();
        private readonly PetBody model;
        private readonly Light glow;
        private readonly PetMotion motion = new();
        private readonly Walker walker = new();
        private readonly Dictionary<long, float> met = new();
        private readonly Dictionary<string, int> lastLines = new();
        private Component owner, visitor;
        private Transform leftPalm, rightPalm;
        private Vector3 position, previous, destination, leftLast, rightLast, sleptAt;
        private Quaternion heading, previousHeading;
        private float lastStep, refreshHandsAt, probeAt, lastFrame, poseAt;
        private float stillFor, separatedFor, nextHappy, nextHello, nextSnore, happyUntil, side = 1;
        private bool touching, sleeping, following, arrived;
        private Errand errand;
        private Component item;
        private Vector3 goal;
        private float errandEnds, homeBy, stuckFor, trickAt, posedAt;
        private int trick, size, climbs;
        private float reach, chatterAt, showAt, lineAt, idleAt, meetAt, climbAt, waitAt, quietUntil, grabAt, offered, askedAt, goneAt, scaredUntil, moveAt, minuteAt, alarmAt, patrolAt, moreAt, comeUntil;
        private readonly List<(string About, float Until)> pending = new();
        private string lastFetched;
        private int lastMove = -1, sameFetches, chain;
        private bool strolling, secondMove;
        private bool riding, leftStep;
        private Vector3 lastPrint;

        public bool Visible { get; private set; }
        // Belongs to a friend. It follows them and obeys their notes.
        public bool Remote { get; set; }
        public bool Riding => riding;
        public bool Busy => errand != Errand.None;
        // Told whenever friends should hear about a change.
        public Action<PetNote> Changed;
        private float Scale => grown > 0 ? grown : Sizes[size];
        public int Level => Remote ? noteLevel : memory.Level;
        public string Title => $"{(color > 0 ? Rare.Names[color] + " " : "")}{Fusion.Name(index, fused) ?? kind.Name}  Lv {Level}";
        public int Color => wantedColor;
        public Transform Body => body;
        public bool Entering => enterAt > 0;
        // Room it takes up, from the middle to the side.
        public float Wide => kind.TouchRadius * 1.1f * Scale;
        public static Func<int, int, Material> CoatOf;
        // Starts painting a rare colour ahead of time.
        public static Action<int, int> Prepare;
        public int Kind => index;
        public int Fused => fused;
        public bool Mounted => mounted;
        public bool Alive => Visible && Exists;
        public Vector3 Position => body.position;
        public float Tall => kind.VoiceHeight * 1.7f * Scale;
        // Height in the air: its own wings, or those of the dragon it is fused with.
        private float Air => kind.Flies > 0 ? kind.Flies : fused == Dragon ? 1.05f : 0;
        private bool Flying => Air > 0 && !riding && !mounted;
        private const int Dragon = 5;
        // Where the player sits, and how large the pet grows to carry someone. Only pets on four legs can.
        private static readonly float[] SeatHeight = { .30f, .43f, 0, 0, 0, .285f }, MountSize = { 4, 2.7f, 0, 0, 0, 4.3f };
        public bool CanCarry => Air > 0 && MountSize[index] > 0;
        public static Func<int, PetData> GlowSkin;

        public Pet(PetKind kind, PetData data, Material coat, PetData glowSkin = null)
        {
            this.kind = kind;
            this.data = data;
            index = Array.IndexOf(PetKind.All, kind);
            fit = Fit.All[index];
            memory = Memory.Of(kind.File);
            senses = new Senses(memory);
            root = new GameObject("Pet Mod ATT - " + kind.Name);
            root.SetActive(false);
            Object.DontDestroyOnLoad(root);
            body = root.transform;
            pivot = new GameObject("Pivot").transform;
            pivot.SetParent(body, false);
            model = new PetBody(data, coat, pivot, kind.Size);
            if (glowSkin != null)
                try { model.AddGalaxy(glowSkin); }
                catch (Exception error) { MelonLogger.Warning("Pet Mod ATT | The galaxy stands still: " + error.GetBaseException().Message); }
            holder = model.Bone(kind.Holder);
            arm = model.Bone("arm.R");
            fore = model.Bone("fore.R");
            effects = new Effects(kind.Show, body);
            try { shadow = PetBody.Shadow(body, kind.ShadowWidth, kind.ShadowLength); }
            catch (Exception error) { MelonLogger.Warning("Pet Mod ATT | No ground shadow: " + error.GetBaseException().Message); }
            try { aura = new Aura(index, body); }
            catch (Exception error) { MelonLogger.Warning("Pet Mod ATT | No friendship glow: " + error.GetBaseException().Message); }

            var lamp = new GameObject("Glow");
            lamp.transform.SetParent(body, false);
            lamp.transform.localPosition = Vector3.up * .55f;
            glow = lamp.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = kind.Glow;
            glow.range = 2.6f;
            glow.intensity = kind.Light;
            glow.shadows = LightShadows.None;
        }

        // A pet that belongs to nobody appears at a place of its own.
        public void ShowAt(Component player, Vector3 place, Vector3 facing, int level)
        {
            Show(player);
            noteLevel = level;
            position = previous = destination = lastPrint = place;
            heading = previousHeading = Quaternion.LookRotation(facing.sqrMagnitude > .001f ? facing : Vector3.forward);
            walker.Place(place);
            body.position = place;
            body.rotation = heading;
            floorY = place.y;
            act.At = place;
            act.Facing = facing;
        }

        // A giant.
        public void Grow(float scale)
        {
            grown = scale;
            Resize();
        }

        public void Show(Component player)
        {
            if (staged) Unstage();
            owner = player;
            visitor = null;
            leftPalm = rightPalm = null;
            var facing = Flat(QuestGame.Head(owner).forward).normalized;
            if (facing.sqrMagnitude < .001f) facing = Vector3.forward;
            position = previous = destination = lastPrint = QuestGame.Feet(owner) + facing * 1.1f;
            walker.Owner = owner;
            walker.ForgetTrail();
            walker.Place(position);
            heading = previousHeading = Quaternion.LookRotation(-facing);
            body.position = position;
            body.rotation = heading;
            lastFrame = lastStep = Time.time;
            refreshHandsAt = probeAt = poseAt = 0;
            nextHappy = nextHello = 0;
            stillFor = separatedFor = 0;
            sleeping = following = riding = mounted = false;
            shownAt = Time.time;
            late = null;
            reach = 0;
            chatterAt = Time.time + Random.Range(12f, 22f);
            idleAt = Time.time + Random.Range(4f, 7f);
            lineAt = goneAt = 0;
            met.Clear();
            showAt = Time.time + Random.Range(18f, 36f);
            Finish();
            EndTrick();
            homeBy = 0;
            touching = true; // A hand already inside the pet does not count as petting.
            motion.Reset();
            model.Animator.Reset();
            model.Apply();
            size = Remote ? size : Mathf.Clamp((int)memory["size"], 0, Sizes.Length - 1);
            Resize();
            root.SetActive(true);
            Visible = true;
            pending.Clear();
            scaredUntil = moreAt = comeUntil = 0;
            sameFetches = chain = 0;
            minuteAt = Time.time + 60;
            // Out of sight until its entrance begins.
            enterAt = Time.time;
            enterSince = 0;
            enterHome = null;
            greeting = null;
            staged = ran = false;
            fiveAt = -9;
            fiveNext = Time.time + 3;
            raisedFor = wetness = 0;
            shakeAt = -9;
            floorY = position.y;
            act = new Act { At = position, Facing = -facing, Hidden = true };
            if (Remote) return;
            Wear((int)memory["color"]);
            // Still fused from last time.
            int partner = (int)memory["fusion"] - 1;
            if (partner != fused && partner < PetKind.All.Length) Fuse(partner < 0 ? fused : partner, false);
            // Something new to wear every time.
            Dress(Random.Range(1, 1000000));
            float away = memory["last seen"] > 0 ? Memory.Today - memory["last seen"] : 0;
            memory["summons"]++;
            memory["last seen"] = Memory.Today;
            if (memory["first seen"] == 0) memory["first seen"] = Memory.Today;
            greeting = away > .5f ? "back" : Random.value < .35f ? "outfit" : "hello";
            nextHello = Time.time + 3;
            Tell();
        }

        public void Hide()
        {
            Visible = false;
            Finish();
            effects.Stop();
            partnerEffects?.Stop();
            mounted = false;
            if (!Remote) memory["last seen"] = Memory.Today;
            if (root) root.SetActive(false);
        }

        public void Destroy()
        {
            Visible = false;
            carry.End();
            outfit.TakeOff();
            effects.Destroy();
            partnerEffects?.Destroy();
            fusion.TakeOff();
            PetSound.Forget(id);
            if (root) Object.Destroy(root);
        }

        public bool Exists => root;

        private float Near => kind.Distance * Mathf.Lerp(1, Scale, .6f);

        private static Vector3 Flat(Vector3 value)
        {
            value.y = 0;
            return value;
        }

        // A rare colour from an egg. It changes as soon as the picture is ready.
        public void Wear(int tone)
        {
            wantedColor = Mathf.Clamp(tone, 0, Rare.Count - 1);
            if (!Remote && !Rare.Has(kind.File, wantedColor)) wantedColor = 0;
            if (wantedColor > 0) Prepare?.Invoke(index, wantedColor);
            Repaint();
        }

        private void Repaint()
        {
            if (color == wantedColor || CoatOf == null || !Rare.Ready(index, wantedColor)) return;
            color = wantedColor;
            model.Paint(CoatOf(index, color));
            model.TintGalaxy(Rare.Glow[color], color > 0);
            aura?.Tint(color);
        }

        public void NextColor()
        {
            Wear(Rare.Next(kind.File, wantedColor));
            memory["color"] = wantedColor;
            effects.Alert();
            Sparks.Burst(new Look("spark", Rare.Glow[wantedColor]), body.position + Vector3.up * Tall * .5f, 12, 1.4f, .7f, .14f);
            Sparks.Sound("hatch", body.position, .4f, 1.4f);
            Tell();
        }

        public void Dress(int seed) => outfit.Wear(seed, fit, data, model, Fusion.Blocked(fused));

        // Becomes one with another kind, or two again.
        public void Fuse(int partner, bool show = true)
        {
            if (partner == index || partner == fused) partner = -1;
            if (partner < 0 && fused < 0) return;
            if (mounted) Mount(false);
            fusion.TakeOff();
            partnerEffects?.Stop();
            partnerEffects?.Destroy();
            partnerEffects = null;
            fused = partner;
            if (partner >= 0)
            {
                fusion.Put(partner, fit, data, model);
                partnerEffects = new Effects(PetKind.All[partner].Show, body);
            }
            if (kind.Flies == 0)
                try
                {
                    if (partner == Dragon && !model.HasGalaxy && GlowSkin != null) model.AddGalaxy(GlowSkin(index));
                    model.ShowGalaxy(partner == Dragon);
                }
                catch (Exception error) { MelonLogger.Warning("Pet Mod ATT | Fusion without the galaxy: " + error.GetBaseException().Message); }
            Dress(outfit.Seed);
            if (!Remote) memory["fusion"] = partner + 1;
            if (!show) return;
            PlayShow();
            Say("fuse", 1, true);
            Tell();
        }

        // Grows large and carries the player. The flight itself moves the player, the pet follows underneath.
        public void Mount(bool on)
        {
            if (mounted == on || on && !CanCarry) return;
            if (riding) Ride();
            if (errand != Errand.None) Finish();
            EndTrick();
            Wake();
            mounted = on;
            motion.Reset();
            effects.Alert();
            if (!on)
            {
                ToPlayer(owner);
                walker.Hover = 0;
            }
            else lastHeight = QuestGame.Feet(owner).y;
            Resize();
            if (shadow) shadow.enabled = !on;
            if (on) Say("fly", 1, true);
            Tell();
        }

        // ---- battles: the fight tells the pet what to do
        public void EnterFight(Vector3 spot, Vector3 other)
        {
            if (mounted) Mount(false);
            if (riding) Ride();
            float entering = enterAt;
            Finish();
            EndTrick();
            Wake();
            enterAt = entering;
            errand = Errand.Fight;
            goal = spot;
            enemy = other;
            stageCenter = (spot + other) / 2;
            stageCenter.y = spot.y;
            floorY = position.y;
            runSpeed = 4;
            ran = false;
        }

        public void LeaveFight()
        {
            if (errand != Errand.Fight || !Exists) return;
            EndTrick();
            Finish();
            // Hear what happened meanwhile, or tell it.
            if (late is { } note) Follow(note);
            late = null;
            Tell();
        }

        public bool Fighting => Alive && errand == Errand.Fight;

        // One frame of a fight.
        public void Perform(in Act next)
        {
            act = next;
            actedAt = Time.time;
        }

        // One moment of a race: where to be, where to look, how fast.
        public void Run(Vector3 to, Vector3 look, float speed, bool there = false)
        {
            goal = to;
            enemy = look;
            runSpeed = speed;
            ran = !there;
        }

        public void Shout(string about) => Say(about, 1, true);

        public void Attack(bool special)
        {
            if (special)
            {
                effects.Alert();
                partnerEffects?.Alert();
            }
            Say("attack", 1);
        }

        public void Light() => effects.Alert();

        public void Struck(bool hard) => Say("hit", hard ? 1 : .8f);

        public void Win(float friendship = 6)
        {
            PlayShow();
            StartClip(PetAnimator.Dance);
            Say("win", 1, true);
            if (Remote) return;
            memory["wins"]++;
            Grow_(friendship);
        }

        public void Lose()
        {
            StartClip(PetAnimator.Sit);
            Say("lose", 1, true);
            if (Remote) return;
            memory["losses"]++;
            // Trying hard counts too.
            Grow_(3);
        }

        public Fighter Card => new() { Kind = index, Fusion = fused, Level = Mathf.Clamp(Level, 1, 10), Outfit = outfit.Seed, Color = wantedColor };

        // Lives at the pet house: sleeps in the bed or sits on the porch, and is glad about visitors.
        public void Rest(Vector3 spot, Quaternion facing, bool inBed)
        {
            Finish();
            errand = Errand.Rest;
            goal = position = previous = spot;
            heading = previousHeading = facing;
            restSleeps = inBed;
            body.position = spot;
            body.rotation = facing;
        }

        private void Stand(float now, float dt)
        {
            Hands(now, dt);
            bool petted = now < happyUntil;
            if (errand == Errand.Rest)
            {
                position = goal;
                bool visited = QuestGame.Current && (QuestGame.Feet(QuestGame.Current) - goal).sqrMagnitude < 2.6f * 2.6f;
                bool asleep = !visited && !petted && (restSleeps || QuestGame.IsNight);
                if (sleeping && visited) Say("hello", .9f);
                sleeping = asleep;
                if (!asleep && trick == 0 && !petted) StartClip(PetAnimator.Sit);
                if (asleep && trick != 0) EndTrick();
                return;
            }
            var delta = Flat(goal - position);
            float far = delta.magnitude;
            walker.Hover = Air > 0 ? .35f : 0;
            // Something is in the way of a race: over it, so nobody is left behind.
            if (ran && (walker.Stuck > .8f || far > 5))
            {
                position = previous = goal;
                walker.Place(position);
                Sparks.Burst(Palette.Smoke, position + Vector3.up * .2f, 4, .8f, .4f, .25f);
                return;
            }
            var wish = far > .06f && (trick == 0 || ran) ? delta / far * Mathf.Min(runSpeed, far * 7) : Vector3.zero;
            walker.Position = position;
            walker.Move(wish, now, dt, goal.y, out var done);
            position = walker.Position;
            if (done.magnitude > .05f) motion.Moved(done.x, done.z, dt);
            else motion.StopPet();
            var facing = done.magnitude > .4f && far > .5f ? done : Flat(enemy - position);
            if (facing.sqrMagnitude > .001f) heading = Quaternion.RotateTowards(heading, Quaternion.LookRotation(facing), 540 * dt);
        }

        // The full state, so someone who just arrived understands it too.
        public PetNote Note(bool gone, int newTrick = 0) => new()
        {
            Kind = gone ? -1 : Array.IndexOf(PetKind.All, kind), Size = size, Riding = mounted ? 2 : riding ? 1 : 0, Fusion = fused, Errand = errand is Errand.Fight or Errand.Rest ? Errand.None : errand, Trick = newTrick, Outfit = outfit.Seed, Color = wantedColor, Level = Mathf.Clamp(Level, 1, 10),
            Player = errand is Errand.Visit or Errand.Ask && visitor ? QuestGame.Id(visitor) : 0,
            Point = errand is Errand.Fetch or Errand.Bring or Errand.Ask && item ? item.transform.position : goal
        };

        private void Tell(int newTrick = 0)
        {
            if (!Remote) Changed?.Invoke(Note(false, newTrick));
        }

        // Copies what a friend's pet is doing.
        public void Follow(PetNote note)
        {
            // A new level is celebrated with everyone who sees it.
            if (note.Level > noteLevel && Time.time - shownAt > 4) PlayShow();
            noteLevel = note.Level;
            if (note.Color != wantedColor) Wear(note.Color);
            if (note.Fusion != fused) Fuse(note.Fusion < 0 ? fused : note.Fusion, Time.time - shownAt > 2);
            if (note.Outfit != outfit.Seed) Dress(note.Outfit);
            // The fight decides until it is over.
            if (errand == Errand.Fight)
            {
                note.Trick = 0;
                late = note;
                return;
            }
            if (note.Size != size)
            {
                size = note.Size;
                Resize();
            }
            if (note.Riding == 1 != riding) Ride();
            if (note.Riding == 2 != mounted) Mount(note.Riding == 2);
            bool same = note.Errand == errand || note.Errand is Errand.Bring or Errand.Fetch && errand is Errand.Fetch or Errand.Bring;
            if (same && note.Errand == Errand.Visit) same = visitor && QuestGame.Id(visitor) == note.Player;
            if (same && note.Errand is (Errand.Go or Errand.Guard)) same = (goal - note.Point).sqrMagnitude < .5f;
            if (!same)
                switch (note.Errand)
                {
                    case Errand.None: Finish(); break;
                    case Errand.Go: Go(note.Point); break;
                    case Errand.Guard: Guard(note.Point); break;
                    case Errand.Visit:
                    case Errand.Ask:
                        foreach (var player in QuestGame.Everyone())
                            if (QuestGame.Id(player) == note.Player)
                            {
                                if (note.Errand == Errand.Visit) Visit(player);
                                else Ask(QuestGame.PickupNear(note.Point, 1.2f), player);
                                break;
                            }
                        break;
                    default:
                        var wanted = QuestGame.PickupNear(note.Point, 1.2f);
                        if (wanted) Fetch(wanted);
                        else Go(note.Point);
                        break;
                }
            if (note.Trick > 0) DoTrick(note.Trick);
        }

        // Asks a player for something they wear. Only their yes counts. Silence is a no.
        public void Ask(Component pickup, Component wearer)
        {
            if (!pickup || !wearer) return;
            Start(Errand.Ask, 40);
            visitor = wearer;
            item = pickup;
            askedAt = 0;
            motion.Reset();
            Tell();
        }

        public bool IsAsking(long player) => errand == Errand.Ask && visitor && QuestGame.Id(visitor) == player;

        public void Answer(bool yes)
        {
            if (errand != Errand.Ask) return;
            var wanted = item;
            if (!yes)
            {
                Finish();
                Say("wait", .9f);
                Tell();
                return;
            }
            // The wearer's own game lets the item go. Pick it up as soon as it is free.
            Fetch(wanted);
            Say("give", 1);
        }

        // Called home from any errand.
        public void ComeBack()
        {
            Finish();
            nextHello = 0;
            Hello();
            Tell();
        }

        // The player came back after loading or respawning.
        public void Rejoin(Component player)
        {
            owner = player;
            walker.Owner = player;
            leftPalm = rightPalm = null;
            goneAt = 0;
            Finish();
            ToPlayer(owner);
        }

        public void NextSize()
        {
            size = (size + 1) % Sizes.Length;
            memory["size"] = size;
            Resize();
            Hello();
            Tell();
        }

        private void Resize()
        {
            walker.Scale = Scale;
            body.localScale = Vector3.one * (grown > 0 ? grown : mounted ? MountSize[index] : riding ? .42f * Mathf.Min(Scale, 1.25f) : Scale);
        }

        public void Ride()
        {
            if (mounted) return;
            if (errand != Errand.None) Finish();
            EndTrick();
            Wake();
            riding = !riding;
            motion.Reset();
            if (!riding)
            {
                previous = position = destination = QuestGame.Feet(owner) + Flat(QuestGame.Head(owner).forward).normalized * .9f;
                walker.Place(position);
                body.position = position;
            }
            Resize();
            if (shadow) shadow.enabled = !riding;
            glow.enabled = !riding;
            Hello();
            Tell();
        }

        // Watches a place: walks around it, looks outwards and warns about anyone who comes near.
        public void Guard(Vector3? place = null)
        {
            var at = place ?? position;
            Start(Errand.Guard, 0);
            goal = destination = at;
            patrolAt = Time.time + 3;
            alarmAt = Time.time + 3;
            motion.Reset();
            Tell();
        }

        public bool Guarding => errand == Errand.Guard;

        // Stays with that player until called back.
        public void Visit(Component player)
        {
            Start(Errand.Visit, 0);
            visitor = player;
            motion.Reset();
            Tell();
        }

        public void Go(Vector3 point)
        {
            Start(Errand.Go, 40);
            goal = point;
            Tell();
        }

        public void Fetch(Component pickup)
        {
            Start(Errand.Fetch, 25);
            item = pickup;
            goal = pickup.transform.position;
            Tell();
        }

        private void Start(Errand what, float seconds)
        {
            if (riding) Ride();
            Finish();
            EndTrick();
            Wake();
            errand = what;
            errandEnds = Time.time + seconds;
            happyUntil = 0;
            Say(what == Errand.Fetch ? chain > 0 ? "more" : "fetch" : what == Errand.Guard ? "guard" : what == Errand.Visit ? "meet" : "hello", 1, true);
        }

        // Ends any errand. The pet then has time to run home before it is brought back.
        private void Finish()
        {
            enterAt = 0;
            fiveAt = -9;
            carry.End();
            errand = Errand.None;
            offered = grabAt = 0;
            strolling = false;
            visitor = item = null;
            arrived = false;
            stuckFor = separatedFor = 0;
            homeBy = Time.time + 14;
            following = true;
        }

        public void DoTrick(int clip)
        {
            if (errand is Errand.Go or Errand.Fetch or Errand.Ask) Finish();
            EndTrick();
            Wake();
            enterAt = 0;
            if (clip == HighFive)
            {
                // Only friends' pets are told to do this. The own pet sees the raised hand itself.
                if (Remote) Five(Raised(owner, out fiveSide), false);
                return;
            }
            Tell(clip);
            if (!Remote) Grow_(.4f);
            if (clip == ShowOff)
            {
                PlayShow();
                return;
            }
            motion.StopPet();
            happyUntil = 0;
            if (clip == Special) SignatureMove();
            else
            {
                StartClip(clip);
                Say(clip == PetAnimator.Sit ? "happy" : clip == PetAnimator.Dance ? "chat" : "hello", .9f);
            }
        }

        // Being petted is a reward: more friendship, and the last move was clearly a good one.
        private void Petted(float now)
        {
            if (lastMove >= 0 && now - moveAt < 14)
            {
                memory.Liked(lastMove, .5f);
                lastMove = -1;
            }
            Grow_(1.5f);
        }

        // More friendship. Now and then that means a new level.
        private void Grow_(float amount)
        {
            if (Remote || !memory.Bond(amount)) return;
            PlayShow();
            Say("level", 1, true);
            Celebrate();
            Egg.Earn(6);
            Changed?.Invoke(Note(false));
        }

        private void Celebrate()
        {
            var tone = Palette.Of(index);
            var at = body.position;
            for (int i = 0; i < 4; i++) Sparks.Add(i % 2 == 0 ? tone.Ring : Palette.Of(0).Ring, at + Vector3.up * (.04f + .22f * i), Vector3.up * .5f, .9f + .1f * i, .45f, 3, Sparks.Way.Flat);
            Sparks.Confetti(at + Vector3.up * Tall * .6f, tone);
            Sparks.Sound("win", at, .7f, 1.1f);
            Sign.Above(memory.Level >= Memory.Highest ? Sign.Text.MaxLevel : Sign.Text.Level, new Color(1f, .9f, .35f), body, Tall + .3f, 3, .13f);
            QuestGame.Buzz(.4f, .2f);
        }

        // Fetching the same kind of thing twice means the player collects it. Then the pet looks for more by itself.
        private void Delivered(Component pickup)
        {
            if (Remote) return;
            Grow_(2);
            string name = pickup ? Senses.Tidy(pickup.gameObject.name) : null;
            sameFetches = name != null && name == lastFetched ? sameFetches + 1 : 1;
            lastFetched = name;
            moreAt = sameFetches >= 2 && chain < 6 ? Time.time + 1.6f : 0;
        }

        private void LookForMore(float now)
        {
            moreAt = 0;
            var next = QuestGame.PickupNear(QuestGame.Feet(owner), 14, x => QuestGame.IsFree(x) && !QuestGame.Slot(x) && Senses.Tidy(x.gameObject.name) == lastFetched);
            if (!next) return;
            chain++;
            Fetch(next);
        }

        // Moves the player liked before come more often.
        private int Favourite()
        {
            float a = memory.Taste(PetAnimator.EmoteA), b = memory.Taste(PetAnimator.EmoteB), c = memory.Taste(PetAnimator.Dance) * .35f;
            float pick = Random.value * (a + b + c);
            return pick < a ? PetAnimator.EmoteA : pick < a + b ? PetAnimator.EmoteB : PetAnimator.Dance;
        }

        // Each pet has two moves of its own and alternates between them.
        private void SignatureMove()
        {
            secondMove = !secondMove;
            StartClip(secondMove ? PetAnimator.EmoteB : PetAnimator.EmoteA);
            Say(secondMove ? kind.Second : kind.First, .9f);
        }

        private void StartClip(int clip)
        {
            EndTrick();
            trick = clip;
            trickAt = Time.time;
            if (clip is PetAnimator.EmoteA or PetAnimator.EmoteB or PetAnimator.Dance or PetAnimator.Spin or PetAnimator.Flip)
            {
                lastMove = clip;
                moveAt = trickAt;
            }
        }

        private void PlayShow()
        {
            effects.Play();
            if (partnerEffects != null)
            {
                partnerEffects.Play();
                PetSound.Play(id, PetKind.All[fused].ShowSound, .5f);
            }
            showAt = Time.time + Random.Range(30f, 60f);
            PetSound.Play(id, kind.ShowSound, .7f);
            lineAt = kind.Hands ? Time.time + .9f : 0;
            if (trick == 0 && motion.PetSpeed < .3f && !riding) StartClip(secondMove ? PetAnimator.EmoteB : PetAnimator.EmoteA);
        }

        private void EndTrick()
        {
            trick = 0;
            pivot.localPosition = Vector3.zero;
            pivot.localRotation = Quaternion.identity;
            if (shadow) shadow.transform.localScale = new Vector3(kind.ShadowWidth, 1, kind.ShadowLength);
        }

        private void TrickPose(float now)
        {
            float time = now - trickAt, height, turn;
            if (trick == PetAnimator.Sit)
            {
                if (time > 14) EndTrick();
                return;
            }
            // Moves that are complete in the animation itself.
            if (trick is PetAnimator.EmoteA or PetAnimator.EmoteB or PetAnimator.Bump or PetAnimator.Grab or PetAnimator.Offer)
            {
                float length = model.Animator.Seconds(trick);
                if (time > (trick == PetAnimator.Offer ? 2.2f : length - .1f)) EndTrick();
                return;
            }
            Vector3 middle = Vector3.zero;
            Quaternion rotation;
            if (trick == PetAnimator.Dance)
            {
                if (time > 10) { EndTrick(); return; }
                // A slow turn left and right, with one full turn in the middle.
                rotation = Quaternion.Euler(0, 24 * Mathf.Sin(time * 1.6f) + (time is > 4.5f and < 5.5f ? 360 * (time - 4.5f) : 0), 0);
                height = 0;
            }
            else if (trick == PetAnimator.Spin)
            {
                float t = time / 1.7f;
                if (t >= 1) { EndTrick(); return; }
                turn = t * t * (3 - 2 * t);
                rotation = Quaternion.AngleAxis(720 * turn, Vector3.up);
                height = .06f * Mathf.Abs(Mathf.Sin(t * Mathf.PI * 4));
            }
            else
            {
                float t = time / 1.15f;
                if (t >= 1) { EndTrick(); return; }
                // Crouch, leap, one full turn backwards, land.
                float air = Mathf.Clamp01((t - .18f) / .66f);
                turn = air * air * (3 - 2 * air);
                rotation = Quaternion.AngleAxis(-360 * turn, Vector3.right);
                height = 4 * air * (1 - air) * kind.Jump;
                middle = Vector3.up * kind.Middle;
            }
            pivot.localRotation = rotation;
            pivot.localPosition = middle - rotation * middle + Vector3.up * height;
            if (shadow) shadow.transform.localScale = new Vector3(kind.ShadowWidth, 1, kind.ShadowLength) * (1 - .5f * Mathf.Clamp01(height));
        }

        // The item waits in the air in front of the player. Closing any empty hand takes it.
        public bool IsOffering => errand == Errand.Bring && offered > 0;

        public bool Take(object interactor)
        {
            if (!IsOffering || Time.time - offered < .25f) return false;
            var pickup = carry.Item;
            if (QuestGame.IsHolding(interactor) || !QuestGame.IsFree(pickup)) return false;
            carry.Show();
            if (!QuestGame.Grab(interactor, pickup))
            {
                // The game said no for now. Keep offering, so nothing is lost.
                carry.Hide();
                return false;
            }
            Finish();
            Tell();
            happyUntil = Time.time + 1.5f;
            Say("happy", 1);
            Delivered(pickup);
            return true;
        }

        private Vector3 InFrontOf(Component player)
        {
            var head = QuestGame.Head(player);
            var forward = Flat(head.forward).normalized;
            return head.position + forward * .42f + new Vector3(forward.z, 0, -forward.x) * .14f + Vector3.down * .36f;
        }

        public bool Tick()
        {
            float now = Time.time;
            if (!root) return false;
            bool ready = owner && QuestGame.Current && QuestGame.Head(QuestGame.Current) && QuestGame.Head(owner) && (Remote || owner == QuestGame.Current);
            if (!ready || now - lastStep >= StepInterval)
            {
                if (!owner || !Remote && owner != QuestGame.Current || !QuestGame.Current || !QuestGame.Head(owner))
                {
                    // Loading or respawning. Wait a while before giving up.
                    if (goneAt == 0) goneAt = now;
                    if (Remote ? !owner || now - goneAt > 10 : now - goneAt > 60) return false;
                    if (!Remote && QuestGame.Current && QuestGame.Head(QuestGame.Current)) Rejoin(QuestGame.Current);
                    else return true;
                }
                goneAt = 0;
                float dt = now - lastStep;
                lastStep = now;
                previous = position;
                previousHeading = heading;
                if (mounted)
                {
                    var under = QuestGame.Feet(owner);
                    motion.Observe(under.x, under.z, dt);
                    previous = position = body.position;
                    previousHeading = heading = body.rotation;
                }
                else if (staged) previous = position;
                else if (errand is Errand.Fight or Errand.Rest) Stand(now, dt);
                else if (riding) Sit(now, dt);
                else Simulate(now, dt);
                if (staged && errand != Errand.Fight) { /* Busy with a high five or its entrance. */ }
                else if (errand is not (Errand.Fight or Errand.Rest) && !mounted) Moments(now);
                else if (pending.Count > 0 && now >= quietUntil)
                {
                    string about = pending[0].About;
                    pending.RemoveAt(0);
                    Say(about, 1);
                }
            }
            if (goneAt > 0) return true;
            float blend = Mathf.Clamp01((now - lastStep) / StepInterval), frame = Mathf.Min(now - lastFrame, .1f);
            if (color != wantedColor) Repaint();
            bool wasStaged = staged;
            staged = Direct(now, frame);
            if (wasStaged && !staged) Unstage();
            if (staged) Stage(now, frame);
            else if (mounted)
            {
                // Under the player: turn into the flight, lean with climbs and dives.
                var way = new Vector3(motion.VelocityX, 0, motion.VelocityZ);
                var want = way.sqrMagnitude > 1 ? way : Flat(body.forward);
                float climb = Mathf.Clamp((QuestGame.Feet(owner).y - lastHeight) / Mathf.Max(Time.deltaTime, .001f), -6, 6);
                lastHeight = QuestGame.Feet(owner).y;
                var turn = Quaternion.LookRotation(want) * Quaternion.Euler(-climb * 4, 0, 0);
                body.rotation = Quaternion.Slerp(body.rotation, turn, Mathf.Clamp01(Time.deltaTime * 2.6f));
                body.position = QuestGame.Feet(owner) + Vector3.up * .32f - body.up * (SeatHeight[index] * MountSize[index]);
            }
            else if (riding)
            {
                // On the shoulder: move with the head every frame, turn with it softly.
                var head = QuestGame.Head(owner);
                var forward = Flat(head.forward);
                var facing = forward.sqrMagnitude > .01f ? Quaternion.LookRotation(forward) : body.rotation;
                body.rotation = Quaternion.Slerp(body.rotation, facing, Mathf.Clamp01(Time.deltaTime * 6));
                body.position = head.position + body.rotation * new Vector3(.23f, -.25f, -.03f);
            }
            else
            {
                if (previous != position) body.position = Vector3.Lerp(previous, position, blend);
                if (previousHeading != heading) body.rotation = Quaternion.Slerp(previousHeading, heading, blend);
            }

            lastFrame = now;
            if (trick > 0 && !staged) TrickPose(now);
            int clip = staged ? act.Clip > 0 ? act.Clip : errand == Errand.Fight && trick is PetAnimator.Dance or PetAnimator.Sit ? trick : 0 : mounted ? 0 : walker.Hopping && !riding ? PetAnimator.Jump : riding && trick == 0 && now >= happyUntil ? PetAnimator.Sit : trick;
            if (walker.Hopping) model.Animator.SetPhase(PetAnimator.Jump, Mathf.Min(walker.HopPhase, .98f));
            // A bigger pet takes longer steps.
            if (staged) model.Animator.Advance(frame * act.Pace * Sparks.Rate, act.Running / Mathf.Max(.3f, Scale) * (Air > 0 && kind.Flies == 0 ? .4f : 1), false, false, clip);
            else model.Animator.Advance(frame, mounted ? .3f + motion.Speed * .28f : motion.PetSpeed / Scale * (Air > 0 && kind.Flies == 0 ? .4f : 1), now < happyUntil && !walker.Hopping, sleeping, clip);
            var view = QuestGame.Head(QuestGame.Current).rotation;
            effects.Tick(view);
            partnerEffects?.Tick(view);
            fusion.Tick(now, mounted ? motion.Speed : motion.PetSpeed, mounted || Flying && walker.Altitude > .15f);
            // Every friendship level makes the trail a little brighter.
            if (Air > 0 || Level >= 5) effects.Trail(body.position + Vector3.up * kind.Middle * Scale, staged ? act.Hidden ? 0 : act.Running : mounted ? motion.Speed : motion.PetSpeed, (mounted ? 3 : Mathf.Min(Scale, 2)) * (Level >= 5 ? 1 + .09f * (Level - 4) : 1), view);
            aura?.Tick(staged && act.Hidden || grown > 0 ? 0 : Level, senses.Night && !mounted && !(staged && act.Hidden), sleeping || riding || errand is Errand.Fight or Errand.Rest, kind.Middle, staged ? act.Lift : Air > 0 && !mounted ? walker.Altitude : 0, frame, view);
            outfit.Tick(motion.PetSpeed, frame);
            model.MoveGalaxy(now);
            // Shows and alarms light up the surroundings.
            glow.range = 2.6f + effects.Light;
            if (effects.Light > 0) glow.intensity = Mathf.Max(glow.intensity, effects.Light * .55f);
            if (staged && shadow)
            {
                shadow.enabled = !act.Hidden;
                shadow.transform.localPosition = new Vector3(0, .012f - act.Lift / Mathf.Max(body.localScale.x, .1f), 0);
                shadow.transform.localScale = new Vector3(kind.ShadowWidth, 1, kind.ShadowLength) * (1 - .55f * Mathf.Clamp01(act.Lift / 2));
            }
            else if (shadow && Air > 0 && !mounted)
            {
                shadow.transform.localPosition = new Vector3(0, .012f - walker.Altitude / Mathf.Max(body.localScale.x, .1f), 0);
                if (trick == 0) shadow.transform.localScale = new Vector3(kind.ShadowWidth, 1, kind.ShadowLength) * (1 - .35f * Mathf.Clamp01(walker.Altitude));
            }
            // Resting poses change slowly and need fewer updates.
            if (staged || mounted || motion.PetSpeed > .12f || trick > PetAnimator.Sit || walker.Hopping || now >= poseAt)
            {
                model.Apply();
                var watched = errand is Errand.Fetch or Errand.Ask && item ? item.transform.position : LookTarget(now);
                float interest = staged ? .3f : sleeping || mounted || trick > PetAnimator.Sit || now < happyUntil ? 0 : motion.PetSpeed > .3f ? .35f : .85f;
                if (riding) watched = body.position + QuestGame.Head(owner).forward * 5;
                float since = Mathf.Min(now - posedAt, .1f);
                if (staged && errand == Errand.Fight) watched = position + act.Facing * 3 + Vector3.up * .4f;
                model.Look(watched, interest, since);
                model.Live(watched, !sleeping && now >= happyUntil && clip != PetAnimator.Bump, sleeping, now, since);
                if (kind.Hands)
                {
                    // Reach out just before taking the item, then keep it in front where everyone can see it.
                    bool holding = errand == Errand.Bring && trick != PetAnimator.Grab;
                    reach = Mathf.MoveTowards(reach, holding ? 1 : 0, since * 3.5f);
                    model.Reach(arm, fore, holder, reach * reach * (3 - 2 * reach));
                }
                posedAt = now;
                poseAt = now + 1f / 36f;
            }
            if (errand == Errand.Bring) carry.Tick(body, offered > 0 ? InFrontOf(owner) : null);
            Listen();
            return true;
        }

        // ---- the stage: someone else decides where the pet is and what it does
        private bool Direct(float now, float frame)
        {
            if (enterAt > 0)
            {
                float before = enterSince, length = Entrance.Seconds(index);
                enterSince = now - enterAt;
                if (enterSince <= length && !mounted && !riding)
                {
                    var tone = color > 0 ? Palette.Of(fused >= 0 ? fused : index) : Palette.Of(index);
                    enterHome ??= position;
                    Entrance.Play(index, tone, before, enterSince, enterHome.Value, act.Facing, Scale, Air > 0 ? Air * Mathf.Lerp(1, Scale, .4f) : 0, Level >= Memory.Highest && grown <= 0, ref act);
                    return true;
                }
                enterAt = 0;
                enterHome = null;
                if (greeting != null) Say(greeting, 1, true);
                greeting = null;
            }
            if (errand == Errand.Fight) return now - actedAt < .12f;
            return now - fiveAt < 2.2f && Jump(now);
        }

        private Vector3? enterHome;

        private void Stage(float now, float frame)
        {
            var to = act.At;
            to.y = floorY;
            if (now >= stageAt || act.Jump)
            {
                stageAt = now + StepInterval;
                walker.Owner = owner;
                // Fights stay on this side of walls, and on the ground.
                var wanted = to;
                if (errand == Errand.Fight) walker.Keep(stageCenter, ref wanted, Mathf.Min(1, Scale) * .2f);
                stageShift = wanted - to;
                float under = walker.Under(wanted, stageCenter.y);
                floorY = act.Jump ? under : Mathf.MoveTowards(floorY, under, 6 * StepInterval);
            }
            to += stageShift;
            var ground = act.Jump ? to : Vector3.MoveTowards(new Vector3(position.x, 0, position.z), new Vector3(to.x, 0, to.z), 15 * Mathf.Max(1, Scale * .6f) * frame);
            ground.y = floorY;
            var before = position;
            position = previous = ground;
            body.position = ground + Vector3.up * act.Lift;
            var facing = Flat(act.Facing);
            if (facing.sqrMagnitude > .001f)
            {
                var turn = Quaternion.LookRotation(facing);
                heading = previousHeading = act.Jump ? turn : Quaternion.RotateTowards(heading, turn, (grown > 0 ? 160 : 900) * frame);
            }
            body.rotation = heading;
            // For the trail, the ears and the tail.
            if (frame > 0) motion.Moved((ground.x - before.x) / frame, (ground.z - before.z) / frame, frame);
            var middle = Vector3.up * kind.Middle;
            var spin = Quaternion.Euler(act.Pitch, act.Spin, act.Roll);
            var shape = new Vector3(1 + act.Squash * .5f, 1 - act.Squash, 1 + act.Squash * .5f);
            pivot.localRotation = spin;
            pivot.localScale = shape;
            // Squashing keeps the feet on the ground, turning happens around the middle.
            pivot.localPosition = Vector3.up * (kind.Middle * shape.y) - spin * Vector3.Scale(middle, shape);
            if (pivot.gameObject.activeSelf == act.Hidden) pivot.gameObject.SetActive(!act.Hidden);
            model.Flash(act.Flash);
            act.Jump = false;
        }

        private void Unstage()
        {
            float high = act.Lift;
            act = default;
            pivot.localPosition = Vector3.zero;
            pivot.localRotation = Quaternion.identity;
            pivot.localScale = Vector3.one;
            if (!pivot.gameObject.activeSelf) pivot.gameObject.SetActive(true);
            model.Flash(false);
            if (shadow)
            {
                shadow.enabled = !riding && !mounted;
                shadow.transform.localPosition = new Vector3(0, .012f, 0);
                shadow.transform.localScale = new Vector3(kind.ShadowWidth, 1, kind.ShadowLength);
            }
            if (riding || mounted) return;
            // Pets with wings go on from the height they have.
            if (Air > 0) position.y += high;
            previous = position;
            body.position = position;
            walker.Place(position);
            motion.StopPet();
            following = true;
        }

        // ---- high five and fist bump
        private Transform Raised(Component player, out string side)
        {
            side = null;
            var head = QuestGame.Head(player);
            if (!head) return null;
            foreach (string name in new[] { "RightController", "LeftController" })
            {
                var palm = QuestGame.Palm(player, name);
                if (!palm || palm.position.y < head.position.y - .08f) continue;
                side = name;
                return palm;
            }
            return null;
        }

        private void Watch5(float now, float dt)
        {
            if (Remote || now < fiveNext || errand != Errand.None || riding || mounted || walker.Hopping || now < scaredUntil) { raisedFor = 0; return; }
            var head = QuestGame.Head(owner);
            var hand = Raised(owner, out string side);
            bool bump = false;
            if (!hand && !Pointer.On)
                // A closed, empty hand held out towards the pet.
                foreach (string name in new[] { "RightController", "LeftController" })
                {
                    var palm = QuestGame.Palm(owner, name);
                    if (!palm) continue;
                    var out_ = palm.position - head.position;
                    if (out_.y is > -.18f or < -.75f || Flat(out_).magnitude < .34f || Vector3.Dot(Flat(out_).normalized, Flat(position - head.position).normalized) < .55f) continue;
                    var one = QuestGame.Hand(owner, name);
                    if (!QuestGame.Pressed(QuestGame.Button(one, "Interact")) || QuestGame.IsHolding(QuestGame.Interactor(one))) continue;
                    hand = palm;
                    side = name;
                    bump = true;
                    break;
                }
            if (!hand || motion.Speed > .6f || Flat(position - head.position).magnitude > 3.6f || !bump && QuestGame.IsHolding(QuestGame.Interactor(QuestGame.Hand(owner, side))))
            {
                raisedFor = 0;
                return;
            }
            // Held still. A waving hand means something else.
            bool still = (hand.position - palmLast).magnitude < .32f * dt + .002f;
            palmLast = hand.position;
            raisedFor = still ? raisedFor + dt : 0;
            if (raisedFor < (bump ? .55f : .45f)) return;
            raisedFor = 0;
            fiveSide = side;
            Five(hand, bump);
        }

        private void Five(Transform hand, bool bump)
        {
            if (!hand) return;
            float now = Time.time;
            Wake();
            EndTrick();
            fiveHand = hand;
            fist = bump;
            fiveAt = now;
            fiveBefore = 0;
            fiveNext = now + 6;
            fiveFrom = position;
            fiveStart = Air > 0 ? walker.Altitude : 0;
            if (Air > 0) fiveFrom.y -= walker.Altitude;
            floorY = fiveFrom.y;
            position = previous = fiveFrom;
            var way = Flat(position - hand.position);
            way = way.sqrMagnitude > .02f ? way.normalized : Flat(QuestGame.Head(owner).forward).normalized;
            fiveSpot = hand.position + way * (bump ? Wide + .14f : Wide * .7f);
            fiveSpot.y = fiveFrom.y;
            fiveHeight = Mathf.Clamp(hand.position.y - floorY - (bump ? kind.Middle * Scale : Tall * .82f), 0, 2.6f);
            if (!Remote) Changed?.Invoke(Note(false, HighFive));
        }

        // Runs under the hand, jumps, and hits it right in the middle.
        private bool Jump(float now)
        {
            float t = now - fiveAt, run = Mathf.Clamp(Flat(fiveSpot - fiveFrom).magnitude / 4.2f, .18f, .8f), up = fist ? .24f : .34f, hit = run + up;
            if (t > hit + .55f)
            {
                fiveAt = -9;
                return false;
            }
            var face = fiveHand ? Flat(fiveHand.position - fiveSpot) : act.Facing;
            float rest = Air > 0 ? Air * .6f : 0;
            act = new Act { At = Vector3.Lerp(fiveFrom, fiveSpot, Mathf.Clamp01(t / run)), Pace = 1, Facing = t < run && Flat(fiveSpot - fiveFrom).magnitude > .2f ? Flat(fiveSpot - fiveFrom) : face, Lift = Mathf.Lerp(fiveStart, rest, t / run) };
            if (t < run)
            {
                act.Running = 4.4f;
                return true;
            }
            act.Clip = kind.Hands ? PetAnimator.EmoteA : PetAnimator.Jump;
            float q = (t - run) / up;
            if (q < 1)
            {
                act.Lift = Mathf.Lerp(rest, fiveHeight, 1 - (1 - q) * (1 - q));
                act.Pitch = fist ? -10 : -24 * q;
                act.Squash = -.16f;
            }
            else
            {
                float down = (t - hit) / .55f;
                act.Lift = Mathf.Lerp(fiveHeight, rest, down * down);
                act.Pitch = fist ? 0 : -24 - 336 * Mathf.Clamp01(down * 1.2f);
            }
            if (fiveBefore < hit && t >= hit)
            {
                var at = fiveHand ? fiveHand.position : body.position + Vector3.up * Tall;
                var tone = Palette.Of(index);
                // Taking the hand away is allowed. Then it only slaps air.
                if ((at - (fiveSpot + Vector3.up * (fiveHeight + Tall * .6f))).magnitude < .9f)
                {
                    Sparks.Hit(tone, at, floorY, fist ? .9f : 1.1f);
                    Sparks.Burst(Palette.Gold, at, 8, 1.7f, .6f, .11f, 2);
                    Sparks.Sound(fist ? "hit3" : "clap", at, 1);
                    if (!Remote)
                    {
                        QuestGame.Buzz(.8f, .12f, fiveSide);
                        Grow_(1);
                        memory["fives"]++;
                    }
                }
                Say("happy", 1);
            }
            fiveBefore = t;
            return true;
        }

        private float fiveBefore;

        // ---- water: splashes on the way in, shakes it all off afterwards
        private void World(float now, float dt)
        {
            if (now >= wetAt)
            {
                wetAt = now + .25f;
                float deep = Air > 0 && walker.Altitude > .3f ? 0 : QuestGame.Water(position);
                bool inside = deep > .03f;
                var surface = position + Vector3.up * deep;
                if (inside && wetness <= 0)
                {
                    Sparks.Splash(surface, Mathf.Clamp(Scale, .6f, 2));
                    Sparks.Sound("splash", surface, .8f, Random.Range(.95f, 1.1f));
                }
                else if (inside && motion.PetSpeed > .5f)
                {
                    Sparks.Splash(surface, .45f * Mathf.Clamp(Scale, .6f, 2));
                    if (now > stepSplash)
                    {
                        stepSplash = now + .8f;
                        Sparks.Sound("splash", surface, .3f, Random.Range(1.2f, 1.45f));
                    }
                }
                if (!inside && wetness > 0) shakeAt = now + .7f;
                wetness = inside ? 1 : 0;
            }
            float t = now - shakeAt;
            if (t is < 0 or > 1.1f || walker.Hopping) return;
            if (trick > 0) EndTrick();
            idleAt = Mathf.Max(idleAt, now + 2);
            // From head to tail, fast.
            float power = Mathf.Sin(t / 1.1f * Mathf.PI);
            pivot.localRotation = Quaternion.Euler(0, 0, 17 * power * Mathf.Sin(t * 58));
            if (now > shakeDrop)
            {
                shakeDrop = now + .035f;
                var way = Random.onUnitSphere;
                way.y = Mathf.Abs(way.y) * .7f;
                Sparks.Add(Palette.Drop, body.position + Vector3.up * kind.Middle * Scale, way * Random.Range(1.4f, 2.6f), .5f, .05f * Mathf.Clamp(Scale, .7f, 1.6f), .7f, Sparks.Way.Along, .4f, 6, 0, 0, 1.4f);
            }
            if (t + dt > 1.1f) pivot.localRotation = Quaternion.identity;
        }

        // On the shoulder only the hands matter: petting still works.
        private void Sit(float now, float dt)
        {
            previous = position = body.position;
            previousHeading = heading = body.rotation;
            Hands(now, dt);
        }

        private Component company;

        // Reacts to what it notices. The most important thing wins.
        private void React(float now, float dt)
        {
            var notice = senses.Look(owner, position, kind.TouchHeight * Scale, now, dt);
            if (senses.Threat) scaredUntil = now + 2;
            // Nothing playful while it is on its way to the player or hiding.
            bool free = trick == 0 && !walker.Hopping && now >= comeUntil && now >= scaredUntil && errand is (Errand.None or Errand.Visit);
            switch (notice)
            {
                case Notice.Danger:
                    Wake();
                    // No time for games.
                    EndTrick();
                    effects.Alert();
                    Say("danger", 1, true);
                    break;
                case Notice.Hurt:
                    Wake();
                    EndTrick();
                    comeUntil = now + 5;
                    Say("hurt", 1, true);
                    break;
                case Notice.Wave:
                    Wake();
                    // Waving back is worth stopping its own game for, but not an errand.
                    if (now >= comeUntil && now >= scaredUntil && !walker.Hopping && errand is (Errand.None or Errand.Visit)) StartClip(PetAnimator.EmoteA);
                    Say("hello", 1);
                    break;
                case Notice.Call:
                    // The player crouches and looks: come here.
                    if (errand == Errand.Guard) break;
                    Wake();
                    if (errand is Errand.Go or Errand.Visit) ComeBack();
                    EndTrick();
                    comeUntil = now + 9;
                    Say("happy", 1);
                    break;
                case Notice.Gaze:
                    if (sleeping || !free || now < comeUntil) break;
                    StartClip(Favourite());
                    Say("gaze", 1);
                    break;
                case Notice.Night: Say("night", 1, true); break;
                case Notice.Morning:
                    Wake();
                    Say("morning", 1, true);
                    break;
                case Notice.Work:
                    if (free && motion.PetSpeed < .3f) StartClip(PetAnimator.EmoteA);
                    Say("work", 1);
                    break;
                case Notice.Home: Say("home", 1, true); break;
                case Notice.Lonely:
                    if (!sleeping) Say("lonely", 1);
                    break;
            }
            if (now < minuteAt) return;
            minuteAt = now + 60;
            memory["minutes"]++;
            memory["last seen"] = Memory.Today;
            Grow_(.35f);
        }

        // Anyone near the guarded place, except the player and old friends.
        private void Watch(float now)
        {
            if (now >= patrolAt)
            {
                patrolAt = now + Random.Range(4f, 8f);
                float angle = Random.Range(0, 2 * Mathf.PI);
                destination = goal + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * Random.Range(.4f, 1.9f);
            }
            if (now < alarmAt) return;
            alarmAt = now + .7f;
            Component intruder = null;
            foreach (var player in QuestGame.Near())
            {
                if (!player || player == owner || !QuestGame.Head(player) || (QuestGame.Feet(player) - goal).sqrMagnitude > 10 * 10) continue;
                // Friends met many times may pass.
                if (!Remote && memory.Met(QuestGame.Id(player)) >= 5) continue;
                intruder = player;
                break;
            }
            if (!intruder && senses.Threat && (senses.Threat.transform.position - goal).sqrMagnitude < 100) intruder = senses.Threat;
            if (!intruder) return;
            company = intruder;
            meetAt = now + 5;
            alarmAt = now + 8;
            destination = position;
            patrolAt = now + 5;
            effects.Alert();
            StartClip(PetAnimator.EmoteA);
            Say("alarm", 1, true);
            if (Remote || Flat(QuestGame.Feet(owner) - position).magnitude < 9) return;
            // Too far away to hear it: the alarm also reaches the player, from the right direction.
            var ear = QuestGame.Head(owner);
            var way = ear.InverseTransformDirection((position - ear.position).normalized) * 1.4f;
            PetSound.Move(-1, new SoundPlace(way.x, way.y, way.z));
            var lines = PetSound.Lines(kind.File + "-alarm");
            if (lines.Length > 0) PetSound.Play(-1, lines[Random.Range(0, lines.Length)], .8f);
        }

        private Vector3 LookTarget(float now)
        {
            if (visitor && QuestGame.Head(visitor)) return QuestGame.Head(visitor).position;
            if (now < scaredUntil && senses.Threat) return senses.Threat.transform.position;
            if (company && now < meetAt && !QuestGame.IsPlayer(company)) return company.transform.position;
            if (errand == Errand.Guard && !(company && now < meetAt)) return position + (position - goal).normalized * 5 + Vector3.up * .5f;
            // Someone new nearby is interesting for a moment.
            if (company && now < meetAt && QuestGame.IsPlayer(company) && QuestGame.Head(company)) return QuestGame.Head(company).position;
            return QuestGame.Head(owner).position;
        }

        // What a pet notices and does by itself.
        private void Moments(float now)
        {
            if (lineAt > 0 && now >= lineAt)
            {
                lineAt = 0;
                Say(kind.File == "hero" ? "laugh" : kind.File == "trump" ? "show" : "happy", 1);
            }
            // A line that had to wait for the one before it.
            if (pending.Count > 0 && now >= quietUntil)
            {
                var (about, until) = pending[0];
                pending.RemoveAt(0);
                if (now < until) Say(about, 1);
            }
            if (moreAt > 0 && now >= moreAt && errand == Errand.None) LookForMore(now);
            bool free = !sleeping && trick == 0 && now >= happyUntil && !walker.Hopping;
            bool resting = free && !riding && now >= scaredUntil && now >= comeUntil && errand == Errand.None && motion.PetSpeed < .3f && motion.Speed < PetMotion.MovingSpeed;
            float distance = Flat(position - QuestGame.Feet(owner)).magnitude;

            // Meets another player.
            if (free && now >= meetAt && errand != Errand.Guard)
            {
                meetAt = now + 1.5f;
                foreach (var player in QuestGame.Near())
                {
                    if (!player || player == owner || player == visitor || !QuestGame.Head(player) || (QuestGame.Feet(player) - position).sqrMagnitude > 9) continue;
                    long who = QuestGame.Id(player);
                    if (met.TryGetValue(who, out float last) && now - last < 120) continue;
                    met[who] = now;
                    company = player;
                    meetAt = now + 5;
                    if (!Remote) memory.Meet(who);
                    Say(memory.Met(who) >= 3 ? "friend" : "meet", 1);
                    if (resting) StartClip(PetAnimator.EmoteA);
                    break;
                }
            }
            // Falls behind.
            if (free && errand == Errand.None && !riding && distance > 5.5f && motion.Speed > 1 && now >= waitAt)
            {
                waitAt = now + Random.Range(18f, 30f);
                Say("wait", 1);
            }
            if (resting && now >= showAt) PlayShow();
            else if (resting && now >= idleAt)
            {
                idleAt = now + Random.Range(7f, 13f);
                float choice = Random.value;
                if (choice < .4f) StartClip(Favourite());
                else if (choice < .75f)
                {
                    // A little walk around the player.
                    float angle = Random.Range(0, 2 * Mathf.PI);
                    destination = QuestGame.Feet(owner) + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (Near + Random.Range(0, .8f));
                    strolling = true;
                }
                else if (choice < .85f) StartClip(PetAnimator.Sit);
            }
            if (free && now >= chatterAt && !effects.Playing)
            {
                Say("chat", .9f);
                chatterAt = now + Random.Range(16f, 34f);
            }
            // A trail to follow while the pet is away with someone or on an errand.
            if (errand == Errand.None || errand is Errand.Bring or Errand.Guard || walker.Hopping || Flat(position - lastPrint).sqrMagnitude < kind.StepLength * kind.StepLength * Scale * Scale) return;
            var way = Flat(position - lastPrint);
            var turn = Quaternion.LookRotation(way);
            leftStep = !leftStep;
            if (way.sqrMagnitude < 4) Footprints.Add(index, position + Vector3.down * walker.Altitude + turn * Vector3.right * (kind.StepSide * Scale * (leftStep ? -1 : 1)), turn, kind.StepSize * Scale);
            lastPrint = position;
        }

        private void Simulate(float now, float dt)
        {
            if (errand != Errand.None) CheckErrand(now);
            var target = visitor ? visitor : owner;
            var feet = QuestGame.Feet(target);
            motion.Observe(feet.x, feet.z, dt);

            bool busyHands = Hands(now, dt);
            float distance = Flat(position - feet).magnitude;

            walker.Remember(feet);
            React(now, dt);
            World(now, dt);
            Watch5(now, dt);
            // Flying pets land to sleep and to sit.
            walker.Hover = Flying && !sleeping && trick != PetAnimator.Sit ? Air * Mathf.Lerp(1, Scale, .4f) + .06f * Mathf.Sin(now * 1.3f) : 0;
            bool sent = errand is Errand.Go or Errand.Fetch or Errand.Guard;
            // Bring the pet back after a teleport, a wall or a ledge. Give it time to run home after an errand.
            stuckFor = walker.Stuck;
            bool lost = distance > 14 || stuckFor > 1.4f || Mathf.Abs(position.y - feet.y) > (Flying ? 5 : 2.2f) && !walker.OnTrail && !walker.Hopping;
            separatedFor = lost && !sent && now > homeBy ? separatedFor + dt : 0;
            if (!sent && (distance > (now < homeBy ? 45 : 22) || separatedFor > 2.5f))
            {
                ToPlayer(target);
                distance = Near;
            }

            var travel = new Vector3(motion.VelocityX, 0, motion.VelocityZ);
            bool walking = motion.Speed > PetMotion.MovingSpeed;
            if (errand == Errand.Guard)
            {
                following = false;
                Watch(now);
                // The player left this part of the world.
                if (distance > 150) ComeBack();
            }
            else if (sent)
            {
                destination = goal;
                following = false;
            }
            else if (now < scaredUntil && senses.Threat && !visitor && offered == 0)
            {
                // Keep the player between itself and the danger.
                var hide = Flat(feet - senses.Threat.transform.position).normalized;
                destination = feet + hide * Near;
                following = walking;
            }
            else if (now < comeUntil && !walking)
            {
                // Called, or worried: right in front of the player.
                destination = feet + Flat(QuestGame.Head(owner).forward).normalized * (.55f + .1f * Scale);
                following = false;
                if (Flat(destination - position).magnitude < .3f && trick == 0 && comeUntil - now > 1)
                {
                    comeUntil = now + 1;
                    StartClip(PetAnimator.Offer);
                }
            }
            else if (senses.Working && !walking && distance < 1.5f)
            {
                // Give a swinging tool some room.
                var room = Flat(position - feet);
                if (room.sqrMagnitude < .01f) room = Flat(QuestGame.Head(target).right);
                destination = feet + room.normalized * 1.7f;
                following = false;
            }
            else if (walking)
            {
                strolling = false;
                var forward = travel / motion.Speed;
                var right = new Vector3(forward.z, 0, -forward.x);
                float across = Vector3.Dot(Flat(position - feet), right);
                if (Mathf.Abs(across) > .15f) side = Mathf.Sign(across);
                destination = feet + right * (side * Near) + forward * .3f;
                following = true;
            }
            else if (following || distance > Near + (strolling ? 1.4f : senses.Working ? 1.8f : .9f) || distance < .35f)
            {
                // Settle at the nearest point beside the player.
                var away = Flat(position - feet);
                if (away.sqrMagnitude < .01f) away = Flat(QuestGame.Head(target).right);
                destination = feet + away.normalized * Near;
                following = strolling = false;
            }

            bool petted = now < happyUntil && now >= scaredUntil && !walking;
            stillFor = walking || now < scaredUntil || senses.Gazing || petted || busyHands || trick > 0 || errand != Errand.None || motion.PetSpeed > .12f ? 0 : stillFor + dt;
            if (sleeping && (petted || visitor || Flat(feet - sleptAt).sqrMagnitude > .36f)) Wake();
            else if (!sleeping && stillFor > SleepAfter)
            {
                sleeping = true;
                sleptAt = feet;
                nextSnore = now + 4;
                Say("sleep", .7f);
            }
            if (sleeping && now >= nextSnore && now >= quietUntil)
            {
                Speak("pet-sleep", .45f);
                quietUntil = now + PetSound.Seconds("pet-sleep") / SizePitch;
                nextSnore = now + 8;
            }

            // A sitting or dancing pet stops when the player leaves.
            if (trick is PetAnimator.Sit or PetAnimator.Dance && distance > Near + 1.6f) EndTrick();
            // Steps, walls and corners: the walker finds the way.
            var way = sent ? walker.Route(destination, goal, now) : walker.Route(destination, feet, now);
            bool detour = way != destination;
            var delta = Flat(way - position);
            // On a detour the whole path counts, so the pet keeps running instead of slowing at each corner.
            if (detour && delta.sqrMagnitude > .0001f) delta = delta.normalized * Mathf.Max(delta.magnitude, Mathf.Min(distance, 4));
            bool settled = arrived && errand == Errand.Go && delta.sqrMagnitude < .2f || errand == Errand.Guard && delta.sqrMagnitude < .06f;
            bool standing = errand == Errand.Ask && arrived || offered > 0 && !walking && distance < Near + .5f;
            motion.Steer(delta.x, delta.z, walking && !sent && !detour, petted || sleeping || trick > 0 || settled || standing, dt);
            Move(new Vector3(motion.PetX, 0, motion.PetZ), feet, now, dt);

            glow.intensity = Mathf.MoveTowards(glow.intensity, kind.Light * (petted ? 1.6f : sleeping ? .5f : 1) * (senses.Night ? 2.3f : 1), dt * 2);
        }

        private void Leave()
        {
            Finish();
            Tell();
        }

        private void CheckErrand(float now)
        {
            float left = Flat(goal - position).magnitude;
            switch (errand)
            {
                case Errand.Visit:
                    if (!visitor || !QuestGame.Head(visitor)) { ComeBack(); return; }
                    if (!arrived && Flat(QuestGame.Feet(visitor) - position).magnitude < Near + .7f)
                    {
                        arrived = true;
                        met[QuestGame.Id(visitor)] = now;
                        StartClip(PetAnimator.EmoteA);
                        Say("meet", 1);
                    }
                    break;
                case Errand.Go:
                    if (!arrived && (left < .4f || stuckFor > 1.2f))
                    {
                        arrived = true;
                        goal = position;
                        errandEnds = now + 20;
                        StartClip(PetAnimator.EmoteA);
                        Say("hello", .9f);
                    }
                    if (now > errandEnds || (QuestGame.Feet(owner) - position).sqrMagnitude > 30 * 30) Leave();
                    break;
                case Errand.Ask:
                    if (!visitor || !QuestGame.Head(visitor) || !item || now > errandEnds) { Answer(false); return; }
                    if (Flat(QuestGame.Feet(visitor) - position).magnitude > Near + .8f && !arrived) return;
                    if (!arrived) errandEnds = now + 16;
                    arrived = true;
                    if (now < askedAt) return;
                    askedAt = now + 5;
                    StartClip(PetAnimator.Offer);
                    Say("ask", 1, true);
                    break;
                case Errand.Fetch:
                    // An item someone just handed over needs a moment to come loose.
                    if (!item || now > errandEnds || !QuestGame.IsFree(item) && now > errandEnds - 20) { Leave(); return; }
                    goal = item.transform.position;
                    if (grabAt > 0)
                    {
                        if (now < grabAt) return;
                        if (!QuestGame.IsFree(item)) { Leave(); return; }
                        carry.Begin(item, holder, kind.Hold * Scale, (kind.Hands ? .45f : .32f) * Mathf.Max(1, Scale));
                        errand = Errand.Bring;
                        errandEnds = now + 90;
                        homeBy = now + 20;
                        grabAt = 0;
                        following = true;
                        return;
                    }
                    if (!QuestGame.IsFree(item)) return;
                    // Close enough to bend down for it. If the way is closed, the item flies over instead.
                    bool close = left < (Flying ? .8f : .55f) && !walker.Hopping || stuckFor > .7f && left < 3.5f || now > errandEnds - 12;
                    if (!close) return;
                    motion.StopPet();
                    StartClip(PetAnimator.Grab);
                    grabAt = now + model.Animator.Seconds(PetAnimator.Grab) * .45f;
                    break;
                case Errand.Bring:
                    // Someone else took it, or nobody wanted it.
                    if (now > errandEnds || !QuestGame.IsFree(item)) { Leave(); return; }
                    float away = Flat(QuestGame.Feet(owner) - position).magnitude;
                    if (offered == 0 && trick == 0 && away < Near + 1)
                    {
                        offered = now;
                        if (motion.Speed < PetMotion.MovingSpeed) StartClip(PetAnimator.Offer);
                        Say("give", 1);
                    }
                    else if (offered > 0 && away > 6) offered = 0;
                    break;
            }
        }

        private void ToPlayer(Component target)
        {
            var feet = QuestGame.Feet(target);
            previous = position = destination = feet + Flat(QuestGame.Head(target).right).normalized * (Near * side);
            position.y = previous.y = feet.y;
            body.position = position;
            separatedFor = 0;
            walker.ForgetTrail();
            walker.Place(position);
            motion.StopPet();
        }

        private void Move(Vector3 velocity, Vector3 feet, float now, float dt)
        {
            walker.Position = position;
            var feel = walker.Move(velocity, now, dt, errand is Errand.Go or Errand.Fetch or Errand.Guard ? goal.y : feet.y, out var done);
            position = walker.Position;
            float speed = done.magnitude;
            // Animate from the ground really covered, not from the wish to move.
            if (speed > .05f) motion.Moved(done.x, done.z, dt);
            else motion.StopPet();

            if (feel == Feel.Bumped)
            {
                StartClip(PetAnimator.Bump);
                Say("bump", 1);
            }
            else if (feel == Feel.ClimbedUp)
            {
                // Several steps in a row are worth a comment.
                climbs = now - climbAt < 1.5f ? climbs + 1 : 1;
                climbAt = now;
                if (climbs == 3) Say("climb", 1);
            }

            var facing = speed > .15f ? done : errand == Errand.Guard ? Flat(LookTarget(now) - position) : errand == Errand.Ask && visitor ? Flat(QuestGame.Feet(visitor) - position) : Flat(feet - position);
            if (!sleeping && trick != PetAnimator.Bump && facing.sqrMagnitude > .001f)
                heading = Quaternion.RotateTowards(heading, Quaternion.LookRotation(facing), (speed > .15f ? 540 : 200) * dt);
        }

        // Returns whether the player is using their hands.
        private bool Hands(float now, float dt)
        {
            if (now >= refreshHandsAt || !leftPalm || !rightPalm)
            {
                leftPalm = QuestGame.Palm(owner, "LeftController");
                rightPalm = QuestGame.Palm(owner, "RightController");
                refreshHandsAt = now + .5f;
            }
            bool busy = HandMoved(leftPalm, ref leftLast, dt) | HandMoved(rightPalm, ref rightLast, dt);
            bool touch = Touching(leftPalm) || Touching(rightPalm);
            // Friends' pets like the local player's hands too.
            if (Remote) touch |= Touching(QuestGame.Palm(QuestGame.Current, "LeftController")) || Touching(QuestGame.Palm(QuestGame.Current, "RightController"));
            // Brushing past a hand is not petting. This matters most for pets that fly at hand height.
            if (now < scaredUntil || motion.PetSpeed > .7f || motion.Speed > .9f && !riding) touch = false;
            if (!touch) touching = false;
            else if (!touching || now < happyUntil)
            {
                touching = true;
                if (trick == PetAnimator.Sit) EndTrick();
                happyUntil = now + .8f;
                if (now >= nextHappy)
                {
                    bool talking = now < quietUntil;
                    Say("happy", 1);
                    if (!Remote) Petted(now);
                    // Still finishing another line: answer the petting right after it.
                    nextHappy = talking ? quietUntil + .05f : now + kind.HappySeconds;
                }
            }
            return busy;
        }

        private static bool HandMoved(Transform hand, ref Vector3 last, float dt)
        {
            if (!hand) return false;
            var at = hand.position;
            bool moved = (at - last).sqrMagnitude > .6f * .6f * dt * dt;
            last = at;
            return moved;
        }

        private bool Touching(Transform hand)
        {
            if (!hand) return false;
            var local = body.InverseTransformPoint(hand.position);
            local.z = Mathf.Max(0, Mathf.Abs(local.z) - kind.TouchLength);
            local.y -= kind.TouchHeight * (1 - .5f * model.Animator.SleepWeight);
            return local.sqrMagnitude < kind.TouchRadius * kind.TouchRadius;
        }

        private void Wake()
        {
            sleeping = false;
            stillFor = 0;
        }

        private void Hello()
        {
            if (Time.time < nextHello) return;
            Say("hello", 1);
            nextHello = Time.time + 1.5f;
        }

        // Tells the sound where the pet is as the player moves and turns their head.
        private void Listen()
        {
            var ear = QuestGame.Head(QuestGame.Current);
            if (!ear) return;
            var at = ear.InverseTransformDirection(body.position + Vector3.up * kind.VoiceHeight * body.localScale.x - ear.position);
            PetSound.Move(id, new SoundPlace(at.x, at.y, at.z));
        }

        // Picks a line for the situation, never the same one twice in a row. A line that has started is always
        // finished. Something urgent waits for its turn, small talk is simply left out.
        private void Say(string about, float volume, bool urgent = false)
        {
            float now = Time.time;
            if (now < quietUntil)
            {
                if (urgent && pending.Count < 3 && !pending.Exists(x => x.About == about)) pending.Add((about, now + 9));
                return;
            }
            // A fused pet has two voices.
            string who = fused >= 0 && Random.value < .4f ? PetKind.All[fused].File : kind.File;
            var lines = PetSound.Lines(who + "-" + about);
            // Not every pet has a line for everything. Use the closest one.
            for (string other = about; lines.Length == 0 && Closest.TryGetValue(other, out other);) lines = PetSound.Lines(who + "-" + other);
            if (lines.Length == 0) return;
            int pick = Random.Range(0, lines.Length);
            if (lines.Length > 1 && lastLines.TryGetValue(who + about, out int last) && pick == last) pick = (pick + 1) % lines.Length;
            lastLines[who + about] = pick;
            // Animals never sound exactly the same twice. Speech keeps its natural pitch.
            float pitch = who is "bunny" or "trump" or "hero" ? 1 : Random.Range(.93f, 1.09f);
            quietUntil = now + PetSound.Seconds(lines[pick]) / (pitch * SizePitch) + .35f;
            Speak(lines[pick], volume, pitch);
        }

        private static readonly Dictionary<string, string> Closest = new()
        {
            ["climb"] = "chat", ["fetch"] = "hello", ["back"] = "hello", ["outfit"] = "hello", ["friend"] = "meet", ["danger"] = "bump", ["alarm"] = "danger",
            ["hurt"] = "wait", ["night"] = "sleep", ["morning"] = "hello", ["work"] = "happy", ["gaze"] = "chat", ["home"] = "happy", ["guard"] = "hello",
            ["level"] = "happy", ["sleep"] = "happy", ["more"] = "fetch", ["lonely"] = "wait", ["roar"] = "chat", ["fight"] = "danger", ["attack"] = "danger", ["hit"] = "bump", ["win"] = "happy", ["lose"] = "wait", ["fly"] = "happy", ["fuse"] = "level", ["laugh"] = "happy", ["show"] = "happy"
        };

        private float SizePitch => grown > 0 ? .62f : size == 1 ? .9f : size == 2 ? 1.16f : 1;

        private void Speak(string sound, float volume, float pitch = 1)
        {
            Listen();
            PetSound.Play(id, sound, volume, pitch * SizePitch);
        }
    }
}
