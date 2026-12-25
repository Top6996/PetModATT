using System;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;

namespace PetModATT.Client
{
    // Remembers where the pet house stands on every server, and shows the houses of friends.
    internal static class Homes
    {
        public const string Tag = PetNote.Tag + "H";
        private const string Key = "house ";
        private static readonly Dictionary<long, House> Friends = new();
        private static House mine;
        private static string server;
        private static float nextLook;
        public static Func<int, Pet> Make;

        public static bool Placed => mine != null;
        public static string Line => mine == null ? $"{Tag}|-" : $"{Tag}|{mine.Write()}";

        // The orb places the house in front of the player, or packs it up again.
        public static void Toggle()
        {
            Look();
            if (server == null) return;
            if (mine != null)
            {
                mine.Destroy();
                mine = null;
                Memory.Set(Key + server, "-");
                Share.Send(Line);
                MelonLogger.Msg("Pet Mod ATT | Pet house packed up.");
                return;
            }
            var player = QuestGame.Current;
            var forward = QuestGame.Head(player).forward;
            forward.y = 0;
            forward = forward.sqrMagnitude > .01f ? forward.normalized : Vector3.forward;
            var feet = QuestGame.Feet(player);
            var place = feet + forward * 2.8f;
            place.y = feet.y;
            if (Physics.Raycast(place + Vector3.up * 1.6f, Vector3.down, out var floor, 5, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) place = floor.point;
            // The door looks at the player.
            mine = new House(place, Quaternion.LookRotation(-forward).eulerAngles.y, true);
            Memory.Set(Key + server, mine.Write());
            Share.Send(Line);
            MelonLogger.Msg("Pet Mod ATT | Pet house placed.");
        }

        private static void Look()
        {
            string now = QuestGame.ServerId;
            if (string.IsNullOrEmpty(now) || now == "0") now = null;
            if (now == server) return;
            Clear();
            server = now;
            if (server != null && House.TryRead(Memory.Setting(Key + server, "-"), out var place, out float angle)) mine = new House(place, angle, true);
        }

        public static void Tick(Pet out_)
        {
            if (!QuestGame.Current || !QuestGame.Head(QuestGame.Current)) return;
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + 2;
                Look();
            }
            mine?.Tick(out_, Make);
            foreach (var house in Friends.Values) house.Tick(null, null);
        }

        public static bool Receive(long player, string line)
        {
            if (!line.StartsWith(Tag + "|", StringComparison.Ordinal)) return false;
            if (line.Length > 96) return true;
            string rest = line.Substring(Tag.Length + 1);
            bool standing = House.TryRead(rest, out var place, out float angle);
            if (!standing && rest != "-") return true;
            if (Friends.TryGetValue(player, out var old))
            {
                if (standing && (old.Place - place).sqrMagnitude < .01f && Mathf.Abs(old.Angle - angle) < 1) return true;
                old.Destroy();
                Friends.Remove(player);
            }
            if (standing && Friends.Count < 8) Friends[player] = new House(place, angle, false);
            return true;
        }

        private static void Clear()
        {
            mine?.Destroy();
            mine = null;
            foreach (var house in Friends.Values) house.Destroy();
            Friends.Clear();
        }

        public static void Release()
        {
            Clear();
            server = null;
            nextLook = 0;
        }
    }
}
