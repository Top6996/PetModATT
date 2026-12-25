using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace PetModATT.Client
{
    // What a friend's game needs to show the same pet. Kept as one short line of text.
    internal struct PetNote
    {
        public const string Tag = "PM4", AnswerTag = "PM4A";
        public int Kind, Size, Trick, Outfit;
        // The second pet of a fusion, or -1.
        public int Fusion;
        // 0 on foot, 1 on the shoulder, 2 carrying the player.
        public int Riding;
        public Errand Errand;
        public long Player;
        public Vector3 Point;

        public string Write()
        {
            string line = $"{Tag}|{Kind}|{Size}|{Riding}|{(int)Errand}|{Trick}|{Outfit}|{Fusion}";
            if (Errand is Errand.Visit or Errand.Ask) line += "|" + Player;
            if (Errand == Errand.Ask) line += FormattableString.Invariant($"|{Point.x:F2}|{Point.y:F2}|{Point.z:F2}");
            else if (Errand is Errand.Go or Errand.Guard or Errand.Fetch or Errand.Bring) line += FormattableString.Invariant($"|{Point.x:F2}|{Point.y:F2}|{Point.z:F2}");
            return line;
        }

        // Other players' text is never trusted: anything unexpected is ignored.
        public static bool TryRead(string line, out PetNote note)
        {
            note = default;
            if (line == null || line.Length > 96) return false;
            var part = line.Split('|');
            if (part.Length < 8 || part[0] != Tag) return false;
            var n = new int[7];
            for (int i = 0; i < 7; i++)
                if (!int.TryParse(part[i + 1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n[i])) return false;
            if (n[0] < -1 || n[0] >= PetKind.All.Length || n[1] < 0 || n[1] >= Pet.Sizes.Length || n[2] < 0 || n[2] > 2 || n[3] < 0 || n[3] > (int)Errand.Guard || n[4] < 0 || n[4] > Pet.LastTrick) return false;
            note.Kind = n[0];
            note.Size = n[1];
            note.Riding = n[2];
            note.Errand = (Errand)n[3];
            note.Trick = n[4];
            if (n[5] < 0) return false;
            note.Outfit = n[5];
            if (n[6] < -1 || n[6] >= PetKind.All.Length || n[6] >= 0 && n[6] == n[0]) return false;
            note.Fusion = n[6];
            if (note.Errand == Errand.Visit) return part.Length == 9 && long.TryParse(part[8], NumberStyles.None, CultureInfo.InvariantCulture, out note.Player);
            if (note.Errand == Errand.None) return part.Length == 8;
            int first = 8;
            if (note.Errand == Errand.Ask)
            {
                if (part.Length != 12 || !long.TryParse(part[8], NumberStyles.None, CultureInfo.InvariantCulture, out note.Player)) return false;
                first = 9;
            }
            if (part.Length != first + 3) return false;
            var p = new float[3];
            for (int i = 0; i < 3; i++)
                if (!float.TryParse(part[first + i], NumberStyles.Float, CultureInfo.InvariantCulture, out p[i]) || !(Math.Abs(p[i]) < 100000)) return false;
            note.Point = new Vector3(p[0], p[1], p[2]);
            return true;
        }
    }

    // Friends with this mod see each other's pets. The game already passes a short text along with a player's
    // body message, and the server hands it to everyone near. No server mod is needed, and others notice nothing.
    internal static class Share
    {
        private const float MinimumGap = .6f;
        private const int MostFriends = 8;

        private sealed class Friend
        {
            public Component Player;
            public Pet Pet;
            public int Kind = -1;
            public float NextNote;
        }

        private static readonly List<Friend> Friends = new();
        private static readonly Queue<(object Body, string Line)> Inbox = new();
        private static object reading;
        private static string waiting;
        private static float nextSend, nextCount;
        private static int around;
        private static bool ready, warned, announced;
        private static Func<int, Pet> make;
        private static Pet mine;
        private static readonly HashSet<long> Known = new();
        private static Question question;
        private static Action<bool> onAnswer;
        // Answers, battles and houses. Sent before the pet itself, one at a time.
        private static readonly Queue<string> Letters = new();
        public static Func<string, GameObject> MakeOrb;

        // Whether this player has shown that they use the mod too.
        public static bool HasMod(Component player) => player && Known.Contains(QuestGame.Id(player));

        public static Pet PetOf(long player)
        {
            foreach (var friend in Friends)
                if (friend.Player && QuestGame.Id(friend.Player) == player) return friend.Pet;
            return null;
        }

        public static void Send(string line)
        {
            if (Letters.Count < 12) Letters.Enqueue(line);
        }

        // Yes and no orbs in front of the player. False if another question is still open.
        public static bool AskPlayer(long asker, string icon, Action<bool> answered)
        {
            if (question != null || MakeOrb == null) return false;
            question = new Question(asker, null, MakeOrb("yes"), MakeOrb("no"), MakeOrb(icon));
            onAnswer = answered;
            return true;
        }

        public static void Install(HarmonyLib.Harmony harmony, Func<int, Pet> factory)
        {
            make = factory;
            var body = QuestGame.GameType("CharacterIKController");
            var message = QuestGame.GameType("IKControllerMessage");
            var sync = AccessTools.DeclaredMethod(body, "SyncWithRemote") ?? throw new MissingMethodException(body.FullName, "SyncWithRemote");
            var serialize = AccessTools.DeclaredMethod(message, "Serialize") ?? throw new MissingMethodException(message.FullName, "Serialize");
            harmony.Patch(sync, new HarmonyMethod(typeof(Share), nameof(BeforeRead)), new HarmonyMethod(typeof(Share), nameof(AfterRead)));
            harmony.Patch(serialize, postfix: new HarmonyMethod(typeof(Share), nameof(AfterSerialize)));
            ready = true;
        }

        private static void BeforeRead(object __instance) => reading = __instance;
        private static void AfterRead() => reading = null;

        private static void AfterSerialize(object __instance)
        {
            if (reading == null) return;
            try
            {
                if ((bool)QuestGame.Read(__instance, "IsControlActive")) return;
                var line = QuestGame.Read(__instance, "OutOfBodyMessage") as string;
                if (line != null && line.StartsWith(PetNote.Tag, StringComparison.Ordinal) && Inbox.Count < 32) Inbox.Enqueue((reading, line));
            }
            catch (Exception error) { Warn("reading a friend's pet", error); }
        }

        private static void Warn(string what, Exception error)
        {
            if (!warned) MelonLogger.Warning($"Pet Mod ATT | Problem {what}: " + error.GetBaseException().Message);
            warned = true;
        }

        // Only the newest state matters, so quick changes become one message.
        public static void Tell(PetNote note)
        {
            // Keep a trick that has not been sent yet.
            if (waiting != null && note.Trick == 0 && PetNote.TryRead(waiting, out var old) && old.Kind == note.Kind && old.Errand == note.Errand) note.Trick = old.Trick;
            waiting = note.Write();
        }

        public static void Tick(Pet pet)
        {
            mine = pet;
            if (!ready) return;
            try { QuestGame.FinishTakingOut(); }
            catch (Exception error) { Warn("letting go of an item", error); }
            TickQuestion();
            while (Inbox.Count > 0)
            {
                var (body, line) = Inbox.Dequeue();
                try { Receive(body, line); }
                catch (Exception error) { Warn("showing a friend's pet", error); }
            }
            // Someone new nearby has not heard about the pet yet.
            if (Time.time >= nextCount && QuestGame.Current)
            {
                nextCount = Time.time + 5;
                int count = 0;
                foreach (var player in QuestGame.Near()) if (player) count++;
                // Without a pet this only says: I have the mod.
                if (count > around)
                {
                    waiting ??= Present();
                    if (Homes.Placed) Send(Homes.Line);
                }
                around = count;
            }
            if (Letters.Count > 0 && Time.time >= nextSend)
            {
                nextSend = Time.time + MinimumGap;
                try { if (QuestGame.SendBodyText(Letters.Peek())) Letters.Dequeue(); }
                catch (Exception error)
                {
                    Letters.Dequeue();
                    Warn("answering a friend", error);
                }
            }
            if (waiting != null && Time.time >= nextSend)
            {
                nextSend = Time.time + MinimumGap;
                try
                {
                    if (QuestGame.SendBodyText(waiting))
                    {
                        if (!announced) MelonLogger.Msg("Pet Mod ATT | Pet shared with friends nearby.");
                        announced = true;
                        waiting = null;
                    }
                }
                catch (Exception error)
                {
                    waiting = null;
                    Warn("sharing the pet", error);
                }
            }
            for (int i = Friends.Count - 1; i >= 0; i--)
            {
                var friend = Friends[i];
                bool fine = friend.Player;
                try { fine = fine && (friend.Pet == null || friend.Pet.Tick()); }
                catch (Exception error)
                {
                    fine = false;
                    Warn("moving a friend's pet", error);
                }
                if (fine) continue;
                friend.Pet?.Destroy();
                Friends.RemoveAt(i);
            }
        }

        private static string Present() => mine != null ? mine.Note(false).Write() : new PetNote { Kind = -1, Fusion = -1 }.Write();

        private static void TickQuestion()
        {
            if (question == null) return;
            bool? said;
            try { said = question.Tick(); }
            catch (Exception error)
            {
                Warn("asking", error);
                said = false;
            }
            if (said == null) return;
            if (onAnswer != null)
            {
                var tell = onAnswer;
                onAnswer = null;
                question.Close();
                question = null;
                try { tell(said == true); }
                catch (Exception error) { Warn("answering a challenge", error); }
                return;
            }
            // Yes only counts when the item could really be let go.
            if (said == true)
                try { said = question.Release(); }
                catch (Exception error)
                {
                    Warn("handing the item over", error);
                    said = false;
                }
            Send($"{PetNote.AnswerTag}|{question.Asker}|{(said == true ? 1 : 0)}");
            question.Close();
            question = null;
        }

        private static void ReceiveAnswer(Component player, string line)
        {
            var part = line.Split('|');
            if (part.Length != 3 || !long.TryParse(part[1], NumberStyles.None, CultureInfo.InvariantCulture, out long asker) || part[2] is not ("0" or "1")) return;
            bool yes = part[2] == "1";
            long wearer = QuestGame.Id(player);
            // Our own pet asked, or a friend's pet that we are watching.
            if (asker == QuestGame.Id(QuestGame.Current))
            {
                if (mine != null && mine.IsAsking(wearer)) mine.Answer(yes);
                return;
            }
            foreach (var friend in Friends)
                if (friend.Player && QuestGame.Id(friend.Player) == asker && friend.Pet != null && friend.Pet.IsAsking(wearer)) friend.Pet.Answer(yes);
        }

        private static void Receive(object body, string line)
        {
            if (line.StartsWith(PetNote.AnswerTag, StringComparison.Ordinal))
            {
                var from = QuestGame.Read(body, "playerCharacter") as Component;
                if (from && !(bool)QuestGame.Read(from, "IsLocalPlayer")) ReceiveAnswer(from, line);
                return;
            }
            var writer = QuestGame.Read(body, "playerCharacter") as Component;
            if (writer && !(bool)QuestGame.Read(writer, "IsLocalPlayer") && (Homes.Receive(QuestGame.Id(writer), line) || Arena.Receive(writer, line, mine))) return;
            if (!PetNote.TryRead(line, out var note)) return;
            var player = QuestGame.Read(body, "playerCharacter") as Component;
            if (!player || (bool)QuestGame.Read(player, "IsLocalPlayer")) return;
            // First sign of a friend with the mod: let them know we have it too.
            if (Known.Add(QuestGame.Id(player)))
            {
                waiting ??= Present();
                if (Homes.Placed) Send(Homes.Line);
            }
            if (note.Errand == Errand.Ask && note.Player == QuestGame.Id(QuestGame.Current)) Ask(player, note);
            var friend = Friends.Find(x => x.Player == player);
            if (friend == null)
            {
                if (note.Kind < 0 || Friends.Count >= MostFriends) return;
                Friends.Add(friend = new Friend { Player = player });
                MelonLogger.Msg("Pet Mod ATT | Showing a friend's pet.");
            }
            if (Time.time < friend.NextNote) return;
            friend.NextNote = Time.time + .15f;
            if (note.Kind != friend.Kind)
            {
                friend.Pet?.Destroy();
                friend.Pet = null;
                friend.Kind = note.Kind;
                if (note.Kind < 0) return;
                friend.Pet = make(note.Kind);
                friend.Pet.Remote = true;
                friend.Pet.Show(player);
            }
            friend.Pet?.Follow(note);
        }

        private static void Ask(Component player, PetNote note)
        {
            if (question != null || MakeOrb == null) return;
            var wanted = QuestGame.PickupNear(note.Point, 1.2f, QuestGame.IsMineAndStored);
            if (wanted) question = new Question(QuestGame.Id(player), wanted, MakeOrb("yes"), MakeOrb("no"));
        }

        public static void Release()
        {
            question?.Close();
            question = null;
            onAnswer = null;
            Letters.Clear();
            foreach (var friend in Friends) friend.Pet?.Destroy();
            Friends.Clear();
        }
    }
}
