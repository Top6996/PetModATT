using System;
using MelonLoader;
using UnityEngine;

namespace PetModATT.Client
{
    // The player rides a grown pet. Looking and the thumbstick steer. The game's own body keeps colliding,
    // so walls and floors still count, and other players simply see the player move.
    internal sealed class Flight
    {
        private const float TopSpeed = 9, Ceiling = 25, Seat = .95f;
        private Component player;
        private Vector3 speed;
        private float lowestHealth;
        private bool landing;

        public bool Active => player;
        public float Speed => speed.magnitude;

        public bool Begin(Component rider)
        {
            if (Active || !rider) return false;
            if (!QuestGame.CanFly(rider)) return false;
            player = rider;
            speed = Vector3.zero;
            landing = false;
            lowestHealth = QuestGame.Health(rider);
            QuestGame.HoldWalking(rider, true);
            return true;
        }

        // Down to the ground first, then off.
        public void Land() => landing = Active;

        public void End()
        {
            if (player)
                try { QuestGame.HoldWalking(player, false); }
                catch (Exception error) { MelonLogger.Warning("Pet Mod ATT | Walking could not be given back: " + error.GetBaseException().Message); }
            player = null;
        }

        // False once the ride is over.
        public bool Tick(float dt)
        {
            if (!player || player != QuestGame.Current || !QuestGame.Head(player))
            {
                End();
                return false;
            }
            // Getting hurt ends the ride. A mount is no way out of a fight.
            float health = QuestGame.Health(player);
            if (health < lowestHealth - .02f)
                landing = true;
            lowestHealth = Mathf.Min(lowestHealth, health) + dt * .01f;

            var feet = QuestGame.Feet(player);
            bool ground = Physics.Raycast(feet + Vector3.up * .3f, Vector3.down, out var floor, 60, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float height = ground ? feet.y - floor.point.y : 60;
            var wish = Vector3.zero;
            if (landing) wish = Vector3.down * (height > 6 ? 6 : 2.6f);
            else
            {
                var stick = QuestGame.Stick(player);
                var head = QuestGame.Head(player);
                var forward = head.forward;
                var side = head.right;
                side.y = 0;
                if (stick.magnitude > .15f) wish = (forward * stick.y + side.normalized * stick.x * .7f) * TopSpeed;
                // Stay off the ground so the pet has room, and below the ceiling.
                float up = 0;
                if (height < Seat) up = (Seat - height) * 2;
                else if (height < Seat + .3f && wish.y < 0) wish.y = 0;
                wish.y += up + .12f * Mathf.Sin(Time.time * 2.2f);
                // Slows down before the ceiling instead of bumping into it.
                wish.y = Mathf.Min(wish.y, (Ceiling - height) * 1.2f);
            }
            // Soft starts and stops are easier on the stomach.
            speed = Vector3.Lerp(speed, wish, 1 - Mathf.Exp(-dt * (landing ? 5 : 2.6f)));
            var before = feet;
            QuestGame.MoveBody(player, speed * dt);
            var moved = QuestGame.Feet(player) - before;
            // Bumped into something: lose the speed instead of pushing on.
            if (dt > 0 && moved.magnitude < speed.magnitude * dt * .35f) speed *= .8f;
            if (landing && (height < .08f || ground && moved.y > -.001f && height < .5f))
            {
                End();
                return false;
            }
            return true;
        }
    }
}
