using System;
using System.Collections.Generic;
using System.Globalization;
using MelonLoader;
using UnityEngine;
using Random = UnityEngine.Random;

namespace PetModATT.Client
{
    // Arranges battles, races and giants. Friends are always asked first and can say no.
    internal static class Arena
    {
        private const string AskTag = PetNote.Tag + "B", FightTag = PetNote.Tag + "F", NoTag = PetNote.Tag + "N", RaceTag = PetNote.Tag + "R", RunTag = PetNote.Tag + "S",
            GiantTag = PetNote.Tag + "G", JoinTag = PetNote.Tag + "J", RaidTag = PetNote.Tag + "K";
        private const float Reach = 14, Patience = 19, Gather = 13;
        public const int Team = 4;

        // A giant that has appeared and waits for the pets to gather.
        private sealed class Giant
        {
            public long Host;
            public int Seed;
            public Fighter Card;
            public Pet Pet;
            public Vector3 Place;
            public float Angle, Born, Until;
            public readonly List<(long Id, Fighter Card)> Team = new();
        }

        private static readonly List<Battle> Fights = new();
        private static readonly List<Race> Races = new();
        private static readonly Dictionary<long, float> Refused = new();
        private static Giant giant;
        private static long asked;
        private static int askedSeed;
        private static float askedUntil, nextWait;
        private static Vector3 askedGoal, askedStart;
        private static bool askedRace;
        public static Func<int, Pet> Make;

        public static int Count => Fights.Count;
        public static int Racing => Races.Count;
        public static bool GiantHere => giant != null || Fights.Exists(x => x.Boss);
        public static bool Asking => asked != 0;
        public static bool Busy(Pet pet) => pet != null && (Fights.Exists(x => x.Involves(pet)) || Races.Exists(x => x.Involves(pet)));

        // Choosing the orb again stops what is going on.
        public static bool Stop(Pet pet)
        {
            bool any = false;
            for (int i = Fights.Count - 1; i >= 0; i--)
                if (Fights[i].Involves(pet))
                {
                    Fights[i].End();
                    Fights.RemoveAt(i);
                    any = true;
                }
            for (int i = Races.Count - 1; i >= 0; i--)
                if (Races[i].Involves(pet))
                {
                    Races[i].End();
                    Races.RemoveAt(i);
                    any = true;
                }
            return any;
        }

        private static Vector3 Ahead(out Vector3 forward, float far)
        {
            var player = QuestGame.Current;
            forward = QuestGame.Head(player).forward;
            forward.y = 0;
            forward = forward.sqrMagnitude > .01f ? forward.normalized : Vector3.forward;
            return Room(QuestGame.Feet(player), forward, far);
        }

