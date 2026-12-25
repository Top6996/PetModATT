using System.Collections.Generic;
using UnityEngine;

namespace PetModATT.Client
{
    internal enum Feel { None, Bumped, ClimbedUp, JumpedDown }

    // Moves a pet through the real world: up steps and ledges, down drops, around walls, and along the
    // path the player took when the straight way is closed.
    internal sealed class Walker
    {
        private const float Low = .2f, Body = .27f, DeepestDrop = 4;
        private static readonly float[] Turns = { 30, 60, 95, 130 };

        private readonly List<Vector3> trail = new();
        private int next = -1;
        private Vector3 hopFrom, hopTo;
        private float hopTime, hopLength, hopHeight;
        private float side = 1, sideUntil, lookAt, bumpAt;
        private bool open = true;

        public Vector3 Position;
        public float Scale = 1;
        // Height above the ground for pets that fly. Zero means landed.
        public float Hover;
        public float Altitude { get; private set; }
        public Component Owner;
        public bool Hopping => hopLength > 0;
        public float HopPhase => Hopping ? Mathf.Clamp01(hopTime / hopLength) : 0;
        // Seconds without getting anywhere.
        public float Stuck { get; private set; }
        public bool OnTrail => next >= 0;
        private float Climb => Mathf.Clamp(1.05f * Scale, .8f, 1.7f);

        public void Place(Vector3 position)
        {
            Position = position;
            hopLength = 0;
            Stuck = 0;
            next = -1;
        }

        public void ForgetTrail()
        {
            trail.Clear();
            next = -1;
        }

