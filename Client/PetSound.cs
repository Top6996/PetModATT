using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using MelonLoader;
using MelonLoader.Utils;

namespace PetModATT.Client
{
    internal interface ISoundOutput : IDisposable
    {
        string Name { get; }
        void Load(string sound, string path);
        // False means the sound is still loading or was refused.
        bool Play(string sound, float gain, float rate, int pet, SoundPlace place);
        // Follows the pet and the player's head while a sound plays.
        void Place(int pet, SoundPlace place);
        // Set when a background thread hits a problem.
        Exception Failure { get; }
        void Stop();
    }

    // The game disables Unity audio and uses Wwise. Pet sounds therefore go straight to Android.
    internal static class PetSound
    {
        private static readonly string[] Names = Array.ConvertAll(Array.FindAll(typeof(PetSound).Assembly.GetManifestResourceNames(),
            name => name.EndsWith(".wav", StringComparison.Ordinal)), name => name[..^4]);
        private static readonly Dictionary<string, string[]> Groups = new();

        private static readonly Dictionary<string, float> Lengths = new();

        // Seconds, straight from the size of the recording: 32,000 samples of two bytes each second.
        public static float Seconds(string sound)
        {
            if (Lengths.TryGetValue(sound, out float seconds)) return seconds;
            using var stream = typeof(PetSound).Assembly.GetManifestResourceStream(sound + ".wav");
            return Lengths[sound] = stream == null ? 0 : (stream.Length - 44) / 64000f;
        }

        // All recordings for one situation: trump-hello finds trump-hello1, trump-hello2 and so on.
        public static string[] Lines(string group)
        {
            if (!Groups.TryGetValue(group, out var lines))
                Groups[group] = lines = Array.FindAll(Names, name => name.StartsWith(group, StringComparison.Ordinal) &&
                    (name.Length == group.Length || int.TryParse(name[group.Length..], out _)));
            return lines;
        }

        private static readonly Queue<Func<ISoundOutput>> Outputs = new();
        private static ISoundOutput output;
        private static Task<string> files;
        private static bool started, announced;
        private struct Order
        {
            public string Sound;
            public float Gain, Rate;
            public int Pet;
        }

        // Several sounds can start in the same moment: a voice, a blow, and a blast.
        private const int Longest = 8;
        private static readonly List<Order> Waiting = new();
        private static readonly Dictionary<int, SoundPlace> Places = new();
        private static Order? last;
        private static long lastAt, nextPlace;
        private static int retries;
        private static long nextAttempt;

        public static void Begin()
        {
            Outputs.Clear();
            Outputs.Enqueue(() => new AndroidAudio());
            Outputs.Enqueue(() => new AndroidSoundPool());
            files = Task.Run(WriteFiles);
        }

        private static string WriteFiles()
        {
            var folder = Path.Combine(MelonEnvironment.UserDataDirectory, "PetModATT");
            Directory.CreateDirectory(folder);
            foreach (string name in Names)
            {
                var wav = PetData.Resource(name + ".wav");
                var path = Path.Combine(folder, name + ".wav");
                if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(wav)) File.WriteAllBytes(path, wav);
            }
            return folder;
        }

        private static void Start()
        {
            if (started || files == null || !files.IsCompleted) return;
            started = true;
            NextOutput(null);
        }

        private static void NextOutput(Exception problem)
        {
            if (problem != null)
                MelonLogger.Warning($"Pet Mod ATT | {output?.Name ?? "Sound output"} unavailable: {problem.GetBaseException().Message}");
            Close();
            while (Outputs.Count > 0)
            {
                try
                {
                    var folder = files.GetAwaiter().GetResult();
                    output = Outputs.Dequeue()();
                    foreach (string name in Names) output.Load(name, Path.Combine(folder, name + ".wav"));
                    MelonLogger.Msg($"Pet Mod ATT | Sound ready through {output.Name}.");
                    announced = false;
                    return;
                }
                catch (Exception error)
                {
                    MelonLogger.Warning($"Pet Mod ATT | {output?.Name ?? "Sound output"} unavailable: {error.GetBaseException().Message}");
                    Close();
                }
            }
            MelonLogger.Error("Pet Mod ATT | No Android sound output worked. Pets will be silent.");
        }

        private static void Close()
        {
            try { output?.Dispose(); }
            catch (Exception error) { MelonLogger.Warning("Pet Mod ATT | Sound cleanup: " + error.GetBaseException().Message); }
            output = null;
        }

        public static void Play(int source, string sound, float volume = 1, float pitch = 1)
        {
            // One source says one thing at a time. When it gets too much, the oldest effect is left out, never a voice.
            Waiting.RemoveAll(x => x.Pet == source && source > -10);
            if (Waiting.Count >= Longest) Waiting.RemoveAt(Math.Max(0, Waiting.FindIndex(x => x.Pet <= -10)));
            Waiting.Add(new Order { Sound = sound, Gain = Math.Clamp(volume, 0, 1.5f), Rate = Math.Clamp(pitch, .5f, 2), Pet = source });
            retries = 16;
            if (Waiting.Count == 1) nextAttempt = 0;
        }

        // A pet's position as heard from the player's head.
        public static void Move(int source, SoundPlace at) => Places[source] = at;
        public static void Forget(int source) => Places.Remove(source);
        private static SoundPlace PlaceOf(int source) => Places.TryGetValue(source, out var at) ? at : new SoundPlace(0, 0, 1);

        public static void Poll()
        {
            Start();
            if (output?.Failure != null)
            {
                // Repeat the sound that was lost. Decide before the backup loads, which can take a while.
                bool repeat = Waiting.Count == 0 && Environment.TickCount64 - lastAt < 1500;
                NextOutput(output.Failure);
                if (repeat && last is { } lost) Waiting.Add(lost);
            }
            if (output != null && Environment.TickCount64 >= nextPlace && Environment.TickCount64 - lastAt < 12000)
            {
                nextPlace = Environment.TickCount64 + 30;
                try
                {
                    foreach (var at in Places) output.Place(at.Key, at.Value);
                }
                catch (Exception error) { NextOutput(error); }
            }
            if (Waiting.Count == 0 || output == null || Environment.TickCount64 < nextAttempt) return;
            try
            {
                while (Waiting.Count > 0)
                {
                    var order = Waiting[0];
                    if (output.Play(order.Sound, order.Gain, order.Rate, order.Pet, PlaceOf(order.Pet)))
                    {
                        if (!announced) MelonLogger.Msg($"Pet Mod ATT | {output.Name} is playing {order.Sound}.");
                        announced = true;
                        last = order;
                        lastAt = Environment.TickCount64;
                        retries = 16;
                        Waiting.RemoveAt(0);
                        continue;
                    }
                    if (--retries > 0) nextAttempt = Environment.TickCount64 + 125;
                    else
                    {
                        retries = 16;
                        NextOutput(new InvalidOperationException("playback was refused 16 times."));
                    }
                    return;
                }
            }
            catch (Exception error) { NextOutput(error); }
        }

        public static void Stop()
        {
            Waiting.Clear();
            try { output?.Stop(); }
            catch (Exception error) { NextOutput(error); }
        }

        public static void Release()
        {
            Waiting.Clear();
            Outputs.Clear();
            Close();
        }
    }
}
