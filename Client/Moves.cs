using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace PetModATT.Client
{
    // What a pet shows while something else decides its every step: fights and entrances.
    internal struct Act
    {
        // Place on the ground, height above it, and where the pet looks.
        public Vector3 At, Facing;
        public float Lift;
        // Turns in degrees around the pet's middle. Squash: above zero is flat, below zero is stretched.
        public float Pitch, Spin, Roll, Squash;
        public int Clip;
        // Speed of the animation, and the running speed the legs should show.
        public float Pace, Running;
        public bool Hidden, Flash, Jump;
    }

    // One move of a fight. The impacts are the moments that hurt.
    internal readonly struct Move
    {
        public readonly string Name;
        public readonly float Length;
        public readonly bool Big;
        public readonly float[] Impacts;
        public Move(string name, float length, bool big, params float[] impacts) => (Name, Length, Big, Impacts) = (name, length, big, impacts);
    }

    // One pet in a fight: where it is, what it is doing, and what is being done to it.
    internal sealed class Dancer
    {
        public Pet Pet;
        public Fighter Card;
        public int Index;
        public bool Boss, Down;
        public Vector3 At, From, Facing;
        // Direction of the running move. Fixed at its start, so nothing can chase its own tail.
        public Vector3 Way = Vector3.forward;
        public float Lift, Girth, Tall, Side = 1, TurnSide;
        public Act Act;
        // The running move.
        public int Move = -1;
        public float Since;
        public Dancer Foe;
        public bool Missed;
        // Being hit or dodging.
        public Vector3 Push;
        public float LiftSpeed, HitFor, DodgeAt = -9, DodgeSide, FlashUntil, HeldUntil = -9;
        public Vector3 HeldAt;
        public float Shown = 1, Health = 1, DownSince;

        public Palette Tone => Palette.Of(Move >= 3 && Card.Fusion >= 0 ? Card.Fusion : Card.Kind);
        public Vector3 Middle => At + Vector3.up * (Lift + Tall * .5f);
        public bool Busy => Move >= 0;
        public bool Flies => Pet.Kind == 5 || Pet.Fused == 5;
        public float Rest => Flies ? .32f * Mathf.Min(2, Girth / .28f) : 0;
    }

    // Every species fights in its own way. Two quick moves and one big one each. A fused pet knows six.
    internal static class Moves
    {
        public static readonly Move[,] All =
        {
            { new("Pounce", 1.3f, false, .55f), new("Claw flurry", 1.7f, false, .40f, .62f, .84f), new("Shadow strike", 3f, true, .75f, 1f, 1.25f, 1.5f, 2.05f) },
            { new("Blink bite", 1.35f, false, .66f), new("Foxfire", 1.8f, false, .95f, 1.10f, 1.25f), new("Nine flames", 3.2f, true, 1.55f, 1.65f, 1.75f, 1.85f, 1.95f, 2.05f, 2.15f, 2.25f, 2.42f) },
            { new("Drop kick", 1.45f, false, .72f), new("Bounce combo", 1.9f, false, .42f, .82f, 1.22f), new("Moon slam", 3.1f, true, 1.95f) },
            { new("Brick throw", 1.8f, false, .85f, 1.10f, 1.35f), new("Shoulder charge", 1.75f, false, .88f), new("The wall", 3.3f, true, 2.1f) },
            { new("Jab combo", 1.55f, false, .40f, .60f, .92f), new("Grenade", 1.8f, false, 1.1f), new("Giant blast", 3.4f, true, 1.85f, 2.05f, 2.25f) },
            { new("Dive", 1.7f, false, .85f), new("Star breath", 2f, false, .80f, .95f, 1.10f, 1.25f, 1.40f), new("Black hole", 3.8f, true, 1.75f, 2.0f, 2.25f, 2.75f) }
        };

        // Giant pets have their own three: everyone jumps, one is swept away, rocks from the sky.
        public static readonly Move[] BossMoves = { new("Ground slam", 2.6f, true, 1.25f), new("Sweep", 1.9f, false, .90f), new("Falling rocks", 3.2f, true, 1.5f, 1.8f, 2.1f) };

        public static Move Get(Dancer who) => who.Boss ? BossMoves[who.Move] : All[who.Move >= 3 ? Mathf.Max(0, who.Card.Fusion) : who.Card.Kind, who.Move % 3];
        public static Move Get(Fighter card, int move) => All[move >= 3 ? Mathf.Max(0, card.Fusion) : card.Kind, move % 3];

        private static float Part(float t, float from, float to) => Mathf.Clamp01((t - from) / (to - from));

        private static float Smooth(float t, float from, float to)
        {
            t = Part(t, from, to);
            return t * t * (3 - 2 * t);
        }

        // Jumps from one place to another in an arc.
        private static void Arc(Dancer me, Vector3 from, Vector3 to, float t, float height, float endLift = 0, float startLift = 0)
        {
            me.At = Vector3.Lerp(from, to, t);
            me.Lift = Mathf.Lerp(startLift, endLift, t) + 4 * height * t * (1 - t);
        }

        private static Vector3 Around(Vector3 center, Vector3 way, float degrees, float far) => center + Quaternion.Euler(0, degrees, 0) * way * far;

        // Plays the time from before to t of a running move. Everything that happens once checks whether its moment has just passed.
        public static void Play(Dancer me, float before, float t, Battle fight)
        {
            var foe = me.Foe;
            var tone = me.Tone;
            bool Now(float moment) => before < moment && t >= moment;
            var way = me.Way;
            var right = new Vector3(way.z, 0, -way.x);
            float reach = foe.Girth + me.Girth * .7f;
            // Where a blow lands on the other one. A dodged blow goes past it.
            var target = me.Missed ? foe.At + right * (foe.DodgeSide * .1f) : foe.At;
            var contact = target - way * reach;
            float high = Mathf.Min(foe.Tall * .55f, 1.15f), rest = me.Rest;
            ref var act = ref me.Act;
            me.Facing = way;
            float length = Get(me).Length;
            if (me.Boss)
            {
                PlayBoss(me, foe, tone, way, before, t, fight);
                return;
            }
            int species = me.Move >= 3 ? me.Card.Fusion : me.Card.Kind;
            switch (species * 3 + me.Move % 3)
            {
                case 0: // Pounce: crouch, leap with claws out, spring away
                    if (t < .28f) { act.Squash = .30f * Smooth(t, 0, .2f); me.At = me.From - way * .18f * Smooth(t, 0, .26f); act.Clip = PetAnimator.Offer; }
                    else if (t < .55f) { act.Clip = PetAnimator.Jump; act.Squash = -.18f; act.Pitch = Mathf.Lerp(-28, 22, Part(t, .28f, .55f)); Arc(me, me.From - way * .18f, contact, Part(t, .28f, .55f), .35f, high * .5f, rest); }
                    else if (t < 1) { act.Clip = PetAnimator.Jump; act.Pitch = -360 * Smooth(t, .58f, .95f); Arc(me, contact, Around(foe.At, -way, 46 * me.Side, 1.55f + reach), Part(t, .55f, 1), .62f, rest, high * .5f); }
                    if (Now(.28f)) Leap(me, .8f);
                    if (Now(.52f)) Swipe(me, foe, tone, 0, 1);
                    if (Now(1)) Sparks.Dust(me.At, .5f);
                    break;
                case 1: // Claw flurry: zigzag in, three swipes from three sides
                {
                    float run = Part(t, 0, .36f);
                    if (t < .36f) { me.At = Vector3.Lerp(me.From, contact, run) + right * (.36f * Mathf.Sin(run * Mathf.PI * 2.5f) * (1 - run)); act.Running = 6; act.Roll = -18 * Mathf.Cos(run * 8); me.Lift = rest; }
                    else if (t < .98f)
                    {
                        int swipe = Mathf.Min(2, (int)((t - .34f) / .22f));
                        float q = Part(t, .34f + swipe * .22f, .34f + swipe * .22f + .12f);
                        me.At = Vector3.Lerp(me.At, Around(target, -way, (swipe - 1) * 52 * me.Side, reach), .45f);
                        me.Facing = foe.At - me.At;
                        act.Spin = (swipe == 2 ? 360 : 30 * (swipe * 2 - 1)) * q;
                        act.Clip = PetAnimator.EmoteA;
                        act.Pace = 2;
                        me.Lift = rest + .14f * Mathf.Sin(q * Mathf.PI);
                    }
                    else { act.Clip = PetAnimator.Jump; act.Pitch = -360 * Smooth(t, 1, 1.45f); Arc(me, contact, me.From, Part(t, .98f, 1.5f), .55f, rest, rest); }
                    for (int i = 0; i < 3; i++) if (Now(.37f + i * .22f)) Swipe(me, foe, tone, i, .85f + i * .12f);
                    break;
                }
                case 2: // Shadow strike: gone in smoke, then claws from everywhere and one last drop from above
                    if (t < .5f) { act.Clip = PetAnimator.Offer; act.Squash = .28f * Smooth(t, 0, .4f); me.Lift = rest; }
                    if (Now(.12f)) { Sparks.Sound("charge", me.Middle, .5f, 1.7f); Glow(me, tone, 1.1f); }
                    if (Now(.5f)) Puff(me, tone);
                    if (t >= .5f && t < 1.78f)
                    {
                        int strike = -1;
                        for (int i = 0; i < 4; i++) if (t >= .66f + i * .25f) strike = i;
                        float q = strike < 0 ? 1 : (t - .66f - strike * .25f) / .17f;
                        act.Hidden = strike < 0 || q > 1;
                        if (!act.Hidden)
                        {
                            float side = strike * 144;
                            if (Now(.66f + strike * .25f)) { act.Jump = true; me.At = Around(target, way, side, reach + .5f); }
                            me.At = Vector3.Lerp(Around(target, way, side, reach + .5f), Around(target, way, side + 180, reach + .4f), q);
                            me.Facing = foe.At - Around(target, way, side, reach + .5f);
                            me.Lift = high * .5f + .1f;
                            act.Clip = PetAnimator.Jump;
                            act.Roll = 360 * q;
                        }
                    }
                    for (int i = 0; i < 4; i++) if (Now(.72f + i * .25f)) { Swipe(me, foe, tone, i, 1); Sparks.Burst(Palette.Smoke, foe.Middle, 2, .7f, .4f, .22f); }
                    if (Now(1.78f)) { act.Jump = true; Sparks.Add(tone.Burst, target + Vector3.up * 2.3f, Vector3.zero, .3f, 1, 1.5f); }
                    if (t >= 1.78f && t < 2.05f) { me.At = target; me.Lift = Mathf.Lerp(2.3f, foe.Tall * .7f, Part(t, 1.78f, 2.05f) * Part(t, 1.78f, 2.05f)); act.Clip = PetAnimator.Jump; act.Pitch = 70; act.Squash = -.25f; }
                    if (t >= 2.05f && t < 2.6f) { act.Clip = PetAnimator.Jump; act.Pitch = -360 * Smooth(t, 2.05f, 2.55f); Arc(me, target, me.From, Part(t, 2.05f, 2.6f), .8f, rest, foe.Tall * .7f); }
                    if (Now(2.05f)) Slam(foe, tone, target, 1.7f);
                    break;
                case 3: // Blink bite: a flash of blue fire, and it is behind the other one
                {
                    var behind = target + way * (reach + .35f);
                    if (t < .3f) { act.Squash = .2f * Smooth(t, 0, .25f); me.Lift = rest; }
                    else if (t < .46f) act.Hidden = true;
                    else if (t < .95f)
                    {
                        if (Now(.46f)) act.Jump = true;
                        me.Facing = -way;
                        me.At = Vector3.Lerp(behind + way * .5f, target + way * reach * .8f, Smooth(t, .48f, .66f));
                        me.Lift = rest + high * .3f * Mathf.Sin(Part(t, .46f, .85f) * Mathf.PI);
                        act.Clip = PetAnimator.EmoteA;
                        act.Pitch = 20 * Mathf.Sin(Part(t, .5f, .85f) * Mathf.PI);
                    }
                    else if (t < 1.05f) act.Hidden = true;
                    else { if (Now(1.05f)) act.Jump = true; me.At = me.From; me.Lift = rest; }
                    if (Now(.3f) || Now(.95f)) Blink(me.Middle, tone);
                    if (Now(.46f)) Blink(behind + Vector3.up * .3f, tone);
                    if (Now(1.05f)) Blink(me.From + Vector3.up * .3f, tone);
                    if (Now(.64f)) Swipe(me, foe, tone, 1, .9f);
                    break;
                }
                case 4: // Foxfire: three flames that fly in curves, thrown on the run
                    me.At = me.From + right * (me.Side * .7f * Smooth(t, .05f, 1.7f));
                    act.Running = 1.4f;
                    act.Clip = t < 1.35f ? PetAnimator.EmoteA : 0;
                    me.Lift = rest + .22f * Smooth(t, 0, .4f) * (1 - Smooth(t, 1.2f, 1.6f));
                    act.Pitch = -14 * Smooth(t, 0, .4f) * (1 - Smooth(t, 1.1f, 1.5f));
                    for (int i = 0; i < 3; i++)
                        if (Now(.35f + i * .15f))
                        {
                            fight.Shoot(Shot.Flame, me.Middle + Vector3.up * .3f + right * (i - 1) * .35f, me, foe, .6f, (i - 1) * 1.1f, .4f, .19f);
                            Sparks.Sound("fire", me.Middle, .6f, 1.2f + .1f * i);
                        }
                    break;
                case 5: // Nine flames: one for every tail, circling behind it, then all at once
                    act.Clip = PetAnimator.EmoteB;
                    me.Lift = rest + .75f * Smooth(t, .1f, .9f) * (1 - Smooth(t, 2.5f, 3));
                    act.Pitch = -10 * Smooth(t, .2f, .8f) * (1 - Smooth(t, 2.4f, 2.9f));
                    if (Now(.05f)) { Glow(me, tone, 1.5f); Sparks.Add(tone.Ring, me.At + Vector3.up * .03f, Vector3.zero, 1.1f, .4f, 4, Sparks.Way.Flat); Sparks.Sound("charge", me.Middle, .7f, 1.2f); }
                    for (int i = 0; i < 9; i++)
                        if (Now(.15f + i * .08f)) fight.Shoot(Shot.Flame, me.Middle, me, foe, .32f, (i - 4) * .35f, .5f, .22f, (i < 8 ? 1.23f + i * .10f : 2.1f) - .15f - i * .08f, i * 40);
                    for (int i = 0; i < 9; i += 2) if (Now(1.23f + i * .1f)) Sparks.Sound("fire", me.Middle, .6f, 1.1f + .06f * i);
                    if (Now(2.42f)) Sparks.Boom(tone, foe.Middle, foe.At.y, 1.15f);
                    break;
                case 6: // Drop kick: two hops, then feet first
                    if (t < .4f) { float q = t / .2f % 1; me.At = Vector3.Lerp(me.From, Vector3.Lerp(me.From, contact, .4f), t / .4f); me.Lift = rest + .22f * 4 * q * (1 - q); act.Clip = PetAnimator.Jump; act.Squash = q < .15f ? .2f : 0; }
                    else if (t < .72f) { Arc(me, Vector3.Lerp(me.From, contact, .4f), contact, Part(t, .4f, .72f), .38f, high * .45f, rest); act.Clip = PetAnimator.Jump; act.Pitch = -84 * Smooth(t, .42f, .6f); }
                    else { act.Clip = PetAnimator.Jump; act.Pitch = -84 - 276 * Smooth(t, .74f, 1.15f); Arc(me, contact, Around(me.From, way, 90 * me.Side, .4f), Part(t, .72f, 1.2f), .7f, rest, high * .45f); }
                    if (Now(.02f) || Now(.2f) || Now(.4f)) Leap(me, .6f);
                    if (Now(1.2f)) Sparks.Dust(me.At, .5f);
                    break;
                case 7: // Bounce combo: boing, boing, boing on the head
                {
                    var top = target;
                    float head = Mathf.Min(foe.Tall, 1.7f) * .85f;
                    if (t < .42f) Arc(me, me.From, top, t / .42f, .6f, head, rest);
                    else if (t < 1.22f) { float q = (t - .42f) / .4f % 1; Arc(me, top, top, q, .85f, head, head); act.Pitch = 360 * q; }
                    else Arc(me, top, me.From, Part(t, 1.22f, 1.72f), .7f, rest, head);
                    act.Clip = t < 1.72f ? PetAnimator.Jump : 0;
                    act.Squash = Now(.42f) || Now(.82f) || Now(1.22f) ? .35f : -.08f;
                    if (Now(.01f)) Leap(me, .7f);
                    if (Now(.42f) || Now(.82f) || Now(1.22f)) { Sparks.Sound("bounce", me.Middle, .8f, 1 + .12f * t); if (!me.Missed) Sparks.Burst(tone.Star, me.At + Vector3.up * me.Lift, 5, 1.6f, .4f, .16f); }
                    break;
                }
                case 8: // Moon slam: out of sight, then straight down
                    if (t < .4f) { act.Squash = .42f * Smooth(t, 0, .34f); me.Lift = rest; act.Clip = PetAnimator.Offer; }
                    else if (t < .95f) { act.Clip = PetAnimator.Jump; act.Squash = -.32f; me.Lift = rest + 6.5f * Smooth(t, .4f, .95f); }
                    else if (t < 1.7f) act.Hidden = true;
                    else if (t < 1.95f) { if (Now(1.7f)) act.Jump = true; float q = Part(t, 1.7f, 1.95f); me.At = target; me.Lift = Mathf.Lerp(6.5f, foe.Tall * .45f, q); act.Clip = PetAnimator.Jump; act.Squash = -.3f; act.Pitch = 0; }
                    else if (t < 2.55f) { act.Clip = PetAnimator.Jump; act.Pitch = -360 * Smooth(t, 2, 2.5f); act.Squash = t < 2.03f ? .5f : 0; Arc(me, target, me.From, Part(t, 1.98f, 2.55f), 1, rest, foe.Tall * .45f); }
                    if (Now(.4f)) { Leap(me, 1.3f); Sparks.Dust(me.At, 1); }
                    // A shadow and a ring show where it will come down.
                    if (Now(.95f) || Now(1.2f) || Now(1.45f)) Sparks.Add(tone.Ring, target + Vector3.up * .03f, Vector3.zero, .34f, 1.9f, .25f, Sparks.Way.Flat);
                    if (Now(1.7f)) Sparks.Sound("whoosh1", target + Vector3.up * 3, .9f, .8f);
                    if (Now(1.95f)) { Slam(foe, tone, target, 2.1f); Sparks.Burst(Palette.Heart, target + Vector3.up * .3f, 9, 2.4f, 1.1f, .13f, 4, 1.2f); }
                    break;
                case 9: // Brick throw
                    me.At = me.From - right * (me.Side * .45f * Smooth(t, .2f, 1.6f));
                    act.Clip = PetAnimator.EmoteA;
                    act.Pace = 1.7f;
                    me.Lift = rest;
                    for (int i = 0; i < 3; i++)
                        if (Now(.30f + i * .25f))
                        {
                            fight.Shoot(Shot.Brick, me.Middle + right * .15f + Vector3.up * .15f, me, foe, .55f, 0, .75f, .17f);
                            Sparks.Sound("whoosh2", me.Middle, .6f, 1.1f);
                        }
                    act.Pitch = 16 * Mathf.Max(0, Mathf.Sin((t - .2f) * 25)) * (t < 1 ? 1 : 0);
                    break;
                case 10: // Shoulder charge: two stamps, then nothing stops it
                    if (t < .42f) { act.Clip = PetAnimator.EmoteB; me.Lift = rest + .07f * Mathf.Abs(Mathf.Sin(t * 15)); act.Pitch = 14 * Smooth(t, .1f, .4f); }
                    else if (t < .88f) { me.At = Vector3.Lerp(me.From, contact, Part(t, .42f, .88f) * Part(t, .42f, .88f)); act.Running = 7; act.Pitch = 24; act.Roll = 12; me.Lift = rest; }
                    else if (t < 1.1f) me.At = contact;
                    else { me.At = Vector3.Lerp(contact, me.From, Smooth(t, 1.1f, 1.7f) * .7f); act.Running = 2; }
                    if (Now(.12f) || Now(.33f)) { Sparks.Dust(me.At, .8f); Sparks.Sound("hit1", me.At, .5f, .8f); }
                    if (t is > .5f and < .88f && (int)(t * 30) != (int)(before * 30)) Sparks.Add(Palette.Dust, me.At + Vector3.up * .08f, Vector3.up * .3f, .45f, .16f, 1.9f);
                    break;
                case 11: // The wall: up it goes, brick by brick, and then it comes for you
                {
                    act.Clip = t < 1.4f ? PetAnimator.EmoteB : PetAnimator.EmoteA;
                    me.Lift = rest;
                    float slide = Part(t, 1.45f, 2.1f);
                    var start = me.From + way * .55f;
                    fight.Wall(start + (target - way * (foe.Girth + .1f) - start) * slide * slide, way, Part(t, .1f, 1.3f), t < 2.1f, t);
                    if (t > 1.45f) { me.At = Vector3.Lerp(me.From, me.From + way * .4f, slide); act.Pitch = 12; act.Running = t < 2.1f ? 3 : 0; }
                    for (int i = 0; i < 5; i++) if (Now(.15f + i * .24f)) Sparks.Sound("hit2", start, .4f, .8f + .1f * i);
                    if (Now(1.45f)) Sparks.Sound("stomp", start, .8f, 1.2f);
                    if (t is > 1.45f and < 2.1f && (int)(t * 24) != (int)(before * 24)) Sparks.Dust(start + (target - start) * slide * slide, .35f);
                    if (Now(2.1f))
                    {
                        var hit = target - way * foe.Girth + Vector3.up * .35f;
                        for (int i = 0; i < 20; i++) Sparks.Add(Palette.Brick, hit + right * Random.Range(-.45f, .45f) + Vector3.up * Random.Range(-.3f, .4f), way * Random.Range(.5f, 3.4f) + right * Random.Range(-1.4f, 1.4f) + Vector3.up * Random.Range(.8f, 3.4f), Random.Range(.9f, 1.5f), .17f, .5f, Sparks.Way.Solid, .3f, 8, 0, Random.Range(300, 800), 1, true, foe.At.y);
                        Slam(foe, tone, target, 1.8f);
                    }
                    break;
                }
                case 12: // Jab combo: left, right, uppercut, each with a small explosion
                    if (t < .34f) { me.At = Vector3.Lerp(me.From, contact, Part(t, 0, .34f)); act.Running = 6; me.Lift = rest; }
                    else if (t < 1.05f)
                    {
                        me.At = contact;
                        bool upper = t > .72f;
                        act.Clip = upper ? PetAnimator.EmoteB : PetAnimator.EmoteA;
                        act.Pace = 2.4f;
                        act.Spin = upper ? 0 : 34 * Mathf.Sin((t - .34f) * 31);
                        act.Pitch = upper ? -26 * Mathf.Sin(Part(t, .72f, 1.05f) * Mathf.PI) : 12;
                        me.Lift = rest + (upper ? .38f * Mathf.Sin(Part(t, .84f, 1.05f) * Mathf.PI) : 0);
                    }
                    else { me.At = Vector3.Lerp(contact, me.From, Smooth(t, 1.05f, 1.5f)); act.Clip = PetAnimator.Jump; me.Lift = rest + .2f * Mathf.Sin(Part(t, 1.05f, 1.5f) * Mathf.PI); }
                    if (Now(.40f) || Now(.60f) || Now(.92f)) { Sparks.Burst(Palette.Fire, contact + way * .2f + Vector3.up * high, 4, 1.2f, .3f, .22f); Sparks.Burst(Palette.Smoke, contact + way * .2f + Vector3.up * high, 2, .6f, .5f, .2f, -1); }
                    break;
                case 13: // Grenade: a lazy throw on the run, and a loud bang
                    me.At = me.From + right * (me.Side * 1.1f * Smooth(t, .1f, 1.7f));
                    act.Running = t < 1.6f ? 1.6f : 0;
                    act.Clip = t is > .15f and < .75f ? PetAnimator.EmoteB : 0;
                    act.Pace = 1.4f;
                    me.Lift = rest;
                    if (Now(.4f)) { fight.Shoot(Shot.Bomb, me.Middle + right * .15f + Vector3.up * .2f, me, foe, .7f, 0, 1.15f, .16f); Sparks.Sound("whoosh1", me.Middle, .6f); }
                    if (Now(1.1f)) { Sparks.Boom(tone, target + Vector3.up * .2f, foe.At.y, 1); Sparks.Sound("boom", target, .8f, 1.15f); }
                    // It does not even look at the explosion.
                    if (t > .75f) me.Facing = Quaternion.Euler(0, 180 * Smooth(t, .75f, .95f) * (1 - Smooth(t, 1.5f, 1.75f)), 0) * way;
                    break;
                case 14: // Giant blast: gathers light, then a beam wider than itself
                {
                    var hand = me.At + way * (me.Girth + .2f) + Vector3.up * (me.Lift + me.Tall * .55f);
                    act.Clip = t < 1.7f ? PetAnimator.EmoteB : PetAnimator.Offer;
                    act.Pace = .8f;
                    me.Lift = rest;
                    act.Pitch = 8 * Smooth(t, 0, 1.5f);
                    act.Roll = t is > .6f and < 1.7f ? 2.5f * Mathf.Sin(t * 70) : 0;
                    if (Now(.05f)) Sparks.Sound("charge", me.Middle, .85f, .95f);
                    if (t < 1.6f && (int)(t * 26) != (int)(before * 26))
                    {
                        var from = Random.onUnitSphere * .75f;
                        Sparks.Add(Random.value < .5f ? tone.Spark : Palette.Gold, hand + from, -from * 2.8f, .34f, .13f, .3f);
                    }
                    if (t < 1.75f) fight.Charge(hand, tone, .15f + .55f * Smooth(t, .1f, 1.6f));
                    if (t is > 1.72f and < 2.45f)
                    {
                        me.At = me.From - way * .28f * Smooth(t, 1.72f, 2.2f);
                        fight.Beam(hand, (me.Missed ? target + way * 1.4f : target) + Vector3.up * high, tone, .75f * Mathf.Sin(Part(t, 1.72f, 2.45f) * Mathf.PI) + .1f * Mathf.Sin(t * 80));
                    }
                    if (Now(1.74f)) { Sparks.Sound("boom", hand, 1); Sparks.Add(Palette.Flash, hand, Vector3.zero, .25f, 1.6f, 1.4f); Sparks.Dust(me.At, 1); }
                    if (Now(1.85f) || Now(2.05f)) Sparks.Burst(Palette.Fire, target + Vector3.up * high, 5, 1.8f, .35f, .3f);
                    if (Now(2.25f)) Sparks.Boom(tone, target + Vector3.up * high, foe.At.y, 1.4f);
                    break;
                }
                case 15: // Dive: up, over, and right through
                {
                    var past = foe.At + way * 1.25f;
                    if (t < .5f) { me.At = me.From - way * .35f * Smooth(t, 0, .5f); me.Lift = rest + 1.5f * Smooth(t, 0, .5f); act.Pitch = -25 * Smooth(t, 0, .4f); }
                    else if (t < 1.1f)
                    {
                        float q = Part(t, .5f, 1.1f);
                        me.At = Vector3.Lerp(me.From - way * .35f, past, q);
                        me.Lift = Mathf.Lerp(rest + 1.5f, high * .6f, Smooth(q, 0, .58f)) + .9f * Smooth(q, .6f, 1);
                        act.Pitch = Mathf.Lerp(38, -30, Smooth(q, .4f, .9f));
                        act.Roll = 360 * Smooth(q, .1f, .9f);
                        act.Running = 8;
                    }
                    else
                    {
                        float q = Smooth(t, 1.1f, 1.7f);
                        me.At = Vector3.Lerp(past, Around(foe.At, way, 80 * me.Side, 1.5f + foe.Girth), q);
                        me.Lift = Mathf.Lerp(high * .6f + .9f, rest, q);
                        me.Facing = Vector3.Slerp(way, foe.At - me.At, q);
                    }
                    if (Now(.5f)) Sparks.Sound("whoosh1", me.Middle, .9f, .85f);
                    if (t is > .5f and < 1.1f && (int)(t * 40) != (int)(before * 40)) Sparks.Add(Random.value < .5f ? tone.Star : tone.Soft, me.Middle, Random.insideUnitSphere * .3f, .5f, .22f);
                    break;
                }
                case 16: // Star breath, circling in the air
                    me.At = me.From + right * (me.Side * .9f * Smooth(t, .1f, 1.8f));
                    act.Clip = PetAnimator.EmoteA;
                    me.Lift = rest + .45f * Smooth(t, 0, .4f) * (1 - Smooth(t, 1.5f, 1.9f));
                    act.Pitch = t < .45f ? -20 * Smooth(t, 0, .4f) : 12 * (1 - Smooth(t, 1.3f, 1.6f));
                    for (int i = 0; i < 5; i++)
                        if (Now(.45f + i * .15f)) { fight.Shoot(Shot.Star, me.Middle + way * me.Girth + Vector3.up * .1f, me, foe, .35f, (i % 2 * 2 - 1) * .35f, .12f, .17f); Sparks.Sound("slash1", me.Middle, .35f, 1.5f); }
                    if (t is > .45f and < 1.2f && (int)(t * 26) != (int)(before * 26)) Sparks.Add(tone.Soft, me.Middle + way * me.Girth, way * 3 + Random.insideUnitSphere * .5f, .3f, .2f, 1.5f);
                    break;
                case 17: // Black hole: pulls the other one off the ground, then the sky falls
                {
                    act.Clip = PetAnimator.EmoteB;
                    me.Lift = rest + .8f * Smooth(t, 0, .7f) * (1 - Smooth(t, 3, 3.6f));
                    act.Pitch = -14 * Smooth(t, 0, .6f) * (1 - Smooth(t, 2.8f, 3.2f));
                    var hole = target + Vector3.up * (1.35f + foe.Tall * .4f);
                    if (Now(.1f)) { Glow(me, tone, 1.4f); Sparks.Sound("hum", hole, 1, .8f); }
                    if (t is > .25f and < 2.8f)
                    {
                        fight.Hole(hole, tone, 1.5f * Smooth(t, .25f, 1.1f) * (1 - Smooth(t, 2.6f, 2.8f)), t);
                        if ((int)(t * 24) != (int)(before * 24)) { var from = Random.onUnitSphere * 1.1f; Sparks.Add(Random.value < .5f ? tone.Star : tone.Spark, hole + from, -from * 2.2f + Vector3.Cross(from, Vector3.up) * 1.6f, .42f, .13f, .2f); }
                    }
                    if (!me.Missed && t is > .7f and < 2.7f && !foe.Boss) { foe.HeldUntil = Time.time + .1f; foe.HeldAt = target + Vector3.up * (.75f * Smooth(t, .7f, 1.4f)); }
                    for (int i = 0; i < 3; i++) if (Now(1.35f + i * .25f)) { fight.Shoot(Shot.Meteor, hole + new Vector3(Random.Range(-1.6f, 1.6f), 3.2f, Random.Range(-1.6f, 1.6f)), me, foe, .4f, 0, 0, .26f); Sparks.Sound("whoosh2", hole, .6f, .8f); }
                    if (Now(2.75f)) { Sparks.Boom(tone, hole, foe.At.y, 1.5f); Sparks.Sound("boom", hole, 1, .85f); Slam(foe, tone, target, 1.8f, false); }
                    break;
                }
            }
            if (t >= length - .02f) me.Lift = rest;
        }

        private static void PlayBoss(Dancer me, Dancer foe, Palette tone, Vector3 way, float before, float t, Battle fight)
        {
            bool Now(float moment) => before < moment && t >= moment;
            ref var act = ref me.Act;
            float rest = me.Rest;
            me.Lift = rest;
            switch (me.Move)
            {
                case 0: // Ground slam: the shock wave runs through everyone
                    if (t < .7f) { act.Squash = .22f * Smooth(t, 0, .6f); act.Clip = PetAnimator.Offer; }
                    else if (t < 1.25f) { float q = Part(t, .7f, 1.25f); me.Lift = rest + 1.7f * 4 * q * (1 - q); act.Clip = PetAnimator.Jump; act.Squash = -.12f; }
                    else act.Squash = .26f * (1 - Smooth(t, 1.25f, 1.7f));
                    if (Now(.05f)) { Sparks.Sound("charge", me.Middle, .9f, .7f); Sparks.Add(tone.Ring, me.At + Vector3.up * .04f, Vector3.zero, 1.15f, 7, .25f, Sparks.Way.Flat); }
                    if (Now(1.25f))
                    {
                        Sparks.Sound("stomp", me.At, 1.2f, .85f);
                        for (int i = 0; i < 3; i++) Sparks.Add(i == 1 ? tone.Ring : Palette.Dust, me.At + Vector3.up * (.05f + .03f * i), Vector3.zero, .6f + .15f * i, 1.4f, 5.4f, Sparks.Way.Flat);
                        Sparks.Dust(me.At, 3.2f);
                        Sparks.Add(Palette.Crack, me.At + Vector3.up * .02f, Vector3.zero, 4.5f, 4.2f, 1, Sparks.Way.Flat, 0, 0, Random.Range(0, 360f));
                        fight.Shake(1);
                    }
                    break;
                case 1: // Sweep: turns once and swats whoever is close
                    if (t < .6f) { act.Spin = -50 * Smooth(t, 0, .5f); act.Squash = .08f; }
                    else act.Spin = -50 + 410 * Smooth(t, .6f, 1.25f);
                    me.At = Vector3.Lerp(me.From, foe.At - way * (me.Girth + foe.Girth), .55f * Mathf.Sin(Part(t, .3f, 1.8f) * Mathf.PI));
                    act.Clip = PetAnimator.EmoteA;
                    if (Now(.62f)) Sparks.Sound("whoosh1", me.Middle, 1.2f, .6f);
                    if (Now(.88f)) { Sparks.Add(tone.Slash, foe.Middle, Vector3.zero, .3f, 2.1f, 1.3f, Sparks.Way.Facing, 0, 0, Random.Range(-40, 40)); Sparks.Sound("hit1", foe.Middle, 1, .7f); }
                    break;
                default: // Falling rocks: a roar, and the sky answers
                    act.Clip = PetAnimator.EmoteB;
                    act.Pitch = -16 * Smooth(t, .1f, .6f) * (1 - Smooth(t, 2.2f, 2.8f));
                    if (Now(.1f)) { me.Pet.Shout("alarm"); Sparks.Sound("hum", me.Middle, 1.2f, .6f); Glow(me, tone, 5); }
                    int turn = 0;
                    foreach (var one in fight.Others(me))
                    {
                        float at = .95f + .3f * (turn++ % 3);
                        if (Now(at - .6f)) Sparks.Add(Palette.Fire, one.At + Vector3.up * .03f, Vector3.zero, 1.1f, 1.1f, .5f, Sparks.Way.Flat);
                        if (Now(at)) { fight.Shoot(Shot.Meteor, one.At + new Vector3(Random.Range(-1.5f, 1.5f), 5, Random.Range(-1.5f, 1.5f)), me, one, .55f, 0, 0, .42f); Sparks.Sound("whoosh2", one.At + Vector3.up * 2, .8f, .7f); }
                        if (Now(at + .55f)) Sparks.Sound("boom", one.At, .7f, 1.2f);
                    }
                    break;
            }
        }

        // ---- the parts many moves share
        private static void Leap(Dancer me, float power)
        {
            Sparks.Dust(me.At, .45f * power);
            Sparks.Sound("whoosh" + Random.Range(1, 3), me.Middle, .45f * power, Random.Range(1.1f, 1.35f));
        }

        private static void Swipe(Dancer me, Dancer foe, Palette tone, int turn, float power)
        {
            Sparks.Add(tone.Slash, foe.Middle + (me.At - foe.At).normalized * foe.Girth * .8f, Vector3.zero, .24f, .85f * power * Mathf.Clamp(foe.Girth / .28f, 1, 2), 1.4f, Sparks.Way.Facing, 0, 0, turn * 115 - 30 + Random.Range(-15, 15));
            Sparks.Sound("slash" + (turn % 2 + 1), foe.Middle, .6f, Random.Range(.95f, 1.15f));
        }

        private static void Puff(Dancer me, Palette tone)
        {
            Sparks.Burst(Palette.Smoke, me.Middle, 9, 1.1f, .6f, .34f, -.6f);
            Sparks.Burst(tone.Star, me.Middle, 6, 1.6f, .5f, .14f);
            Sparks.Sound("whoosh2", me.Middle, .7f, .9f);
        }

        public static void Blink(Vector3 at, Palette tone)
        {
            Sparks.Add(tone.Burst, at, Vector3.zero, .26f, .8f, 1.6f, Sparks.Way.Facing, 0, 0, Random.Range(0, 360f), 200);
            Sparks.Burst(Palette.Blue, at, 5, 1.2f, .45f, .16f, -2.2f);
            Sparks.Burst(tone.Soft, at, 4, .8f, .4f, .34f, -1);
            Sparks.Sound("fire", at, .5f, 1.6f);
        }

        // Light gathering around someone who is about to do something big.
        private static void Glow(Dancer me, Palette tone, float size)
        {
            for (int i = 0; i < 3; i++) Sparks.Add(tone.Ring, me.At + Vector3.up * (.04f + .02f * i), Vector3.up * .25f * i, .7f + .2f * i, size, .2f, Sparks.Way.Flat);
            Sparks.Add(tone.Soft, me.Middle, Vector3.zero, .8f, size, .4f);
            me.Pet.Light();
        }

        private static void Slam(Dancer foe, Palette tone, Vector3 ground, float power, bool loud = true)
        {
            Sparks.Hit(tone, ground + Vector3.up * .15f, foe.At.y, power, true);
            Sparks.Add(tone.Ring, ground + Vector3.up * .05f, Vector3.zero, .7f, .7f, 5, Sparks.Way.Flat);
            if (loud) Sparks.Sound("stomp", ground, .9f, 1.1f);
        }
    }

    internal enum Shot { Flame, Brick, Bomb, Star, Meteor }
}
