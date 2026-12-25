using System;
using System.Collections.Generic;
using System.Globalization;
using MelonLoader;
using UnityEngine;
using Random = UnityEngine.Random;

namespace PetModATT.Client
{
    // Arranges battles. A friend with a pet is asked first and can say no. Without one, a wild pet comes to spar.
    internal static class Arena
    {
        private const string AskTag = PetNote.Tag + "B", FightTag = PetNote.Tag + "F", NoTag = PetNote.Tag + "N";
        private const float Range = 9, Patience = 19;

        private static readonly List<Battle> Fights = new();
        private static readonly Dictionary<long, float> Refused = new();
        private static long asked;
        private static int askedSeed;
        private static float askedUntil;
        public static Func<int, Pet> Make;

        public static int Count => Fights.Count;
        public static bool Busy(Pet pet) => pet != null && Fights.Exists(x => x.Involves(pet));

        // The battle orb: start, or stop the one that is going on.
        public static void Begin(Pet pet)
        {
            var running = Fights.Find(x => x.Involves(pet));
            if (running != null)
            {
                running.End();
                Fights.Remove(running);
                return;
            }
            if (asked != 0) return;
            var me = QuestGame.Feet(QuestGame.Current);
            Component rival = null;
            float closest = Range;
            foreach (var player in QuestGame.Near())
            {
                if (!Share.HasMod(player) || !QuestGame.Head(player) || Share.PetOf(QuestGame.Id(player)) is not { Alive: true } other || Busy(other)) continue;
                float far = (QuestGame.Feet(player) - me).magnitude;
                if (far >= closest) continue;
                closest = far;
                rival = player;
            }
            int seed = Random.Range(1, 1000000);
            if (rival)
            {
                asked = QuestGame.Id(rival);
                askedSeed = seed;
                askedUntil = Time.time + Patience;
                Share.Send($"{AskTag}|{asked}|{seed}|{pet.Card.Write()}");
                pet.Shout("ask");
                MelonLogger.Msg("Pet Mod ATT | Asked a friend for a pet battle.");
                return;
            }
            Spar(pet, seed);
        }

        private static void Spar(Pet pet, int seed)
        {
            var mine = pet.Card;
            // Another kind of pet, about as strong. Now and then a fused one.
            int kind = (mine.Kind + Random.Range(1, PetKind.All.Length)) % PetKind.All.Length;
            int fusion = Random.value < .35f ? (kind + Random.Range(1, PetKind.All.Length)) % PetKind.All.Length : -1;
            var card = new Fighter { Kind = kind, Fusion = fusion, Level = Mathf.Clamp(mine.Level + Random.Range(-1, 2), 1, 10), Outfit = Random.Range(1, 1000000) };
            var player = QuestGame.Current;
            var forward = QuestGame.Head(player).forward;
            forward.y = 0;
            forward = forward.sqrMagnitude > .01f ? forward.normalized : Vector3.forward;
            var place = QuestGame.Feet(player) + forward * 2.6f;
            var rival = Make(kind);
            try
            {
                rival.Remote = true;
                rival.Show(player);
                if (fusion >= 0) rival.Fuse(fusion, false);
                rival.Dress(card.Outfit);
                Fights.Add(new Battle(pet, rival, mine, card, seed, place, Quaternion.LookRotation(new Vector3(forward.z, 0, -forward.x)).eulerAngles.y, true));
            }
            catch
            {
                rival.Destroy();
                throw;
            }
            MelonLogger.Msg($"Pet Mod ATT | Sparring with {rival.Title}.");
        }

