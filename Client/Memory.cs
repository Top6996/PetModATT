using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MelonLoader;

namespace PetModATT.Client
{
    // What a pet remembers after the game is closed. One small text file, only on this headset.
    internal sealed class Memory
    {
        // Friendship needed for each level.
        private static readonly int[] Steps = { 0, 15, 40, 80, 140, 220, 330, 470, 650, 900 };
        private static readonly Dictionary<string, Memory> All = new();
        private static readonly Dictionary<string, string> Settings = new();
        private static string file;
        private static bool changed, warned;
        private static float nextSave;
        // One save at a time, and never an older one last.
        private static readonly object Gate = new();
        private static int saves, written;

        private readonly Dictionary<string, float> numbers = new();

        public static void Open(string folder)
        {
            file = Path.Combine(folder, "memory.txt");
            All.Clear();
            Settings.Clear();
            try
            {
                if (!File.Exists(file)) return;
                foreach (string line in File.ReadAllLines(file))
                {
                    // pet, then name, then value
                    var part = line.Split('\t');
                    if (part.Length != 3) continue;
                    if (part[0] == "*") Settings[part[1]] = part[2];
                    else if (float.TryParse(part[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && !float.IsNaN(value)) Of(part[0]).numbers[part[1]] = value;
                }
            }
            catch (Exception error) { MelonLogger.Warning("Pet Mod ATT | The pets forgot everything: " + error.Message); }
        }

        public static Memory Of(string pet)
        {
            if (!All.TryGetValue(pet, out var memory)) All[pet] = memory = new Memory();
            return memory;
        }

        public float this[string name]
        {
            get => numbers.TryGetValue(name, out float value) ? value : 0;
            set
            {
                numbers[name] = value;
                changed = true;
            }
        }

        // Days since 2020, so the time away can be told.
        public static float Today => (float)(DateTime.UtcNow - new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalDays;

        public int Level
        {
            get
            {
                int level = 0;
                while (level < Steps.Length && this["bond"] >= Steps[level]) level++;
                return level;
            }
        }

        public const int Highest = 10;
        // Points still missing for the next level.
        public int Missing => Level >= Steps.Length ? 0 : (int)Math.Ceiling(Steps[Level] - this["bond"]);

        // Returns true when the friendship reaches a new level.
        public bool Bond(float amount)
        {
            int before = Level;
            this["bond"] += amount;
            return Level > before;
        }

        // Moves that got a reaction are chosen more often.
        public float Taste(int move) => 1 + Math.Clamp(this["likes" + move], -.7f, 4);
        public void Liked(int move, float amount) => this["likes" + move] = Math.Clamp(this["likes" + move] + amount, -.7f, 4);

        // Creatures by name: how much each one has hurt this player.
        public float Danger(string creature) => this["danger " + creature];
        public void Hurt(string creature, float amount) => this["danger " + creature] = Math.Min(10, Danger(creature) + amount);

        // Players by number: how often this pet met them.
        public int Met(long player) => (int)this["met " + player];
        public void Meet(long player) => this["met " + player] = Met(player) + 1;

        // The part of the map, eight metres wide, where the most time was spent.
        public static string Cell(float x, float z) => "place " + (int)Math.Floor(x / 8) + " " + (int)Math.Floor(z / 8);

        public string Home(out float minutes)
        {
            minutes = 0;
            string best = null;
            foreach (var pair in numbers)
                if (pair.Key.StartsWith("place ", StringComparison.Ordinal) && pair.Value > minutes) (best, minutes) = (pair.Key, pair.Value);
            return best;
        }

        // Old, unimportant places are dropped so the file stays small.
        private void Tidy()
        {
            var places = numbers.Where(x => x.Key.StartsWith("place ", StringComparison.Ordinal)).OrderByDescending(x => x.Value).Skip(40).Select(x => x.Key).ToList();
            foreach (string place in places) numbers.Remove(place);
        }

        public static string Setting(string name, string otherwise) => Settings.TryGetValue(name, out var value) ? value : otherwise;

        public static void Set(string name, string value)
        {
            if (Settings.TryGetValue(name, out var old) && old == value) return;
            Settings[name] = value;
            changed = true;
        }

        public static void Tick(float now)
        {
            if (!changed || now < nextSave) return;
            nextSave = now + 20;
            Save(false);
        }

        public static void Save(bool wait)
        {
            if (file == null || !changed) return;
            changed = false;
            var lines = new List<string>();
            foreach (var pair in Settings) lines.Add("*\t" + pair.Key + "\t" + pair.Value);
            foreach (var pet in All)
            {
                pet.Value.Tidy();
                foreach (var pair in pet.Value.numbers) lines.Add(pet.Key + "\t" + pair.Key.Replace('\t', ' ') + "\t" + pair.Value.ToString("R", CultureInfo.InvariantCulture));
            }
            string path = file;
            int number = ++saves;
            var work = Task.Run(() =>
            {
                try
                {
                    lock (Gate)
                    {
                        // Something newer is already on its way.
                        if (number < written) return;
                        written = number;
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        // Write next to the old file first, so a crash can never destroy the memory.
                        File.WriteAllLines(path + ".new", lines);
                        File.Move(path + ".new", path, true);
                    }
                }
                catch (Exception error)
                {
                    if (!warned) MelonLogger.Warning("Pet Mod ATT | The memory could not be saved: " + error.Message);
                    warned = true;
                }
            });
            if (wait) work.Wait(2000);
        }
    }
}
