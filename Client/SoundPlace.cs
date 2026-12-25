using System;

namespace PetModATT.Client
{
    // Where the pet is, seen from the player's head: metres to the right, up and forward.
    internal readonly struct SoundPlace
    {
        public readonly float X, Y, Z;
        public SoundPlace(float x, float y, float z) { X = x; Y = y; Z = z; }

        public float Distance => (float)Math.Sqrt(X * X + Y * Y + Z * Z);

        // Quieter with distance, like a real animal. Full volume within arm's reach.
        public float Loudness => 1 / (float)Math.Pow(Math.Max(1, Distance / .9f), 1.15);

        // Plain left and right volumes for the backup output.
        public void Volumes(float gain, out float left, out float right)
        {
            float side = Math.Clamp(X / Math.Max(Distance, .15f), -1, 1), level = gain * Loudness;
            if (Z < 0) level *= .85f;
            left = Math.Clamp(level * (float)Math.Sqrt((1 - side * .9f) / 2) * 1.35f, 0, 1);
            right = Math.Clamp(level * (float)Math.Sqrt((1 + side * .9f) / 2) * 1.35f, 0, 1);
        }
    }

    // Two-ear sound. Each ear hears its own delay, loudness and muffling, which is how people locate a sound.
    internal sealed class Binaural
    {
        public const int Rate = 32000;
        private const int DelayLine = 64;

        private struct Ear
        {
            public float Delay, Gain, Tone, Memory;
        }

        private readonly float[] history = new float[DelayLine];
        private Ear left, right;
        private int head;
        private bool placed;

        private static void Aim(SoundPlace place, float ear, out float delay, out float gain, out float tone)
        {
            float distance = Math.Max(place.Distance, .15f);
            float side = Math.Clamp(place.X * ear / distance, -1, 1);          // 1 faces this ear, -1 is behind the head
            float shadow = Math.Max(0, -side), behind = Math.Clamp(-place.Z / distance, 0, 1);
            float angle = (float)Math.Asin(side);
            delay = 14 - 4.08f * (angle + side);                               // samples, up to 0.65 ms between ears
            gain = place.Loudness * (.84f + .26f * side - .06f * shadow);
            float cutoff = 15000 * (1 - .68f * shadow) * (1 - .45f * behind) / (1 + Math.Max(0, distance - 3) * .12f);
            tone = 1 - (float)Math.Exp(-2 * Math.PI * Math.Clamp(cutoff, 900, 15000) / Rate);
        }

        // Adds nothing: writes interleaved stereo for one short block of mono input.
        public void Render(float[] mono, int count, SoundPlace place, short[] stereo)
        {
            Aim(place, -1, out float ld, out float lg, out float lt);
            Aim(place, 1, out float rd, out float rg, out float rt);
            if (!placed)
            {
                left.Delay = ld; left.Gain = lg; left.Tone = lt;
                right.Delay = rd; right.Gain = rg; right.Tone = rt;
                placed = true;
            }
            for (int i = 0; i < count; i++)
            {
                head = (head + 1) % DelayLine;
                history[head] = mono[i];
                stereo[i * 2] = Hear(ref left, ld, lg, lt);
                stereo[i * 2 + 1] = Hear(ref right, rd, rg, rt);
            }
        }

        private short Hear(ref Ear ear, float delay, float gain, float tone)
        {
            const float glide = .0025f;                                        // no clicks while the head turns
            ear.Delay += (delay - ear.Delay) * glide;
            ear.Gain += (gain - ear.Gain) * glide;
            ear.Tone += (tone - ear.Tone) * glide;
            int whole = (int)ear.Delay;
            float part = ear.Delay - whole;
            float a = history[(head - whole + DelayLine) % DelayLine], b = history[(head - whole - 1 + DelayLine) % DelayLine];
            ear.Memory += (a + (b - a) * part - ear.Memory) * ear.Tone;
            float value = ear.Memory * ear.Gain;
            // Soft limit instead of harsh clipping.
            if (value > .8f || value < -.8f) value = Math.Sign(value) * (.8f + .2f * (float)Math.Tanh((Math.Abs(value) - .8f) * 5));
            return (short)(value * 32767);
        }
    }
}
