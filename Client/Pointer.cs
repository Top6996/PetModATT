using System;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PetModATT.Client
{
    // A line of blue orbs out of the right index finger. It is fixed to the hand, so bending the finger does not move it.
    // It locks onto players and items.
    internal sealed class Pointer
    {
        private const float Range = 20, Gap = .055f;
        private const int Dots = 14, Right = 1;
        private static readonly string[] Sides = { "LeftController", "RightController" };

        private sealed class Arm
        {
            public string Side;
            public Component Hand;
            public object Interactor, Click, Assist, Hard;
            public Transform Wrist, Knuckle, Tip, Palm;
            public bool WasClick = true, WasAssist = true, WasHard = true;
            public float SearchAt;
            public Vector3 Direction, Origin, TipInHand, WayInHand;
            public float Straightest;
        }

        public struct Goal
        {
            public Component Player, Item, Wearer;
            public Vector3 Point;
            public bool Valid;
        }

        private readonly Arm[] arms = { new() { Side = Sides[0] }, new() { Side = Sides[1] } };
        private readonly List<Component> players = new();
        private readonly Transform[] dots = new Transform[Dots];
        private Transform end;
        private GameObject root;
        private Component owner, lockedPlayer, itemOfPart;
        private Transform lastPart;
        private float playersAt, nextAim, clickAt;
        private int clickArm = -1;
        private Goal clickGoal;
        private bool shown, warned, noSphere;
        private Goal goal;

        public static bool On { get; set; }

        // Choosing something once: whom to challenge, or where a race ends. Works with the pointer switched off too.
        public enum Aim { None, Challenge, Race }
        public static Aim Choosing { get; private set; }
        private static float chooseUntil;
        private Aim shownAim;

        public static void Choose(Aim what)
        {
            Choosing = what;
            chooseUntil = Time.time + 22;
        }

        // A hand that closed in this frame, for taking a fetched item.
        public object Grip { get; private set; }
        // While the pet offers an item, closing a hand takes it and never sends the pet away.
        public bool Paused { get; set; }

        public Goal? Tick(Component player, bool petOut)
        {
            Grip = null;
            if (Choosing != Aim.None && Time.time > chooseUntil) Choosing = Aim.None;
            if (!player || !petOut)
            {
                Choosing = Aim.None;
                clickArm = -1;
                Show(false);
                return null;
            }
            if (owner != player)
            {
                owner = player;
                foreach (var arm in arms)
                {
                    arm.Hand = null;
                    arm.SearchAt = 0;
                }
            }
            int active = -1;
            bool clicked = false;
            var view = QuestGame.Head(owner).forward;
            for (int i = 0; i < arms.Length; i++)
            {
                var arm = arms[i];
                if (!Ready(arm)) continue;
                bool click = QuestGame.Pressed(arm.Click), assist = QuestGame.Pressed(arm.Assist), hard = QuestGame.Pressed(arm.Hard);
                bool newClick = click && !arm.WasClick, newAssist = assist && !arm.WasAssist, newHard = hard && !arm.WasHard;
                arm.WasClick = click;
                arm.WasAssist = assist;
                arm.WasHard = hard;
                if (newClick || newHard) Grip = arm.Interactor;
                // Only the right hand points, and only roughly where the player looks.
                if (!On && Choosing == Aim.None || Paused || i != Right || QuestGame.IsHolding(arm.Interactor)) continue;
                arm.Origin = Direction(arm);
                if (Vector3.Dot(arm.Direction, view) < .2f) continue;
                active = i;
                clicked = newClick || newAssist || newHard;
            }

            // A grip can also grab something close. Send the pet only when the hand stayed empty.
            if (clickArm >= 0 && Time.time >= clickAt)
            {
                bool empty = !Paused && !QuestGame.IsHolding(arms[clickArm].Interactor);
                clickArm = -1;
                if (empty) return clickGoal;
            }
            if (active < 0)
            {
                lockedPlayer = null;
                Show(false);
                return null;
            }

            var hand = arms[active];
            // Start a little in front of the finger, so the orbs leave it without touching it.
            var from = hand.Origin + hand.Direction * Gap;
            if (Time.time >= nextAim || clicked)
            {
                goal = Find(from, hand.Direction);
                nextAim = Time.time + .05f;
            }
            Draw(from, goal);
            if (clicked && goal.Valid && (goal.Player || (goal.Point - from).sqrMagnitude > .5f * .5f))
            {
                clickArm = active;
                clickGoal = goal;
                clickAt = Time.time + .15f;
            }
            return null;
        }

        private bool Ready(Arm arm)
        {
            if (arm.Hand && arm.Palm) return true;
            if (Time.time < arm.SearchAt) return false;
            arm.SearchAt = Time.time + 2;
            var hand = QuestGame.Hand(owner, arm.Side);
            if (!hand) return false;
            arm.Interactor = QuestGame.Interactor(hand);
            arm.Click = QuestGame.Button(hand, "Interact");
            arm.Assist = QuestGame.Button(hand, "GrabAssist");
            arm.Hard = QuestGame.Button(hand, "HardInteract");
            arm.Palm = QuestGame.Palm(owner, arm.Side);
            string side = arm.Side[0] == 'L' ? "_L_" : "_R_";
            Transform wrist = null;
            try { wrist = QuestGame.Read(QuestGame.Read(hand, "Hand"), "IKWrist") as Transform; }
            catch (Exception) { /* Search the whole player below. */ }
            // The hand the player sees comes first. Hidden copies of the hand are skipped.
            foreach (var place in new[] { wrist, hand.transform, owner.transform })
            {
                if (!place) continue;
                arm.Tip = Nearest(place, "indexEnd" + side + "term", arm.Palm.position);
                if (!arm.Tip) arm.Tip = Nearest(place, "indexEnd" + side + "jnt", arm.Palm.position);
                arm.Knuckle = arm.Tip ? Above(arm.Tip, "index_01" + side + "jnt") : null;
                if (arm.Knuckle) break;
            }
            if (!arm.Knuckle) arm.Tip = null;
            else MelonLogger.Msg($"Pet Mod ATT | Pointer uses {arm.Tip.name} on {arm.Side}.");
            arm.Wrist = wrist ? wrist : hand.transform;
            if (!arm.Tip) MelonLogger.Warning("Pet Mod ATT | Fingertip not found on " + arm.Side + ", pointing from the hand.");
            arm.Hand = hand;
            arm.Straightest = -2;
            return arm.Palm;
        }

        private static Transform Nearest(Transform place, string name, Vector3 palm)
        {
            Transform best = null;
            float range = .35f * .35f;
            void Search(Transform part)
            {
                if (!part.gameObject.activeSelf) return;
                float far = part.name == name ? (part.position - palm).sqrMagnitude : float.MaxValue;
                if (far < range)
                {
                    range = far;
                    best = part;
                }
                for (int i = 0; i < part.childCount; i++) Search(part.GetChild(i));
            }
            if (place.gameObject.activeInHierarchy) Search(place);
            return best;
        }

        private static Transform Above(Transform part, string name)
        {
            for (int i = 0; i < 6 && part; i++, part = part.parent)
                if (part.name == name) return part;
            return null;
        }

        // Measures the fingertip once while the finger is straight. After that the line is part of the hand itself.
        private static Vector3 Direction(Arm arm)
        {
            Vector3 origin, wanted;
            if (arm.Tip && arm.Knuckle)
            {
                var reach = arm.Tip.position - arm.Knuckle.position;
                var palm = arm.Knuckle.position - arm.Wrist.position;
                float straight = palm.sqrMagnitude > .0001f ? Vector3.Dot(reach.normalized, palm.normalized) : 1;
                if (straight > arm.Straightest + .004f)
                {
                    arm.Straightest = straight;
                    // A bent finger is only a first guess: use its length along the hand until it is seen straight.
                    var along = straight > .8f ? reach : palm.normalized * Mathf.Max(reach.magnitude, .07f);
                    arm.WayInHand = arm.Wrist.InverseTransformDirection(along.normalized);
                    arm.TipInHand = Quaternion.Inverse(arm.Wrist.rotation) * (arm.Knuckle.position + along - arm.Wrist.position);
                }
                origin = arm.Wrist.position + arm.Wrist.rotation * arm.TipInHand;
                wanted = arm.Wrist.TransformDirection(arm.WayInHand);
            }
            else
            {
                origin = arm.Palm.position;
                wanted = arm.Hand.transform.forward;
            }
            // Smooth out small hand shakes, but follow quick moves.
            float turn = Vector3.Angle(arm.Direction, wanted);
            arm.Direction = arm.Direction == Vector3.zero || turn > 40 ? wanted :
                Vector3.Lerp(arm.Direction, wanted, Mathf.Clamp01(Time.deltaTime * (8 + turn * 2))).normalized;
            return origin;
        }

        private bool Cast(Vector3 from, Vector3 direction, float range, out RaycastHit hit)
        {
            // Step past the player's own body.
            for (int i = 0; i < 4; i++)
            {
                if (!Physics.Raycast(from, direction, out hit, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
                if (!hit.transform || !hit.transform.IsChildOf(owner.transform)) return true;
                range -= hit.distance + .03f;
                from = hit.point + direction * .03f;
                if (range <= 0) break;
            }
            hit = default;
            return false;
        }

        private Goal Find(Vector3 from, Vector3 direction)
        {
            bool solid = Cast(from, direction, Range, out var hit);
            float reach = solid ? hit.distance : Range;

            // Players. Once locked, small aiming errors keep the lock.
            if (Time.time >= playersAt)
            {
                players.Clear();
                players.AddRange(QuestGame.Near());
                playersAt = Time.time + 1.5f;
            }
            // Items: in a slot, or loose. Slots are often sensor areas, so look at those too.
            bool items = Choosing == Aim.None;
            var item = solid && items ? ItemOf(hit.transform) : null;
            if (items && (!item || !QuestGame.Slot(item)))
            {
                var at = from;
                float left = Mathf.Min(reach + .25f, Range);
                for (int i = 0; i < 12 && left > 0 && Physics.Raycast(at, direction, out var area, left, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide); i++)
                {
                    var stored = area.transform.IsChildOf(owner.transform) ? null : ItemOf(area.collider.transform);
                    if (stored && (!item || QuestGame.Slot(stored)))
                    {
                        item = stored;
                        if (QuestGame.Slot(stored)) break;
                    }
                    left -= area.distance + .02f;
                    at = area.point + direction * .02f;
                }
            }
            if (items && !item && !noSphere)
                try
                {
                    if (Physics.SphereCast(from, .16f, direction, out var near, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)) item = ItemOf(near.collider.transform);
                }
                catch (Exception) { noSphere = true; }
            // Aiming right at something a player wears means that item, not the player.
            if (item && QuestGame.Wearer(item)) return new Goal { Item = item, Wearer = QuestGame.Wearer(item), Point = item.transform.position, Valid = true };
            Component best = null;
            float bestAngle = float.MaxValue;
            Vector3 chest = default;
            foreach (var player in players)
            {
                // A finish line is a place, never a person.
                if (!player || Choosing == Aim.Race) continue;
                var head = QuestGame.Head(player);
                if (!head) continue;
                var middle = Vector3.Lerp(QuestGame.Feet(player), head.position, .7f);
                var offset = middle - from;
                float distance = offset.magnitude, angle = Vector3.Angle(direction, offset);
                float allowed = (player == lockedPlayer ? 16 : 10) + Mathf.Clamp(20 / Mathf.Max(distance, 1), 0, 12);
                if (distance > Range || angle > allowed || angle >= bestAngle) continue;
                // Not through walls.
                if (Cast(from, offset / distance, distance - .5f, out var wall) && !wall.transform.IsChildOf(player.transform)) continue;
                best = player;
                bestAngle = angle;
                chest = middle;
            }
            lockedPlayer = best;
            if (best) return new Goal { Player = best, Point = chest, Valid = true };

            if (item) return new Goal { Item = item, Wearer = QuestGame.Wearer(item), Point = item.transform.position, Valid = true };

            // Otherwise a place on the ground.
            var spot = solid ? hit.point : from + direction * 7;
            if (solid && hit.normal.y > .5f) return new Goal { Point = spot, Valid = true };
            if (solid) spot += hit.normal * .45f;
            return Cast(spot + Vector3.up * .1f, Vector3.down, 14, out var floor) && floor.normal.y > .5f
                ? new Goal { Point = floor.point, Valid = true } : new Goal { Point = spot };
        }

        private Component ItemOf(Transform part)
        {
            if (!part) return null;
            if (part != lastPart)
            {
                lastPart = part;
                itemOfPart = QuestGame.Pickup(part);
            }
            // Something another player wears can only be asked for, and only if they have the mod to answer.
            return QuestGame.IsFree(itemOfPart) || Share.HasMod(QuestGame.Wearer(itemOfPart)) ? itemOfPart : null;
        }

        private void Build()
        {
            root = new GameObject("Pet pointer");
            Object.DontDestroyOnLoad(root);
            var mesh = PetBody.Sphere();
            var blue = PetBody.Plain(new Color(.16f, .55f, 1f));
            for (int i = 0; i <= Dots; i++)
            {
                var dot = new GameObject("Orb") { layer = 2 };
                dot.transform.SetParent(root.transform, false);
                dot.AddComponent<MeshFilter>().sharedMesh = mesh;
                PetBody.Dress(dot.AddComponent<MeshRenderer>(), blue);
                if (i == Dots) end = dot.transform;
                else dots[i] = dot.transform;
            }
        }

        private void Show(bool visible)
        {
            if (shown == visible) return;
            shown = visible;
            if (root) root.SetActive(visible);
        }

        private void Draw(Vector3 from, Goal target)
        {
            try
            {
                if (!root) Build();
                Show(true);
                root.SetActive(true);
                if (shownAim != Choosing)
                {
                    // Red to challenge, gold to race, blue for everything else.
                    shownAim = Choosing;
                    var paint = PetBody.Tone(shownAim == Aim.Challenge ? new Color(1f, .22f, .20f) : shownAim == Aim.Race ? new Color(1f, .72f, .12f) : new Color(.16f, .55f, 1f));
                    foreach (var dot in dots) dot.GetComponent<MeshRenderer>().sharedMaterial = paint;
                    end.GetComponent<MeshRenderer>().sharedMaterial = paint;
                }
                var path = target.Point - from;
                float length = path.magnitude, flow = Time.time * 1.4f % 1;
                for (int i = 0; i < Dots; i++)
                {
                    // Orbs leave the fingertip and travel to the target.
                    float t = (i + flow) / Dots;
                    dots[i].position = from + path * t;
                    float size = Mathf.Lerp(.016f, .07f, Mathf.Clamp01(length * t / 9)) * Mathf.Clamp01(Mathf.Min(t, 1 - t) * 12);
                    dots[i].localScale = Vector3.one * size;
                }
                bool locked = target.Player || target.Item;
                float pulse = 1 + .16f * Mathf.Sin(Time.time * (locked ? 11 : 5));
                end.position = target.Point + (locked ? Vector3.zero : Vector3.up * .05f);
                end.localScale = Vector3.one * ((target.Player ? .24f : target.Item ? .15f : .13f) * (target.Valid ? pulse : .5f));
            }
            catch (Exception error)
            {
                if (!warned) MelonLogger.Warning("Pet Mod ATT | Pointer orbs unavailable: " + error.GetBaseException().Message);
                warned = true;
            }
        }

        public void Destroy()
        {
            if (root) Object.Destroy(root);
        }
    }
}
