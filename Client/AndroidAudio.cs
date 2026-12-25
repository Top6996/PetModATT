using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace PetModATT.Client
{
    // Main output: Android's native AAudio with two-ear positioning. It needs neither Unity nor Java.
    internal sealed class AndroidAudio : ISoundOutput
    {
        private const string Library = "libaaudio.so";
        private const int Pcm16 = 1, Stereo = 2, Block = 320, IdleBlocks = 200;

        [DllImport(Library)] private static extern int AAudio_createStreamBuilder(out IntPtr builder);
        [DllImport(Library)] private static extern void AAudioStreamBuilder_setFormat(IntPtr builder, int format);
        [DllImport(Library)] private static extern void AAudioStreamBuilder_setChannelCount(IntPtr builder, int channels);
        [DllImport(Library)] private static extern void AAudioStreamBuilder_setSampleRate(IntPtr builder, int rate);
        [DllImport(Library)] private static extern int AAudioStreamBuilder_openStream(IntPtr builder, out IntPtr stream);
        [DllImport(Library)] private static extern int AAudioStreamBuilder_delete(IntPtr builder);
        [DllImport(Library)] private static extern int AAudioStream_requestStart(IntPtr stream);
        [DllImport(Library)] private static extern int AAudioStream_requestStop(IntPtr stream);
        [DllImport(Library)] private static extern int AAudioStream_close(IntPtr stream);
        [DllImport(Library)] private static extern unsafe int AAudioStream_write(IntPtr stream, short* data, int frames, long timeout);

        private sealed class Voice
        {
            public float[] Samples;
            public float At, Gain, Rate;
            public int Pet;
            public readonly Binaural Ears = new();
            public bool Done;
            public int Tail;
        }

        private readonly Dictionary<string, string> paths = new();
        private readonly Dictionary<string, float[]> sounds = new();
        private readonly List<Voice> voices = new();
        private Thread worker;
        private readonly Dictionary<int, SoundPlace> positions = new();
        private volatile Exception failure;
        private volatile bool closing;

        public string Name => "Android AAudio 3D sound";
        public Exception Failure => failure;

        // Read on first use, so starting the game does not wait for every recording.
        public void Load(string sound, string path) => paths[sound] = path;

        internal static float[] Samples(byte[] wav)
        {
            if (wav.Length < 46 || BitConverter.ToInt16(wav, 20) != 1 || BitConverter.ToInt16(wav, 22) != 1 ||
                BitConverter.ToInt32(wav, 24) != Binaural.Rate || BitConverter.ToInt16(wav, 34) != 16 ||
                BitConverter.ToInt32(wav, 40) != wav.Length - 44) throw new InvalidDataException("Unexpected sound format.");
            var pcm = MemoryMarshal.Cast<byte, short>(wav.AsSpan(44));
            var result = new float[pcm.Length];
            for (int i = 0; i < pcm.Length; i++) result[i] = pcm[i] / 32768f;
            return result;
        }

        private static void Check(int result, string step)
        {
            if (result < 0) throw new InvalidOperationException($"{step} returned {result}.");
        }

        private static IntPtr Open()
        {
            Check(AAudio_createStreamBuilder(out var builder), "AAudio builder");
            try
            {
                AAudioStreamBuilder_setFormat(builder, Pcm16);
                AAudioStreamBuilder_setChannelCount(builder, Stereo);
                AAudioStreamBuilder_setSampleRate(builder, Binaural.Rate);
                Check(AAudioStreamBuilder_openStream(builder, out var stream), "AAudio open");
                return stream;
            }
            finally { AAudioStreamBuilder_delete(builder); }
        }

        public bool Play(string sound, float gain, float rate, int pet, SoundPlace place)
        {
            if (failure != null) throw failure;
            if (!sounds.TryGetValue(sound, out var samples)) sounds[sound] = samples = Samples(File.ReadAllBytes(paths[sound]));
            lock (voices)
            {
                positions[pet] = place;
                if (voices.Count >= 10)
                {
                    // Leave out the oldest effect first. Voices are heard to the end.
                    int oldest = voices.FindIndex(x => x.Pet <= -10);
                    voices.RemoveAt(Math.Max(0, oldest));
                }
                voices.Add(new Voice { Samples = samples, Gain = gain, Rate = rate, Pet = pet });
                if (worker != null) return true;
                worker = new Thread(Work) { IsBackground = true, Name = "Pet sound" };
                worker.Start();
            }
            return true;
        }

        public void Place(int pet, SoundPlace place)
        {
            lock (voices) positions[pet] = place;
        }

        // Every voice is heard from its own pet. Returns false when none is left.
        private bool Mix(float[] mono, short[] one, int[] sum)
        {
            Array.Clear(sum, 0, sum.Length);
            for (int v = voices.Count - 1; v >= 0; v--)
            {
                var voice = voices[v];
                Array.Clear(mono, 0, mono.Length);
                for (int i = 0; i < mono.Length && !voice.Done; i++)
                {
                    int index = (int)voice.At;
                    if (index + 1 >= voice.Samples.Length)
                    {
                        voice.Done = true;
                        break;
                    }
                    mono[i] = (voice.Samples[index] + (voice.Samples[index + 1] - voice.Samples[index]) * (voice.At - index)) * voice.Gain;
                    voice.At += voice.Rate;
                }
                voice.Ears.Render(mono, mono.Length, positions[voice.Pet], one);
                for (int i = 0; i < sum.Length; i++) sum[i] += one[i];
                // One more block lets the ear delay ring out.
                if (voice.Done && voice.Tail++ > 0) voices.RemoveAt(v);
            }
            return voices.Count > 0;
        }

        // Runs off the main thread and never touches the game.
        private unsafe void Work()
        {
            var stream = IntPtr.Zero;
            try
            {
                stream = Open();
                Check(AAudioStream_requestStart(stream), "AAudio start");
                var mono = new float[Block];
                var stereo = new short[Block * 2];
                var one = new short[Block * 2];
                var sum = new int[Block * 2];
                int idle = 0;
                while (!closing)
                {
                    lock (voices)
                    {
                        idle = Mix(mono, one, sum) ? 0 : idle + 1;
                        // Close after two quiet seconds. Play starts a new worker.
                        if (idle > IdleBlocks)
                        {
                            worker = null;
                            break;
                        }
                    }
                    for (int i = 0; i < sum.Length; i++) stereo[i] = (short)Math.Clamp(sum[i], -32767, 32767);
                    fixed (short* data = stereo)
                        for (int frame = 0; frame < Block;)
                        {
                            int written = AAudioStream_write(stream, data + frame * 2, Block - frame, 500_000_000);
                            Check(written, "AAudio write");
                            if (written == 0) throw new TimeoutException("AAudio stopped accepting sound.");
                            frame += written;
                        }
                }
                AAudioStream_requestStop(stream);
            }
            catch (Exception error) { failure = error; }
            finally { if (stream != IntPtr.Zero) AAudioStream_close(stream); }
        }

        public void Stop()
        {
            lock (voices) voices.Clear();
        }

        public void Dispose()
        {
            closing = true;
            Stop();
        }
    }
}
