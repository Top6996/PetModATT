using System;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PetModATT.Client
{
    // Two pets in one: the body of the first with the features, powers and voice of the second.
    internal sealed class Fusion
    {
        // First pet down, second pet across: Cat, Kitsune, Bunny, Trump, Grump, Dragon.
        private static readonly string[,] Names =
        {
            { "", "Nine-Tail Cat", "Bunny Cat", "Trump Cat", "Grumpy Cat", "Galaxy Cat" },
            { "Shadow Kitsune", "", "Bunny Kitsune", "Golden Kitsune", "Masked Kitsune", "Galaxy Kitsune" },
            { "Cat Bunny", "Kitsune Bunny", "", "President Bunny", "Grumpy Bunny", "Galaxy Bunny" },
            { "Purr-esident", "Nine-Tail Trump", "Trump Bunny", "", "Grumpy Trump", "Galaxy Trump" },
            { "Cat Burglar", "Fox Grump", "Bunny Grump", "Grump-in-Chief", "", "Galaxy Grump" },
            { "Purr Dragon", "Foxfire Dragon", "Bunny Dragon", "Trump Dragon", "Grump Dragon", "" }
        };

        public static readonly string[] Parts = { "cat-head", "cat-tail", "kitsune-head", "kitsune-tail", "bunny-head", "bunny-tail", "trump-head", "trump-front", "hero-head", "hero-eyes", "dragon-head", "dragon-wing-left", "dragon-wing-right" };

        // Clothes that would sit in the same place as the new features.
        private static readonly string[] Blocks = { "hat", "hat", "hat", "hat neck", "hat glasses", "hat back" };

        private readonly List<GameObject> parts = new();
        private Transform left, right, tail;
        private Quaternion leftRest, rightRest, tailRest;

        public static string Name(int first, int second) => second < 0 ? null : Names[first, second];
        public static string Blocked(int second) => second < 0 ? "" : Blocks[second];

        public void Put(int second, Fit fit, PetData data, PetBody model)
        {
            TakeOff();
            void Add(string part, string bone, Vector3 place, float size, float tilt, Action<Transform> keep = null)
            {
                try
                {
                    var piece = Outfit.Attach(model, data, part + "-kit", bone, place, size, tilt, Color.white);
                    parts.Add(piece.gameObject);
                    keep?.Invoke(piece);
                }
                catch (Exception error) { MelonLogger.Warning($"Pet Mod ATT | Fusion without {part}: " + error.GetBaseException().Message); }
            }
            void Tail(string part) => Add(part, fit.RearBone, fit.Rear, fit.RearSize, 0, x => (tail, tailRest) = (x, x.localRotation));
            string file = PetKind.All[second].File;
            Add(file + "-head", "head", fit.Hat, fit.HatSize, fit.HatTilt);
            switch (second)
            {
                case 0: case 1: case 2: Tail(file + "-tail"); break;
                case 3: Add("trump-front", fit.NeckBone, fit.Neck, fit.NeckSize, fit.NeckTilt); break;
                case 4: Add("hero-eyes", "head", fit.Eyes, fit.EyeSize, 0); break;
                case 5:
                    Add("dragon-wing-left", fit.BackBone, fit.Back + Vector3.left * fit.WingGap, fit.WingSize, 0, x => (left, leftRest) = (x, x.localRotation));
                    Add("dragon-wing-right", fit.BackBone, fit.Back + Vector3.right * fit.WingGap, fit.WingSize, 0, x => (right, rightRest) = (x, x.localRotation));
                    break;
            }
        }

        public void Tick(float now, float speed, bool flying)
        {
            if (left && right)
            {
                // Quick beats while flying, folded and calm on the ground.
                float beat = flying ? 24 + 34 * Mathf.Sin(now * (8 + Mathf.Min(speed, 6))) : 38 + 3 * Mathf.Sin(now * 1.6f);
                left.localRotation = leftRest * Quaternion.Euler(0, 0, -beat);
                right.localRotation = rightRest * Quaternion.Euler(0, 0, beat);
            }
            if (tail) tail.localRotation = tailRest * Quaternion.Euler(4 * Mathf.Sin(now * 1.7f), 9 * Mathf.Sin(now * 2.3f), 3 * Mathf.Sin(now * 1.3f));
        }

        public void TakeOff()
        {
            foreach (var part in parts)
                if (part) Object.Destroy(part);
            parts.Clear();
            left = right = tail = null;
        }
    }
}
