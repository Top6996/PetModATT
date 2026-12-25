using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace PetModATT.Client
{
    // Rare colours out of eggs. The normal picture of a pet is painted over: light and shadow stay, the colours change.
    internal static class Rare
    {
        public const int Count = 5, Shadow = 2;
        public static readonly string[] Names = { "Normal", "Gold", "Shadow", "Crystal", "Sunset" };
        public static readonly Color[] Glow = { Color.white, new(1f, .80f, .30f), new(.62f, .25f, 1f), new(.45f, .88f, 1f), new(1f, .50f, .42f) };

        // From dark to light, three bytes each.
        private static readonly float[][] Ramps =
        {
            null,
            new[] { .16f, .07f, .02f, .55f, .30f, .05f, .93f, .62f, .12f, 1f, .84f, .36f, 1f, .97f, .78f },
            new[] { .02f, .01f, .04f, .08f, .05f, .14f, .17f, .11f, .29f, .34f, .20f, .56f, .74f, .52f, 1f },
            new[] { .03f, .10f, .26f, .08f, .32f, .58f, .28f, .66f, .90f, .62f, .90f, 1f, .95f, 1f, 1f },
            new[] { .20f, .04f, .22f, .58f, .12f, .38f, .96f, .34f, .32f, 1f, .66f, .30f, 1f, .93f, .66f }
        };

        private static readonly Dictionary<int, Task<PetPicture>> Work = new();
        private static readonly Dictionary<int, Material> Coats = new();

        public static string Key(int color) => "color" + color;
        public static bool Has(string pet, int color) => color == 0 || color > 0 && color < Count && Memory.Of(pet)[Key(color)] > 0;

        public static int Collected()
        {
            int all = 0;
            foreach (var kind in PetKind.All)
                for (int c = 1; c < Count; c++)
                    if (Has(kind.File, c)) all++;
            return all;
        }

        // The next colour this pet owns.
        public static int Next(string pet, int now)
        {
            for (int i = 1; i <= Count; i++)
                if (Has(pet, (now + i) % Count)) return (now + i) % Count;
            return 0;
        }

        // Starts painting on another thread, so nothing stutters when the pet changes.
        public static Task<PetPicture> Prepare(int kind, int color, PetPicture normal)
        {
            int key = kind * Count + color;
            if (!Work.TryGetValue(key, out var work)) Work[key] = work = Task.Run(() => Paint(normal, kind, color));
            return work;
        }

        public static bool Ready(int kind, int color) => color == 0 || Coats.TryGetValue(kind * Count + color, out var coat) && coat || Work.TryGetValue(kind * Count + color, out var work) && work.IsCompleted;

        public static Material Coat(int kind, int color, PetPicture normal)
        {
            int key = kind * Count + color;
            if (Coats.TryGetValue(key, out var coat) && coat) return coat;
            coat = PetBody.Coat(Prepare(kind, color, normal).GetAwaiter().GetResult());
            try { coat.SetFloat("_Glossiness", color is 1 or 3 ? .55f : .3f); }
            catch (Exception) { /* Cosmetic only. */ }
            // The picture lives on the graphics chip now.
            Work.Remove(key);
            return Coats[key] = coat;
        }

        // People keep their skin and the white of their eyes. Animals keep their eyes.
        private static float Keep(int kind, float r, float g, float b, float most, float least, float hue, float full)
        {
            if (kind is 2 or 3 or 4)
            {
                float skin = Mathf.Clamp01((most - .34f) * 7) * Mathf.Clamp01((full - .10f) * 12) * Mathf.Clamp01((.62f - full) * 9) * Mathf.Clamp01((hue - 3) / 4) * Mathf.Clamp01((36 - hue) / 5);
                float white = Mathf.Clamp01((most - .88f) * 14) * Mathf.Clamp01((.10f - full) * 18);
                return Mathf.Max(skin, white * .55f);
            }
            // Bright green, blue and orange eyes.
            if (kind == 0) return Mathf.Clamp01((full - .42f) * 9) * Mathf.Clamp01((most - .25f) * 6) * (hue is > 75 and < 190 ? 1 : 0);
            if (kind == 5) return Mathf.Clamp01((full - .3f) * 6) * Mathf.Clamp01((most - .6f) * 6) * (hue is > 12 and < 52 ? 1 : 0);
            return 0;
        }

        public static PetPicture Paint(PetPicture normal, int kind, int color)
        {
            var ramp = Ramps[color];
            var from = normal.Pixels;
            var to = new byte[from.Length];
            // Dark pets would hardly use the upper half of the colours, so everything is brightened first.
            float lift = kind switch { 0 => .72f, 5 => .85f, 3 or 4 => .80f, 2 => .85f, _ => 1 };
            for (int i = 0; i < from.Length; i += 4)
            {
                float r = from[i] / 255f, g = from[i + 1] / 255f, b = from[i + 2] / 255f;
                float most = Math.Max(r, Math.Max(g, b)), least = Math.Min(r, Math.Min(g, b)), span = most - least, full = most > 0 ? span / most : 0;
                float hue = span < .0001f ? 0 : most == r ? 60 * ((g - b) / span) : most == g ? 60 * ((b - r) / span + 2) : 60 * ((r - g) / span + 4);
                if (hue < 0) hue += 360;
                float light = (float)Math.Pow(.30f * r + .52f * g + .18f * b + .10f * span, lift) * (Ramps[color].Length / 3 - 1.001f);
                light = Math.Clamp(light, 0, ramp.Length / 3 - 1.001f);
                int step = (int)light * 3;
                float mix = light - (int)light, keep = Keep(kind, r, g, b, most, least, hue, full);
                for (int k = 0; k < 3; k++)
                {
                    float painted = ramp[step + k] + (ramp[step + 3 + k] - ramp[step + k]) * mix;
                    to[i + k] = (byte)(255 * (painted + ((k == 0 ? r : k == 1 ? g : b) - painted) * keep) + .5f);
                }
                to[i + 3] = from[i + 3];
            }
            return new PetPicture { Size = normal.Size, Pixels = to };
        }
    }
}