        // The place in front of the player, closer if there is a wall in between.
        private static Vector3 Room(Vector3 feet, Vector3 forward, float far)
        {
            var from = feet + Vector3.up * .9f;
            if (Physics.Raycast(from + forward * .5f, forward, out var wall, far + 1.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) far = Mathf.Max(1.6f, wall.distance + .5f - 1.6f);
            var place = feet + forward * far;
            if (Physics.Raycast(place + Vector3.up * 1.4f, Vector3.down, out var floor, 4, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && floor.normal.y > .5f) place.y = floor.point.y;
            return place;
        }

        private static float Sideways(Vector3 forward) => Quaternion.LookRotation(new Vector3(forward.z, 0, -forward.x)).eulerAngles.y;

        // Another kind of pet, about as strong. Now and then a fused or a rare one.
        private static Fighter Stranger(Fighter mine)
        {
            int kind = (mine.Kind + Random.Range(1, PetKind.All.Length)) % PetKind.All.Length;
            int fusion = Random.value < .35f ? (kind + Random.Range(1, PetKind.All.Length)) % PetKind.All.Length : -1;
            return new Fighter { Kind = kind, Fusion = fusion, Level = Mathf.Clamp(mine.Level + Random.Range(-1, 2), 1, 10), Outfit = Random.Range(1, 1000000), Color = Random.value < .18f ? Random.Range(1, Rare.Count) : 0 };
        }

        // Builds a pet that belongs to nobody.
        private static Pet Wild(Fighter card, Vector3 place, Vector3 facing, float grown = 0)
        {
            var pet = Make(card.Kind);
            try
            {
                pet.Remote = true;
                if (grown > 0) pet.Grow(grown);
                pet.Wear(card.Color);
                pet.ShowAt(QuestGame.Current, place, facing, card.Level);
                if (card.Fusion >= 0) pet.Fuse(card.Fusion, false);
                if (card.Outfit > 0) pet.Dress(card.Outfit);
                return pet;
            }
            catch
            {
                pet.Destroy();
                throw;
            }
        }

        public static void Spar(Pet pet)
        {
            if (Stop(pet) || asked != 0) return;
            int seed = Random.Range(1, 1000000);
            var place = Ahead(out var forward, 3.3f);
            var card = Stranger(pet.Card);
            float angle = Sideways(forward);
            var axis = Quaternion.Euler(0, angle, 0) * Vector3.forward;
            var rival = Wild(card, place + axis * 1.35f, -axis);
            Fights.Add(new Battle(new[] { pet, rival }, new[] { pet.Card, card }, seed, place, angle, false, 1));
            MelonLogger.Msg($"Pet Mod ATT | Sparring with {rival.Title}.");
        }

        // Why this player cannot be challenged, or null.
        private static Sign.Text? Problem(Component player, out Pet theirs)
        {
            theirs = null;
            if (!player || !QuestGame.Head(player)) return Sign.Text.Nobody;
            if (!Share.HasMod(player)) return Sign.Text.NeedMod;
            theirs = Share.PetOf(QuestGame.Id(player));
            if (theirs is not { Alive: true }) return Sign.Text.NoPet;
            if (Busy(theirs)) return Sign.Text.Busy;
            if ((QuestGame.Feet(player) - QuestGame.Feet(QuestGame.Current)).magnitude > Reach) return Sign.Text.TooFar;
            return null;
        }

        // The player pointed at someone. False if that did not work out.
        public static bool Challenge(Pet pet, Component rival)
        {
            if (Busy(pet) || asked != 0) return false;
            if (Problem(rival, out _) is { } problem)
            {
                Sign.Tell(problem);
                return false;
            }
            Request(pet, rival, false, $"{AskTag}|{QuestGame.Id(rival)}|{askedSeed = Random.Range(1, 1000000)}|{pet.Card.Write()}");
            return true;
        }

        private static void Request(Pet pet, Component rival, bool race, string line)
        {
            asked = QuestGame.Id(rival);
            askedRace = race;
            askedUntil = Time.time + Patience;
            nextWait = Time.time;
            Share.Send(line);
            pet.Shout("ask");
            MelonLogger.Msg($"Pet Mod ATT | Asked a friend for a pet {(race ? "race" : "battle")}.");
        }

        public static bool AnyFriend()
        {
            foreach (var player in QuestGame.Near())
                if (Problem(player, out _) == null) return true;
            return false;
        }

        // To the place someone pointed at. The closest friend with a pet is asked, otherwise a wild pet runs along.
        public static bool StartRace(Pet pet, Vector3 goal)
        {
            if (Busy(pet) || asked != 0) return false;
            var player = QuestGame.Current;
            var feet = QuestGame.Feet(player);
            var way = goal - feet;
            way.y = 0;
            if (way.magnitude is < Race.Shortest or > Race.Longest)
            {
                Sign.Tell(way.magnitude < Race.Shortest ? Sign.Text.NoRoom : Sign.Text.TooFar);
                return false;
            }
            var start = Room(feet, way.normalized, .9f);
            Component rival = null;
            float closest = Reach;
            foreach (var other in QuestGame.Near())
            {
                if (Problem(other, out _) != null) continue;
                float far = (QuestGame.Feet(other) - feet).magnitude;
                if (far >= closest) continue;
                closest = far;
                rival = other;
            }
            int seed = Random.Range(1, 1000000);
            if (rival)
            {
                askedSeed = seed;
                askedGoal = goal;
                askedStart = start;
                Request(pet, rival, true, FormattableString.Invariant($"{RaceTag}|{QuestGame.Id(rival)}|{seed}|{pet.Card.Write()}|{start.x:F2}|{start.y:F2}|{start.z:F2}|{goal.x:F2}|{goal.y:F2}|{goal.z:F2}"));
                return true;
            }
            var card = Stranger(pet.Card);
            var side = Vector3.Cross(Vector3.up, way.normalized);
            var runner = Wild(card, start + side * .55f, way.normalized);
            Races.Add(new Race(pet, runner, pet.Card, card, seed, start, goal, true));
            MelonLogger.Msg($"Pet Mod ATT | Racing {runner.Title}.");
            return true;
        }

        // ---- giants
        public static void CallGiant(Pet pet)
        {
            if (Stop(pet)) return;
            if (giant != null)
            {
                if (giant.Host != QuestGame.Id(QuestGame.Current)) return;
                Share.Send($"{GiantTag}|-");
                Dismiss();
                return;
            }
            if (GiantHere || asked != 0) return;
            var place = Ahead(out var forward, 6.5f);
            if ((place - QuestGame.Feet(QuestGame.Current)).magnitude < 4.2f)
            {
                Sign.Tell(Sign.Text.NoRoom);
                return;
            }
            // Never the same kind as the own pet, and never the president.
            int kind;
            do kind = Random.Range(0, PetKind.All.Length);
            while (kind == pet.Kind || kind == 3);
            var card = new Fighter { Kind = kind, Fusion = -1, Level = 10, Color = Rare.Shadow };
            int seed = Random.Range(1, 1000000);
            float angle = Quaternion.LookRotation(forward).eulerAngles.y;
            Appear(QuestGame.Id(QuestGame.Current), seed, card, place, angle);
            giant.Team.Add((giant.Host, pet.Card));
            bool friends = AnyFriend();
            giant.Until = Time.time + (friends ? Gather : 2.4f);
            if (friends) Share.Send(FormattableString.Invariant($"{GiantTag}|{seed}|{card.Write()}|{place.x:F2}|{place.y:F2}|{place.z:F2}|{angle:F0}"));
            MelonLogger.Msg($"Pet Mod ATT | A giant {PetKind.All[kind].Name} appeared.");
        }

        public static float GiantSize(int kind) => 2.7f / (PetKind.All[kind].VoiceHeight * 1.7f);

        private static void Appear(long host, int seed, Fighter card, Vector3 place, float angle)
        {
            Dismiss();
            var forward = Quaternion.Euler(0, angle, 0) * Vector3.forward;
            giant = new Giant { Host = host, Seed = seed, Card = card, Place = place, Angle = angle, Born = Time.time, Until = Time.time + Gather + 9 };
            giant.Pet = Wild(card, place, -forward, GiantSize(card.Kind));
            giant.Pet.EnterFight(place, place - forward);
            Sparks.Sound("stomp", place, 1.2f, .8f);
            QuestGame.Buzz(.7f, .4f);
        }

        private static void Dismiss()
        {
            giant?.Pet?.Destroy();
            giant = null;
        }

        private static void Raid()
        {
            var one = giant;
            giant = null;
            var pets = new List<Pet>();
            var cards = new List<Fighter>();
            long me = QuestGame.Id(QuestGame.Current);
            foreach (var (id, card) in one.Team)
            {
                var pet = id == me ? own : Share.PetOf(id);
                // Without every pet the numbers would no longer match for everyone.
                if (pet is not { Alive: true } || Busy(pet))
                {
                    one.Pet.Destroy();
                    if (id == me && one.Host == me) Share.Send($"{GiantTag}|-");
                    return;
                }
                pets.Add(pet);
                cards.Add(card);
            }
            pets.Add(one.Pet);
            cards.Add(one.Card);
            Fights.Add(new Battle(pets, cards, one.Seed, one.Place, one.Angle, true, pets.Count - 1));
        }

        private static Pet own;

        // ---- text from friends. Everything is checked, and nothing here can touch the game itself.
        private static bool Numbers(string[] part, int first, float[] into)
        {
            for (int i = 0; i < into.Length; i++)
                if (!float.TryParse(part[first + i], NumberStyles.Float, CultureInfo.InvariantCulture, out into[i]) || !(Math.Abs(into[i]) < 100000)) return false;
            return true;
        }

        public static bool Receive(Component player, string line, Pet mine)
        {
            var part = line.Split('|');
            if (part[0] is not (AskTag or FightTag or NoTag or RaceTag or RunTag or GiantTag or JoinTag or RaidTag)) return false;
            if (line.Length > 220 || part.Length < 2) return true;
            own = mine;
            long sender = QuestGame.Id(player), me = QuestGame.Id(QuestGame.Current);
            if (part[0] is GiantTag or RaidTag)
            {
                HearGiant(player, sender, me, part, mine);
                return true;
            }
            if (!long.TryParse(part[1], NumberStyles.None, CultureInfo.InvariantCulture, out long who)) return true;
            if (part[0] == NoTag)
            {
                if (who != me || asked != sender) return true;
                asked = 0;
                Sign.Tell(Sign.Text.No);
                mine?.Shout("wait");
                return true;
            }
            if (part.Length < 4 || !int.TryParse(part[2], NumberStyles.None, CultureInfo.InvariantCulture, out int seed) || !Fighter.TryRead(part[3], out var first)) return true;
            var near = QuestGame.Feet(player);
            var n = new float[part[0] is FightTag ? 4 : 6];
            Fighter second = default;
            switch (part[0])
            {
                case AskTag:
                    if (who == me && part.Length == 4) Asked(player, sender, seed, first, mine, null);
                    break;
                case RaceTag:
                    if (part.Length != 10 || !Numbers(part, 4, n) || !Sensible(near, n)) break;
                    if (who == me) Asked(player, sender, seed, first, mine, n);
                    break;
                case JoinTag:
                    if (who == me && giant != null && giant.Host == me && giant.Seed == seed && giant.Team.Count < Team && !giant.Team.Exists(x => x.Id == sender) && Share.PetOf(sender) is { Alive: true }) giant.Team.Add((sender, first));
                    break;
                // The other side said yes: it begins for everyone who can see both pets.
                case FightTag:
                    if (part.Length != 9 || !Fighter.TryRead(part[4], out second) || !Numbers(part, 5, n)) break;
                    var place = new Vector3(n[0], n[1], n[2]);
                    if ((place - near).sqrMagnitude > 25 * 25) break;
                    if (who == me)
                    {
                        if (asked != sender || askedSeed != seed || askedRace) break;
                        Agreed();
                        Fight(mine, Share.PetOf(sender), first, second, seed, place, n[3]);
                    }
                    else if (sender != who) Fight(Share.PetOf(who), Share.PetOf(sender), first, second, seed, place, n[3]);
                    break;
                case RunTag:
                    if (part.Length != 11 || !Fighter.TryRead(part[4], out second) || !Numbers(part, 5, n) || !Sensible(near, n)) break;
                    if (who == me)
                    {
                        if (asked != sender || askedSeed != seed || !askedRace) break;
                        Agreed();
                        // The own numbers count, not what came back.
                        Run(mine, Share.PetOf(sender), first, second, seed, askedStart, askedGoal);
                    }
                    else if (sender != who) Run(Share.PetOf(who), Share.PetOf(sender), first, second, seed, new Vector3(n[0], n[1], n[2]), new Vector3(n[3], n[4], n[5]));
                    break;
            }
            return true;
        }

        private static void Agreed()
        {
            asked = 0;
            Sign.Hide();
        }

        // A start near the friend and a finish that pets can reach.
        private static bool Sensible(Vector3 near, float[] n)
        {
            var start = new Vector3(n[0], n[1], n[2]);
            float far = (new Vector3(n[3], n[4], n[5]) - start).magnitude;
            return (start - near).sqrMagnitude < 25 * 25 && far > Race.Shortest * .5f && far < Race.Longest * 1.4f;
        }

        private static void HearGiant(Component player, long sender, long me, string[] part, Pet mine)
        {
            if (part[1] == "-")
            {
                if (giant != null && giant.Host == sender) Dismiss();
                return;
            }
            var n = new float[4];
            if (part.Length < 7 || !int.TryParse(part[1], NumberStyles.None, CultureInfo.InvariantCulture, out int seed) || !Fighter.TryRead(part[2], out var card) || !Numbers(part, 3, n)) return;
            var place = new Vector3(n[0], n[1], n[2]);
            if ((place - QuestGame.Feet(player)).sqrMagnitude > 25 * 25 || giant != null && giant.Host == me) return;
            if (part[0] == GiantTag)
            {
                if (part.Length != 7 || GiantHere) return;
                Appear(sender, seed, card, place, n[3]);
                if (mine is not { Alive: true } || Busy(mine) || asked != 0 || (place - QuestGame.Feet(QuestGame.Current)).magnitude > 22) return;
                Share.AskPlayer(sender, "boss", Sign.Text.AskBoss, yes =>
                {
                    if (yes && mine.Alive && !Busy(mine) && giant != null && giant.Seed == seed) Share.Send($"{JoinTag}|{sender}|{seed}|{mine.Card.Write()}");
                });
                return;
            }
            // The gathering is over. Everyone gets the same list of pets.
            if (part.Length != 8 || Fights.Exists(x => x.Boss)) return;
            var team = new List<(long, Fighter)>();
            foreach (string entry in part[7].Split(';'))
            {
                int cut = entry.IndexOf(':');
                if (cut < 1 || team.Count >= Team || !long.TryParse(entry[..cut], NumberStyles.None, CultureInfo.InvariantCulture, out long id) || !Fighter.TryRead(entry[(cut + 1)..], out var fighter)) return;
                team.Add((id, fighter));
            }
            if (giant == null || giant.Host != sender || giant.Seed != seed) Appear(sender, seed, card, place, n[3]);
            giant.Team.Clear();
            giant.Team.AddRange(team);
            Raid();
        }

        private static void Asked(Component player, long sender, int seed, Fighter first, Pet mine, float[] race)
        {
            void No() => Share.Send($"{NoTag}|{sender}");
            if (mine is not { Alive: true } || Busy(mine) || asked != 0 || Refused.TryGetValue(sender, out float until) && Time.time < until)
            {
                No();
                return;
            }
            bool shown = Share.AskPlayer(sender, race != null ? "race" : "challenge", race != null ? Sign.Text.AskRace : Sign.Text.AskBattle, yes =>
            {
                // Things may have changed while the question was open.
                var theirs = Share.PetOf(sender);
                if (!yes || !mine.Alive || Busy(mine) || !player || theirs is not { Alive: true })
                {
                    Refused[sender] = Time.time + 20;
                    No();
                    return;
                }
                var second = mine.Card;
                if (race != null)
                {
                    Share.Send(FormattableString.Invariant($"{RunTag}|{sender}|{seed}|{first.Write()}|{second.Write()}|{race[0]:F2}|{race[1]:F2}|{race[2]:F2}|{race[3]:F2}|{race[4]:F2}|{race[5]:F2}"));
                    Run(theirs, mine, first, second, seed, new Vector3(race[0], race[1], race[2]), new Vector3(race[3], race[4], race[5]));
                    return;
                }
                Vector3 a = QuestGame.Feet(player), b = QuestGame.Feet(QuestGame.Current), way = b - a;
                way.y = 0;
                var forward = way.sqrMagnitude > .01f ? way.normalized : Vector3.forward;
                float angle = Quaternion.LookRotation(forward).eulerAngles.y;
                // Between both players, but beside the line if they stand close, so nobody is in the middle of it.
                var place = (a + b) / 2;
                if (way.magnitude < 6) place = Room(place, new Vector3(forward.z, 0, -forward.x), 3);
                Share.Send(FormattableString.Invariant($"{FightTag}|{sender}|{seed}|{first.Write()}|{second.Write()}|{place.x:F2}|{place.y:F2}|{place.z:F2}|{angle:F0}"));
                Fight(theirs, mine, first, second, seed, place, angle);
            });
            if (!shown) No();
        }

        private static bool Fit(Pet a, Pet b) => a is { Alive: true } && b is { Alive: true } && a != b && !Busy(a) && !Busy(b) && Fights.Count + Races.Count < 4;

        private static void Fight(Pet a, Pet b, Fighter first, Fighter second, int seed, Vector3 place, float angle)
        {
            if (Fit(a, b)) Fights.Add(new Battle(new[] { a, b }, new[] { first, second }, seed, place, angle, false));
        }

        private static void Run(Pet a, Pet b, Fighter first, Fighter second, int seed, Vector3 start, Vector3 goal)
        {
            if (Fit(a, b)) Races.Add(new Race(a, b, first, second, seed, start, goal, false));
        }

        public static void Tick(Pet mine)
        {
            own = mine;
            if (asked != 0)
            {
                if (Time.time > askedUntil)
                {
                    asked = 0;
                    Sign.Tell(Sign.Text.No);
                    mine?.Shout("wait");
                }
                else if (Time.time >= nextWait)
                {
                    nextWait = Time.time + 4.6f;
                    Sign.Tell(Sign.Text.Waiting, 4.8f);
                }
            }
            if (giant != null) TickGiant(mine);
            for (int i = Fights.Count - 1; i >= 0; i--)
            {
                bool goes = false;
                try { goes = Fights[i].Tick(); }
                catch (Exception error) { MelonLogger.Warning("Pet Mod ATT | A battle was stopped: " + error.GetBaseException().Message); }
                if (goes) continue;
                Fights[i].End();
                Fights.RemoveAt(i);
            }
            for (int i = Races.Count - 1; i >= 0; i--)
            {
                bool goes = false;
                try { goes = Races[i].Tick(); }
                catch (Exception error) { MelonLogger.Warning("Pet Mod ATT | A race was stopped: " + error.GetBaseException().Message); }
                if (goes) continue;
                Races[i].End();
                Races.RemoveAt(i);
            }
        }

        private static void TickGiant(Pet mine)
        {
            var player = QuestGame.Current;
            if (!player || !QuestGame.Head(player) || !giant.Pet.Alive)
            {
                Dismiss();
                return;
            }
            // Stands there, breathes heavily and looks at whoever called it.
            float t = Time.time - giant.Born;
            var look = QuestGame.Feet(player) - giant.Place;
            look.y = 0;
            giant.Pet.Perform(new Act { At = giant.Place, Facing = look, Pace = .7f, Squash = .03f * Mathf.Sin(t * 2.2f), Clip = t % 5 > 3.6f ? PetAnimator.EmoteA : 0 });
            if (!giant.Pet.Tick())
            {
                Dismiss();
                return;
            }
            if (Time.time < giant.Until) return;
            long me = QuestGame.Id(player);
            if (giant.Host != me || mine is not { Alive: true })
            {
                Dismiss();
                return;
            }
            // Pets that left meanwhile cannot fight.
            giant.Team.RemoveAll(x => x.Id != me && (Share.PetOf(x.Id) is not { Alive: true } pet || Busy(pet)));
            if (giant.Team.Count > 0 && AnyFriend())
            {
                var list = string.Join(";", giant.Team.ConvertAll(x => x.Id + ":" + x.Card.Write()));
                Share.Send(FormattableString.Invariant($"{RaidTag}|{giant.Seed}|{giant.Card.Write()}|{giant.Place.x:F2}|{giant.Place.y:F2}|{giant.Place.z:F2}|{giant.Angle:F0}|{list}"));
            }
            Raid();
        }

        public static void Release()
        {
            foreach (var fight in Fights) fight.End();
            foreach (var race in Races) race.End();
            Fights.Clear();
            Races.Clear();
            Refused.Clear();
            Dismiss();
            asked = 0;
        }
    }
}
