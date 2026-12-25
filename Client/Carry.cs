using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PetModATT.Client
{
    // Shows a fetched item with the pet. The real item stays where the server has it until the player takes it.
    internal sealed class Carry
    {
        private readonly List<Renderer> hidden = new();
        private GameObject copy;
        private Transform mouth;
        private Vector3 offset, middle;
        private Quaternion turn;
        private float longest, shrink, limit, taken;
        private Vector3 from, spot;
        private float floating;
        private bool keepOriginal;

        public Component Item { get; private set; }
        public Vector3 Position => copy.transform.position + copy.transform.rotation * (middle * shrink);

        public void Begin(Component pickup, Transform holder, Vector3 at, float biggest, bool onlyPicture = false)
        {
            End();
            limit = biggest;
            keepOriginal = onlyPicture;
            floating = 0;
            taken = Time.time;
            from = pickup.transform.position;
            Item = pickup;
            mouth = holder;
            offset = at;
            copy = new GameObject("Fetched item") { layer = 2 };
            Object.DontDestroyOnLoad(copy);
            var origin = pickup.transform;
            longest = 0;
            middle = Vector3.zero;
            turn = Quaternion.identity;
            Copy(origin, origin);
            // Large items shrink to something a small pet can carry.
            shrink = longest > limit ? limit / longest : 1;
            copy.transform.localScale = Vector3.one * shrink;
        }

        private void Copy(Transform part, Transform origin)
        {
            if (!part.gameObject.activeSelf) return;
            var filter = part.GetComponent<MeshFilter>();
            var renderer = part.GetComponent<MeshRenderer>();
            // Only the closest level of detail, so versions do not overlap.
            if (filter && renderer && renderer.enabled && filter.sharedMesh && !IsDistant(part.name))
            {
                var piece = new GameObject(part.name) { layer = 2 };
                piece.transform.SetParent(copy.transform, false);
                piece.transform.localPosition = Quaternion.Inverse(origin.rotation) * (part.position - origin.position);
                piece.transform.localRotation = Quaternion.Inverse(origin.rotation) * part.rotation;
                piece.transform.localScale = part.lossyScale;
                piece.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                QuestGame.CopyMaterials(renderer, piece.AddComponent<MeshRenderer>());
                // Hold the item by its middle, with its long side across the mouth.
                var box = filter.sharedMesh.bounds;
                var size = Vector3.Scale(box.size, part.lossyScale);
                float length = Mathf.Max(Mathf.Abs(size.x), Mathf.Max(Mathf.Abs(size.y), Mathf.Abs(size.z)));
                if (length > longest)
                {
                    longest = length;
                    var side = length == Mathf.Abs(size.x) ? Vector3.right : length == Mathf.Abs(size.y) ? Vector3.up : Vector3.forward;
                    turn = Quaternion.FromToRotation(piece.transform.localRotation * side, Vector3.right);
                    middle = piece.transform.localPosition + piece.transform.localRotation * Vector3.Scale(box.center, part.lossyScale);
                }
            }
            if (renderer && renderer.enabled && !keepOriginal)
            {
                renderer.enabled = false;
                hidden.Add(renderer);
            }
            for (int i = 0; i < part.childCount; i++) Copy(part.GetChild(i), origin);
        }

        private static bool IsDistant(string name) =>
            name.Contains("LOD1") || name.Contains("LOD2") || name.Contains("LOD3") || name.Contains("LOD_1") || name.Contains("LOD_2");

        // Shows the real item again, for example while a hand takes it.
        public void Show()
        {
            foreach (var renderer in hidden)
                if (renderer) renderer.enabled = true;
        }

        public void Hide()
        {
            foreach (var renderer in hidden)
                if (renderer) renderer.enabled = false;
        }

        // Held by the pet, or floating at a place where the player can take it.
        public void Tick(Transform body, Vector3? offer)
        {
            if (!copy || !mouth) return;
            var facing = body.rotation * turn;
            copy.transform.rotation = facing;
            floating = Mathf.MoveTowards(floating, offer.HasValue ? 1 : 0, Time.deltaTime * 2.2f);
            var place = mouth.position + body.rotation * offset;
            if (offer.HasValue) spot = offer.Value + Vector3.up * (.02f * Mathf.Sin(Time.time * 2.4f));
            if (floating > 0)
            {
                float f = floating * floating * (3 - 2 * floating);
                place = Vector3.Lerp(place, spot, f) + Vector3.up * (.12f * Mathf.Sin(f * Mathf.PI));
                facing = Quaternion.AngleAxis(Time.time * 40 * f, Vector3.up) * facing;
            }
            // Fly from the slot or the ground into the hand.
            float t = Mathf.Clamp01((Time.time - taken) / .45f);
            if (t < 1) place = Vector3.Lerp(from, place, t * t * (3 - 2 * t)) + Vector3.up * (.35f * Mathf.Sin(t * Mathf.PI));
            copy.transform.position = place - facing * (middle * shrink);
        }

        public void End()
        {
            Show();
            hidden.Clear();
            if (copy) Object.Destroy(copy);
            copy = null;
            Item = null;
        }
    }
}
