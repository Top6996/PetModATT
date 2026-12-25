using System;

namespace PetModATT.Client
{
    // Blends clips with plain floats. Only the final pose touches Unity.
    internal sealed class PetAnimator
    {
        public const int Idle = 0, Walk = 1, Run = 2, Pet = 3, Sleep = 4, Sit = 5, Spin = 6, Flip = 7, Dance = 8, EmoteA = 9, EmoteB = 10, Bump = 11, Grab = 12, Offer = 13, Jump = 14;
        private const float MaxStepsPerSecond = 3.6f;

        private static readonly int[] Timed = { Idle, Pet, Sleep, Sit, Spin, Flip, Dance, EmoteA, EmoteB, Bump, Grab, Offer, Jump };
        private int lastTrick;
        private readonly PetData data;
        private readonly float scale;
        private readonly float[] weights = { 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
        private readonly float[] phases = new float[15];
        public readonly float[] Rotation, Position, Scale;
        public readonly bool[] Moves, Resizes;

        public float SleepWeight => weights[Sleep];
        public float Weight(int clip) => weights[clip];
        public float Phase(int clip) => phases[clip];
        public float Seconds(int clip) => data.Clips[clip].Seconds;
        public void SetPhase(int clip, float phase) => phases[clip] = phase;

        public PetAnimator(PetData source, float size)
        {
            data = source;
            scale = size;
            string[] expected = { "idle", "walk", "run", "pet", "sleep", "sit", "spin", "flip", "dance", "emote1", "emote2", "bump", "grab", "offer", "jump" };
            for (int i = 0; i < expected.Length; i++)
                if (data.Clips[i].Name != expected[i]) throw new InvalidOperationException("Clip order.");
            int count = data.Bones.Length;
            Rotation = new float[count * 4];
            Position = new float[count * 3];
            Scale = new float[count * 3];
            Moves = new bool[count];
            Resizes = new bool[count];
            for (int b = 0; b < count; b++)
                foreach (var clip in data.Clips)
                    for (int f = 0; f < clip.Frames; f++)
                        for (int k = 0; k < 3; k++)
                        {
                            int i = (f * count + b) * 3 + k;
                            Moves[b] |= Math.Abs(clip.Position[i] - data.Clips[0].Position[b * 3 + k]) > .002f;
                            Resizes[b] |= Math.Abs(clip.Scale[i] - 1) > .01f;
                        }
            AlignRotations();
            Evaluate();
        }

        // q and -q are the same turn. Keep every clip on the side of the first idle pose so blends never flip.
        private void AlignRotations()
        {
            int size = data.Bones.Length * 4;
            var rest = (float[])data.Clips[Idle].Rotation.Clone();
            foreach (var clip in data.Clips)
                for (int i = 0; i < clip.Rotation.Length; i += 4)
                {
                    int b = i % size;
                    var r = clip.Rotation;
                    if (r[i] * rest[b] + r[i + 1] * rest[b + 1] + r[i + 2] * rest[b + 2] + r[i + 3] * rest[b + 3] >= 0) continue;
                    for (int k = 0; k < 4; k++) r[i + k] = -r[i + k];
                }
        }

        public void Reset()
        {
            Array.Clear(weights, 0, weights.Length);
            weights[Idle] = 1;
        }

        // Speed is in metres per second. Steps follow the ground covered, so the feet match the travel speed.
        public void Advance(float dt, float speed, bool petting, bool sleeping, int trick = 0)
        {
            if (trick != lastTrick && trick > 0) phases[trick] = 0;
            lastTrick = trick;
            bool moving = speed > .12f && !petting && trick == 0;
            float run = Math.Clamp((speed - 1.7f) / .8f, 0, 1);
            run = run * run * (3 - 2 * run);
            for (int i = 0; i < weights.Length; i++)
            {
                float target = i switch
                {
                    Walk => moving ? 1 - run : 0,
                    Run => moving ? run : 0,
                    Pet => petting && trick == 0 ? 1 : 0,
                    >= Sit => i == trick ? 1 : 0,
                    Sleep => sleeping && !moving && !petting && trick == 0 ? 1 : 0,
                    _ => !moving && !petting && !sleeping && trick == 0 ? 1 : 0
                };
                float step = dt / (sleeping ? 1.1f : trick == Jump ? .07f : trick > 0 ? .16f : .22f);
                weights[i] = target > weights[i] ? Math.Min(target, weights[i] + step) : Math.Max(target, weights[i] - step);
            }

            float stride = (data.Clips[Walk].Stride * (1 - run) + data.Clips[Run].Stride * run) * scale;
            float gait = Math.Min(speed / stride, MaxStepsPerSecond) * dt;
            phases[Walk] = Wrap(phases[Walk] + gait);
            phases[Run] = phases[Walk];
            foreach (int i in Timed)
                phases[i] = Wrap(phases[i] + dt / data.Clips[i].Seconds);
        }

        private static float Wrap(float value) => value - (float)Math.Floor(value);

        public void Evaluate()
        {
            float total = 0;
            foreach (float w in weights) total += w;
            Array.Clear(Rotation, 0, Rotation.Length);
            Array.Clear(Position, 0, Position.Length);
            Array.Clear(Scale, 0, Scale.Length);
            int count = data.Bones.Length;
            for (int c = 0; c < weights.Length; c++)
            {
                if (weights[c] <= 0) continue;
                var clip = data.Clips[c];
                float time = phases[c] * clip.Frames;
                int first = (int)time % clip.Frames, second = (first + 1) % clip.Frames;
                float blend = time - (int)time, share = weights[c] / total;
                float wa = share * (1 - blend), wb = share * blend;
                Add(clip, first * count, wa);
                Add(clip, second * count, wb);
            }
            for (int i = 0; i < Rotation.Length; i += 4)
            {
                float length = (float)Math.Sqrt(Rotation[i] * Rotation[i] + Rotation[i + 1] * Rotation[i + 1] +
                    Rotation[i + 2] * Rotation[i + 2] + Rotation[i + 3] * Rotation[i + 3]);
                if (length < .0001f) { Rotation[i + 3] = 1; continue; }
                for (int k = 0; k < 4; k++) Rotation[i + k] /= length;
            }
        }

        private void Add(PetClip clip, int frame, float weight)
        {
            for (int b = 0; b < data.Bones.Length; b++)
            {
                int q = b * 4, from = (frame + b) * 4;
                var r = clip.Rotation;
                for (int k = 0; k < 4; k++) Rotation[q + k] += r[from + k] * weight;
                q = b * 3;
                from = (frame + b) * 3;
                for (int k = 0; k < 3; k++)
                {
                    Position[q + k] += clip.Position[from + k] * weight;
                    Scale[q + k] += clip.Scale[from + k] * weight;
                }
            }
        }
    }
}
