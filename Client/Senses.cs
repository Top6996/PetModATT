using System;
using System.Collections.Generic;
using UnityEngine;

namespace PetModATT.Client
{
    internal enum Notice { None, Danger, Hurt, Night, Morning, Work, Gaze, Wave, Call, High, Lonely, Home }

    // What a pet knows about the world and its player right now. Looked at a few times a second, never every frame.
    internal sealed class Senses
    {
        private struct Creature
        {
            public Component Body;
            public string Name;
            public Vector3 Last;
            public float Closing;
        }

        private readonly List<Creature> creatures = new();
        private readonly Memory memory;
        private readonly List<Notice> waiting = new();
        private float nextLook, nextCreatures, lastHealth = -1, gazeFor, crouchFor, workFor, standing = 1.5f, waveScore, lastWaveX, awayFromHome, stillFor;
        private int waveSide;
        private bool? night;
        private string homeCell;
        private Vector3 lastFeet;

        public Component Threat { get; private set; }
        public float Health { get; private set; } = 1;
        public bool Night => night == true;
        public bool Working => workFor > .8f;
        public bool Gazing => gazeFor > .4f;
        public string Holding { get; private set; }

        public Senses(Memory memory) => this.memory = memory;

        // Creatures are called by their prefab, without numbers and copies.
        public static string Tidy(string name)
        {
            int cut = name.IndexOfAny(new[] { '(', '-', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9' });
            return (cut > 0 ? name[..cut] : name).Trim();
        }

        public Notice Look(Component owner, Vector3 pet, float petHeight, float now, float dt)
        {
            var head = QuestGame.Head(owner);
            var feet = QuestGame.Feet(owner);
            // Several things can happen at once. They are told one after the other, the most important first.
            void Tell(Notice what)
            {
                if (!waiting.Contains(what)) waiting.Add(what);
                waiting.Sort();
            }
            Notice Next()
            {
                if (waiting.Count == 0) return Notice.None;
                var first = waiting[0];
                waiting.RemoveAt(0);
                return first;
            }

            // Smooth things first: gaze, waving, hands.
            var toPet = pet + Vector3.up * petHeight - head.position;
            float distance = toPet.magnitude;
            bool looking = distance < 5 && Vector3.Dot(head.forward, toPet / Mathf.Max(distance, .01f)) > .975f;
            float before = gazeFor;
            gazeFor = looking ? gazeFor + dt : Mathf.Max(0, gazeFor - dt * 3);
            if (before < 3 && gazeFor >= 3) Tell(Notice.Gaze);

            float height = head.position.y - feet.y;
            if (height > standing) standing = Mathf.MoveTowards(standing, height, dt * .2f);
            crouchFor = height < standing * .68f && looking ? crouchFor + dt : 0;
            if (crouchFor > .8f && crouchFor - dt <= .8f) Tell(Notice.Call);

            var right = QuestGame.Palm(owner, "RightController");
            var left = QuestGame.Palm(owner, "LeftController");
            foreach (var hand in new[] { right, left })
            {
                if (!hand || hand.position.y < head.position.y - .12f) continue;
                // A raised hand that goes left and right a few times is a wave.
                float x = Vector3.Dot(hand.position - head.position, head.right);
                int way = x > lastWaveX + .05f ? 1 : x < lastWaveX - .05f ? -1 : 0;
                if (way == 0) continue;
                lastWaveX = x;
                if (way == waveSide) continue;
                waveSide = way;
                waveScore += 1;
            }
            waveScore = Mathf.Max(0, waveScore - dt * .8f);
            if (waveScore > 3.4f)
            {
                waveScore = -4;
                Tell(Notice.Wave);
            }

            if (now < nextLook) return Next();
            float step = Mathf.Min(.5f, now - nextLook + .5f);
            nextLook = now + .5f;

            // Health, and who is to blame when it drops.
            float health = QuestGame.Health(owner);
            if (lastHealth >= 0 && health < lastHealth - .015f)
            {
                float lost = lastHealth - health;
                foreach (var creature in creatures)
                    if (creature.Body && (creature.Body.transform.position - feet).sqrMagnitude < 36) memory.Hurt(creature.Name, lost * 6);
                if (lost > .12f || health < .35f && lastHealth >= .35f) Tell(Notice.Hurt);
            }
            lastHealth = Health = health;

            if (now >= nextCreatures)
            {
                nextCreatures = now + 2.5f;
                var known = new Dictionary<Component, Creature>();
                foreach (var old in creatures)
                    if (old.Body) known[old.Body] = old;
                creatures.Clear();
                foreach (var body in QuestGame.Creatures())
                {
                    if (!body || (body.transform.position - feet).sqrMagnitude > 30 * 30) continue;
                    creatures.Add(known.TryGetValue(body, out var same) ? same : new Creature { Body = body, Name = Tidy(body.gameObject.name), Last = body.transform.position });
                }
            }
            Component threat = null;
            float worst = 0;
            for (int i = 0; i < creatures.Count; i++)
            {
                var creature = creatures[i];
                if (!creature.Body) continue;
                var at = creature.Body.transform.position;
                float far = (at - feet).magnitude;
                creature.Closing = Mathf.Lerp(creature.Closing, ((creature.Last - feet).magnitude - far) / .5f, .4f);
                creature.Last = at;
                creatures[i] = creature;
                float fear = memory.Danger(creature.Name);
                // Learned: it hurt us before. Otherwise only something that comes fast is suspicious.
                float score = far < 14 && fear > .4f ? 2 + fear - far * .1f : far < 8 && creature.Closing > 2.2f ? 1 : 0;
                if (score <= worst) continue;
                worst = score;
                threat = creature.Body;
            }
            if (threat && threat != Threat) Tell(Notice.Danger);
            Threat = threat;

            bool dark = QuestGame.IsNight;
            if (night.HasValue && dark != night) Tell(dark ? Notice.Night : Notice.Morning);
            night = dark;

            // Work: a tool in a hand that keeps swinging.
            Holding = QuestGame.HeldName(owner);
            workFor = Holding != null && QuestGame.HandSpeed(owner) > 1.6f ? Mathf.Min(workFor + step, 5) : Mathf.Max(0, workFor - step * .35f);
            if (workFor >= 3 && workFor - step < 3) Tell(Notice.Work);

            // The place where the most time is spent becomes home.
            string cell = Memory.Cell(feet.x, feet.z);
            memory[cell] += step / 60;
            homeCell = memory.Home(out float minutes);
            if (cell == homeCell && minutes > 8)
            {
                if (awayFromHome > 180) Tell(Notice.Home);
                awayFromHome = 0;
            }
            else awayFromHome += step;

            float moved = (feet - lastFeet).magnitude;
            stillFor = moved < .05f && !looking ? stillFor + step : 0;
            lastFeet = feet;
            if (stillFor > 75 && stillFor - step <= 75) Tell(Notice.Lonely);
            return Next();
        }
    }
}
