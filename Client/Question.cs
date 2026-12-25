using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PetModATT.Client
{
    // A friend's pet asks for something this player wears. Two orbs appear: touch yes or no. Ignoring it means no.
    internal sealed class Question
    {
        private const float Touch = .11f, Patience = 15;

        private readonly GameObject root;
        private readonly Transform yes, no;
        private readonly Component item;
        private readonly Carry picture = new();
        private readonly float started;
        private readonly bool hasItem;
        public readonly long Asker;

        public Question(long asker, Component wanted, GameObject yesOrb, GameObject noOrb, GameObject about = null, Sign.Text? text = null)
        {
            Asker = asker;
            item = wanted;
            started = Time.time;
            root = new GameObject("Pet question");
            Object.DontDestroyOnLoad(root);
            yes = yesOrb.transform;
            no = noOrb.transform;
            foreach (var (orb, x) in new[] { (yes, .17f), (no, -.17f) })
            {
                orb.SetParent(root.transform, false);
                orb.localPosition = new Vector3(x, 0, 0);
                orb.localScale = Vector3.one * 1.5f;
                // Icons face forward. Turn them towards the player.
                orb.localRotation = Quaternion.Euler(0, 180, 0);
            }
            Follow(true);
            hasItem = item;
            if (text is { } words)
            {
                var sign = Sign.Make(words, Color.white);
                sign.transform.SetParent(root.transform, false);
                sign.transform.localPosition = new Vector3(0, .26f, 0);
                sign.transform.localScale = Vector3.one * .055f;
            }
            if (hasItem) picture.Begin(item, root.transform, new Vector3(0, .13f, 0), .2f, true);
            if (!about) return;
            about.transform.SetParent(root.transform, false);
            about.transform.localPosition = new Vector3(0, .13f, 0);
            about.transform.localScale = Vector3.one * 1.8f;
            about.transform.localRotation = Quaternion.Euler(0, 180, 0);
        }

        private void Follow(bool now)
        {
            var head = QuestGame.Head(QuestGame.Current);
            var forward = head.forward;
            forward.y = 0;
            forward = forward.sqrMagnitude > .01f ? forward.normalized : Vector3.forward;
            var place = head.position + forward * .5f + Vector3.down * .22f;
            var turn = Quaternion.LookRotation(forward);
            float ease = now ? 1 : Mathf.Clamp01(Time.deltaTime * 3);
            root.transform.position = Vector3.Lerp(root.transform.position, place, ease);
            root.transform.rotation = Quaternion.Slerp(root.transform.rotation, turn, ease);
        }

        // Null while waiting. True or false once answered.
        public bool? Tick()
        {
            if (!root || !QuestGame.Current || !QuestGame.Head(QuestGame.Current)) return false;
            if (Time.time - started > Patience || hasItem && !QuestGame.IsMineAndStored(item)) return false;
            Follow(false);
            if (hasItem) picture.Tick(root.transform, null);
            // A short pause first, so a hand that happens to be there does not answer.
            if (Time.time - started < 1) return null;
            foreach (string side in new[] { "LeftController", "RightController" })
            {
                var hand = QuestGame.Palm(QuestGame.Current, side);
                if (!hand) continue;
                if ((hand.position - yes.position).magnitude < Touch) return true;
                if ((hand.position - no.position).magnitude < Touch) return false;
            }
            return null;
        }

        // The wearer's own hand takes the item out and lets go of it, which the game always allows.
        public bool Release() => QuestGame.TakeOut(item);

        public void Close()
        {
            if (hasItem) picture.End();
            if (root) Object.Destroy(root);
        }
    }
}