        // One ray that ignores players, held items and sensor areas.
        private bool Ray(Vector3 from, Vector3 direction, float range, out RaycastHit hit)
        {
            for (int i = 0; i < 5; i++)
            {
                if (!Physics.Raycast(from, direction, out hit, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
                var body = hit.rigidbody;
                bool ignore = hit.transform && Owner && hit.transform.IsChildOf(Owner.transform) || body && !body.isKinematic;
                if (!ignore) return true;
                range -= hit.distance + .02f;
                from = hit.point + direction * .02f;
                if (range <= 0) break;
            }
            hit = default;
            return false;
        }

        private bool Wall(Vector3 direction, float range, out RaycastHit hit) =>
            Ray(Position + Vector3.up * Low * Mathf.Min(1, Scale), direction, range, out hit) && hit.normal.y < .5f;

        private bool Floor(Vector3 at, float up, float down, out Vector3 point)
        {
            bool found = Ray(at + Vector3.up * up, Vector3.down, up + down, out var hit) && hit.normal.y > .5f;
            point = hit.point;
            return found;
        }

        // The top of whatever is in the way, if the pet can jump onto it.
        private bool Ledge(Vector3 direction, float distance, out Vector3 landing)
        {
            foreach (float beyond in new[] { .16f, .34f })
            {
                landing = default;
                if (!Floor(Position + direction * (distance + beyond), Climb + .3f, 0, out var top)) continue;
                float rise = top.y - Position.y;
                if (rise < .03f || rise > Climb) continue;
                // Room for the body up there, and on the way.
                if (Ray(top + Vector3.up * .06f, Vector3.up, .42f * Scale, out _)) continue;
                if (Ray(Position + Vector3.up * (rise + .22f), direction, distance + beyond, out _)) continue;
                landing = top;
                return true;
            }
            landing = default;
            return false;
        }

        private void Hop(Vector3 landing, float speed)
        {
            hopFrom = Position;
            hopTo = landing;
            hopTime = 0;
            var flat = landing - Position;
            float rise = flat.y;
            flat.y = 0;
            hopLength = Mathf.Clamp(flat.magnitude / Mathf.Max(speed, 1.6f), .16f, .5f) + Mathf.Abs(rise) * .16f;
            hopHeight = rise > 0 ? .07f + rise * .22f : .10f;
        }

        // The place itself, or the last free one before a wall as seen from the middle.
        public void Keep(Vector3 middle, ref Vector3 place, float room)
        {
            var way = place - middle;
            way.y = 0;
            float far = way.magnitude;
            if (far < .05f) return;
            way /= far;
            if (!Ray(middle + Vector3.up * .55f, way, far + room, out var wall) || wall.normal.y > .6f) return;
            float free = Mathf.Max(0, wall.distance - room);
            if (free < far) place = new Vector3(middle.x + way.x * free, place.y, middle.z + way.z * free);
        }

        // The ground below a place, close to a known height.
        public float Under(Vector3 place, float around)
        {
            place.y = around;
            return Floor(place, 1.3f, 2.2f, out var ground) ? ground.y : around;
        }

        // Remembers where the player walked.
        public void Remember(Vector3 feet)
        {
            if (trail.Count > 0)
            {
                float step = (feet - trail[^1]).sqrMagnitude;
                if (step < .4f * .4f) return;
                // A teleport: the old path leads nowhere.
                if (step > 25) ForgetTrail();
            }
            trail.Add(feet);
            if (trail.Count <= 160) return;
            trail.RemoveAt(0);
            if (next > 0) next--;
        }

        // Straight to the goal when the way is open, otherwise along the player's own path.
        public Vector3 Route(Vector3 goal, Vector3 feet, float now)
        {
            var flat = goal - Position;
            flat.y = 0;
            float distance = flat.magnitude;
            if (now >= lookAt)
            {
                lookAt = now + .2f;
                // Pets in the air do not care how high the ground is.
                float step = Hover > 0 ? 0 : Mathf.Abs(feet.y - Position.y);
                open = distance < 1 && step < .9f || step < 1.1f &&
                    !(Wall(flat / Mathf.Max(distance, .01f), Mathf.Min(distance, 9), out var hit) && !Ledge(flat / distance, hit.distance, out _));
                if (open) next = -1;
                else if (next < 0)
                {
                    // Join the path at its nearest point, the latest one if several are close.
                    float best = 4.5f * 4.5f;
                    for (int i = 0; i < trail.Count; i++)
                    {
                        float far = (trail[i] - Position).sqrMagnitude;
                        if (far > best + .05f) continue;
                        best = far;
                        next = i;
                    }
                }
            }
            if (next < 0) return goal;
            while (next < trail.Count)
            {
                var step = trail[next] - Position;
                if (step.x * step.x + step.z * step.z > .45f * .45f || Hover <= 0 && Mathf.Abs(step.y) > 1.2f) return trail[next];
                next++;
            }
            next = -1;
            return goal;
        }

        // Moves one step. Returns what the pet felt, and the ground speed it really had.
        public Feel Move(Vector3 wish, float now, float dt, float targetHeight, out Vector3 done)
        {
            done = Vector3.zero;
            if (Hover > 0 || Altitude > .05f) return Fly(wish, now, dt, targetHeight, out done);
            Altitude = 0;
            if (Hopping)
            {
                hopTime += dt;
                float t = Mathf.Clamp01(hopTime / hopLength);
                var at = Vector3.Lerp(hopFrom, hopTo, t);
                at.y += hopHeight * 4 * t * (1 - t);
                done = (hopTo - hopFrom) / hopLength;
                done.y = 0;
                Position = t < 1 ? at : hopTo;
                if (t >= 1) hopLength = 0;
                Stuck = 0;
                return Feel.None;
            }

            float speed = wish.magnitude;
            if (speed < .05f)
            {
                Settle(dt, 3);
                Stuck = Mathf.Max(0, Stuck - dt);
                return Feel.None;
            }
            var way = wish / speed;
            var feel = Feel.None;
            float ahead = Body * Mathf.Min(1, Scale) + .1f + speed * .22f;
            if (Wall(way, ahead, out var wall))
            {
                bool near = wall.distance < Body * Mathf.Min(1, Scale) + speed * dt + .06f;
                if (Ledge(way, wall.distance, out var top))
                {
                    if (near)
                    {
                        Hop(top, speed);
                        Stuck = 0;
                        return Feel.ClimbedUp;
                    }
                }
                else
                {
                    if (near && speed > 1.9f && Vector3.Dot(way, wall.normal) < -.85f && now > bumpAt)
                    {
                        bumpAt = now + 6;
                        Stuck += dt;
                        return Feel.Bumped;
                    }
                    // Walk around it. Keep to one side for a moment, so the pet does not dither.
                    if (now > sideUntil) side = Vector3.Dot(Vector3.Cross(Vector3.up, wall.normal), way) >= 0 ? -1 : 1;
                    bool free = false;
                    foreach (float turn in Turns)
                    {
                        foreach (float hand in new[] { side, -side })
                        {
                            var other = Quaternion.AngleAxis(turn * hand, Vector3.up) * way;
                            if (Wall(other, Body + .25f, out var again) && !Ledge(other, again.distance, out _)) continue;
                            if (!Floor(Position + other * .3f, .6f, 1.2f, out _)) continue;
                            way = other;
                            side = hand;
                            sideUntil = now + .8f;
                            free = true;
                            break;
                        }
                        if (free) break;
                    }
                    if (!free)
                    {
                        Stuck += dt;
                        Settle(dt, 3);
                        return feel;
                    }
                    // Going round still counts as slow progress.
                    Stuck += dt * .35f;
                }
            }
            else Stuck = Mathf.Max(0, Stuck - dt * 2);

            var place = Position + way * (speed * dt);
            if (Floor(place, .62f, .42f, out var ground))
            {
                float rise = ground.y - Position.y;
                if (rise > .3f && rise <= Climb)
                {
                    Hop(ground + way * .05f, speed);
                    return Feel.ClimbedUp;
                }
                place.y = Mathf.MoveTowards(Position.y, ground.y, Mathf.Max(3, speed * 1.6f) * dt);
            }
            else if (Floor(Position + way * .42f, .3f, DeepestDrop, out var below) && (Position.y - below.y < 1.3f || targetHeight < Position.y - .8f))
            {
                Hop(below, speed);
                return Feel.JumpedDown;
            }
            else
            {
                // An edge with nothing below: stop here.
                Stuck += dt;
                return feel;
            }
            done = way * speed;
            Position = place;
            return feel;
        }

        // In the air walls are flown over or around, and drops do not matter.
        private Feel Fly(Vector3 wish, float now, float dt, float targetHeight, out Vector3 done)
        {
            hopLength = 0;
            done = Vector3.zero;
            float speed = wish.magnitude;
            var way = speed > .05f ? wish / speed : Vector3.zero;
            var feel = Feel.None;
            bool ground = Ray(Position + Vector3.up * .3f, Vector3.down, 12, out var floor);
            float under = ground ? floor.point.y : targetHeight;
            // Stay with the player's height, but never inside a hill or a table.
            float wanted = Hover > 0 ? Mathf.Max(targetHeight, under) + Hover : under;
            if (speed > .05f && Ray(Position + Vector3.up * .12f, way, .55f + speed * .35f, out var wall) && wall.normal.y < .6f)
            {
                bool over = !Ray(Position + Vector3.up * 1.3f, way, 1 + speed * .35f, out _) && !Ray(Position + Vector3.up * .2f, Vector3.up, 1.2f, out _);
                if (wall.distance < .34f && speed > 2.6f && Vector3.Dot(way, wall.normal) < -.9f && now > bumpAt)
                {
                    bumpAt = now + 8;
                    return Feel.Bumped;
                }
                if (over)
                {
                    wanted = Position.y + 1.2f;
                    if (wall.distance < .45f) speed *= .15f;
                }
                else
                {
                    if (now > sideUntil) side = Vector3.Dot(Vector3.Cross(Vector3.up, wall.normal), way) >= 0 ? -1 : 1;
                    bool free = false;
                    foreach (float turn in Turns)
                    {
                        foreach (float hand in new[] { side, -side })
                        {
                            var other = Quaternion.AngleAxis(turn * hand, Vector3.up) * way;
                            if (Ray(Position + Vector3.up * .12f, other, .75f, out _)) continue;
                            way = other;
                            side = hand;
                            sideUntil = now + .8f;
                            free = true;
                            break;
                        }
                        if (free) break;
                    }
                    if (!free) speed = 0;
                    Stuck += dt * (free ? .35f : 1);
                }
            }
            else Stuck = Mathf.Max(0, Stuck - dt * 2);
            // Never through a ceiling.
            float climb = Mathf.Clamp((wanted - Position.y) * 3, -3.2f, 3.4f);
            if (climb > .1f && Ray(Position + Vector3.up * .3f, Vector3.up, .35f, out _)) climb = 0;
            Position += way * (speed * dt) + Vector3.up * (climb * dt);
            if (ground && Position.y < under) Position.y = under;
            Altitude = ground ? Position.y - under : 0;
            if (Hover <= 0 && Altitude < .03f) Altitude = 0;
            done = way * speed;
            return feel;
        }

        private void Settle(float dt, float speed)
        {
            if (Floor(Position, .62f, 1.4f, out var ground)) Position.y = Mathf.MoveTowards(Position.y, ground.y, speed * dt);
        }
    }
}
