using System;
using System.Collections;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;

namespace PetModATT.Client
{
    // Gives the mod's own orbs room on the wheel. The game puts nested orbs about six centimetres apart, which is
    // less than a hand can aim. Here they stand on wide arcs, and while one group is open its neighbours step aside.
    internal static class Wheel
    {
        // Metres between neighbours, and between a group's orb and its content.
        public const float Gap = .145f;
        private const float First = .27f, Second = .165f;

        // Where orb number i of n stands, seen from the orb that opened them. X points away from the wheel's centre, Y sideways.
        public static Vector2 Place(int i, int n, float lean, bool inner)
        {
            float widest = (inner ? 258 : 160) * Mathf.Deg2Rad, least = inner ? Second : First;
            if (n == 1) return new Vector2(Mathf.Cos(lean), Mathf.Sin(lean)) * least;
            // A larger circle when many orbs share it.
            float step = Mathf.Min(widest / (n - 1), 52 * Mathf.Deg2Rad), radius = Mathf.Max(least, Gap / (2 * Mathf.Sin(step / 2)));
            float angle = lean + (i - (n - 1) / 2f) * step;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }

        // Turns a group so that no orb of it lands close to any other orb that is still there. All places are seen from the bone.
        public static float Lean(Vector2 group, int n, List<Vector2> others)
        {
            float best = 0, most = float.MinValue, straight = Mathf.Atan2(group.y, group.x);
            for (int turn = 0; turn < 60; turn++)
            {
                float lean = straight + turn * 6 * Mathf.Deg2Rad, near = Gap, far = 0;
                for (int i = 0; i < n; i++)
                {
                    var at = group + Place(i, n, lean, true);
                    foreach (var other in others) near = Mathf.Min(near, (at - other).magnitude);
                    far = Mathf.Max(far, at.magnitude);
                }
                // Room comes first, a short way for the hand second.
                float score = near * 10 - far * .25f;
                if (score <= most) continue;
                most = score;
                best = lean;
            }
            return best;
        }

        private sealed class Group
        {
            public object Action;
            public readonly List<Transform> Orbs = new();
            public Vector2[] Places;
            public Vector3 Origin;
        }

        private static Group outer, inner;
        private static Transform center;
        private static Vector3 away, across;
        private static bool failed, tucked;

        public static int Orbs => (outer?.Orbs.Count ?? 0) + (inner?.Orbs.Count ?? 0);

        private static Group Read(object action)
        {
            var group = new Group { Action = action };
            var list = QuestGame.Read(action, "spawnedBubbles");
            int count = (int)QuestGame.Read(list, "Count");
            var item = QuestGame.Property(list, "Item");
            for (int i = 0; i < count; i++) group.Orbs.Add(((Component)item.GetValue(list, new object[] { i })).transform);
            return group;
        }

        // Right after the game opened one of our groups.
        public static void Opened(object action, object bubble, bool main)
        {
            if (failed) return;
            try
            {
                var origin = ((Component)bubble).transform;
                if (main && outer != null && Same(outer.Action, action)) return;
                if (!main && inner != null && Same(inner.Action, action)) return;
                var group = Read(action);
                if (group.Orbs.Count == 0) return;
                center = QuestGame.Read(QuestGame.Read(bubble, "Controller"), "MenusParent") as Transform;
                group.Places = new Vector2[group.Orbs.Count];
                // Kept relative to the wheel, which follows the hand and the view.
                group.Origin = center.InverseTransformPoint(origin.position);
                if (main)
                {
                    away = group.Origin;
                    away.z = 0;
                    away = away.sqrMagnitude > .000001f ? away.normalized : Vector3.up;
                    across = Vector3.Cross(Vector3.forward, away);
                    inner = null;
                    tucked = false;
                    outer = group;
                }
                else
                {
                    if (outer == null) return;
                    inner = group;
                    // The orb itself stays where it is, the others leave until the hand goes back to the bone.
                    foreach (var other in outer.Orbs)
                        if (other && other != origin) other.position = center.position + Vector3.down * 60;
                    tucked = true;
                }
                float lean = 0;
                if (!main)
                {
                    var from = group.Origin - outer.Origin;
                    float scale = Mathf.Max(.0001f, Mathf.Abs(center.lossyScale.x));
                    var others = new List<Vector2> { Vector2.zero };
                    var all = QuestGame.Read(QuestGame.Read(bubble, "Controller"), "spawnedMenus");
                    var item = QuestGame.Property(all, "Item");
                    for (int i = 0, count = (int)QuestGame.Read(all, "Count"); i < count; i++)
                    {
                        var orb = ((Component)item.GetValue(all, new object[] { i })).transform;
                        if (orb == origin || group.Orbs.Contains(orb)) continue;
                        var seen = center.InverseTransformPoint(orb.position) - outer.Origin;
                        others.Add(new Vector2(Vector3.Dot(seen, away), Vector3.Dot(seen, across)) * scale);
                    }
                    lean = Lean(new Vector2(Vector3.Dot(from, away), Vector3.Dot(from, across)) * scale, group.Orbs.Count, others);
                }
                for (int i = 0; i < group.Orbs.Count; i++) group.Places[i] = Place(i, group.Orbs.Count, lean, !main);
                Arrange(group);
            }
            catch (Exception error)
            {
                failed = true;
                MelonLogger.Warning("Pet Mod ATT | Orbs stay where the game puts them: " + error.GetBaseException().Message);
            }
        }

        private static bool Same(object a, object b) => Equals(QuestGame.Read(a, "Pointer"), QuestGame.Read(b, "Pointer")) && (bool)QuestGame.Read(a, "isSelected");

        private static void Arrange(Group group)
        {
            // Scale of the wheel object, so centimetres stay centimetres.
            float size = Mathf.Max(.0001f, Mathf.Abs(center.lossyScale.x));
            for (int i = 0; i < group.Orbs.Count; i++)
                if (group.Orbs[i]) group.Orbs[i].position = center.TransformPoint(group.Origin + (away * group.Places[i].x + across * group.Places[i].y) / size);
        }

        // Only does something while the bone is open: brings the neighbours back when a group closes.
        public static void Tick()
        {
            if (outer == null || failed) return;
            try
            {
                if (!center || !(bool)QuestGame.Read(outer.Action, "isSelected"))
                {
                    outer = inner = null;
                    tucked = false;
                    return;
                }
                if (inner != null && !(bool)QuestGame.Read(inner.Action, "isSelected")) inner = null;
                if (inner != null || !tucked) return;
                tucked = false;
                Arrange(outer);
            }
            catch (Exception error)
            {
                outer = inner = null;
                failed = true;
                MelonLogger.Warning("Pet Mod ATT | Orb layout stopped: " + error.GetBaseException().Message);
            }
        }
    }
}