        // Text from friends. Everything is checked, and nothing here can touch the game itself.
        public static bool Receive(Component player, string line, Pet mine)
        {
            var part = line.Split('|');
            if (part[0] is not (AskTag or FightTag or NoTag)) return false;
            if (line.Length > 128 || part.Length < 2 || !long.TryParse(part[1], NumberStyles.None, CultureInfo.InvariantCulture, out long who)) return true;
            long sender = QuestGame.Id(player), me = QuestGame.Id(QuestGame.Current);
            if (part[0] == NoTag)
            {
                if (who != me || asked != sender) return true;
                asked = 0;
                mine?.Shout("wait");
                return true;
            }
            if (part.Length < 4 || !int.TryParse(part[2], NumberStyles.None, CultureInfo.InvariantCulture, out int seed) || !Fighter.TryRead(part[3], out var first)) return true;
            if (part[0] == AskTag)
            {
                if (who == me) Asked(player, sender, seed, first, mine);
                return true;
            }
            // The other side said yes: the fight begins for everyone who can see both pets.
            var n = new float[4];
            if (part.Length != 9 || !Fighter.TryRead(part[4], out var second)) return true;
            for (int i = 0; i < 4; i++)
                if (!float.TryParse(part[5 + i], NumberStyles.Float, CultureInfo.InvariantCulture, out n[i]) || !(Math.Abs(n[i]) < 100000)) return true;
            var place = new Vector3(n[0], n[1], n[2]);
            if ((place - QuestGame.Feet(player)).sqrMagnitude > 20 * 20) return true;
            if (who == me)
            {
                if (asked != sender || askedSeed != seed) return true;
                asked = 0;
                Start(mine, Share.PetOf(sender), first, second, seed, place, n[3]);
            }
            else if (sender != who) Start(Share.PetOf(who), Share.PetOf(sender), first, second, seed, place, n[3]);
            return true;
        }

        private static void Asked(Component player, long sender, int seed, Fighter first, Pet mine)
        {
            void No() => Share.Send($"{NoTag}|{sender}");
            if (mine is not { Alive: true } || Busy(mine) || asked != 0 || Refused.TryGetValue(sender, out float until) && Time.time < until)
            {
                No();
                return;
            }
            bool shown = Share.AskPlayer(sender, "battle", yes =>
            {
                // Things may have changed while the question was open.
                var theirs = Share.PetOf(sender);
                if (!yes || !mine.Alive || Busy(mine) || !player || theirs is not { Alive: true })
                {
                    Refused[sender] = Time.time + 30;
                    No();
                    return;
                }
                Vector3 a = QuestGame.Feet(player), b = QuestGame.Feet(QuestGame.Current), way = b - a;
                way.y = 0;
                var place = (a + b) / 2;
                // Beside the line between both players, so nobody stands in the fight.
                float angle = Quaternion.LookRotation(way.sqrMagnitude > .01f ? way : Vector3.forward).eulerAngles.y;
                if (way.magnitude < 3.4f) place += Quaternion.Euler(0, angle + 90, 0) * Vector3.forward * 1.6f;
                var second = mine.Card;
                Share.Send(FormattableString.Invariant($"{FightTag}|{sender}|{seed}|{first.Write()}|{second.Write()}|{place.x:F2}|{place.y:F2}|{place.z:F2}|{angle:F0}"));
                Start(theirs, mine, first, second, seed, place, angle);
            });
            if (!shown) No();
        }

        private static void Start(Pet a, Pet b, Fighter first, Fighter second, int seed, Vector3 place, float angle)
        {
            if (a is not { Alive: true } || b is not { Alive: true } || a == b || Busy(a) || Busy(b) || Fights.Count >= 4) return;
            Fights.Add(new Battle(a, b, first, second, seed, place, angle, false));
        }

        public static void Tick(Pet mine)
        {
            if (asked != 0 && Time.time > askedUntil)
            {
                asked = 0;
                mine?.Shout("wait");
            }
            for (int i = Fights.Count - 1; i >= 0; i--)
            {
                bool goes = false;
                try { goes = Fights[i].Tick(); }
                catch (Exception error) { MelonLogger.Warning("Pet Mod ATT | A battle was stopped: " + error.GetBaseException().Message); }
                if (goes) continue;
                Fights[i].End();
                Fights.RemoveAt(i);
            }
        }

        public static void Release()
        {
            foreach (var fight in Fights) fight.End();
            Fights.Clear();
            Refused.Clear();
            asked = 0;
        }
    }
}
