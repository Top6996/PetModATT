using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PetModATT.Client
{
    // Bind the headset's generated game wrappers. Their array types differ from Mono arrays.
    internal static class QuestGame
    {
        private static readonly Assembly Game = Assembly.Load("Il2CppRoot.Township");
        private static readonly Type Player = Game.GetType("Il2Cpp.PlayerController", true);
        private static readonly Type PickupType = Game.GetType("Il2Cpp.Pickup", true);
        private static readonly Type ButtonType = Game.GetType("Il2Cpp.ControllerActionType", true);
        private static readonly Type DockType = Game.GetType("Il2CppAlta.Inventory.PickupDock", true);
        private static MethodInfo pickupInParent, dockInParent, bodyOfPlayer;
        private static readonly PropertyInfo CurrentPlayer = Player.GetProperty("Current");
        private static readonly Dictionary<(Type, string), PropertyInfo> Properties = new();

        public static Type MenuType(string name) =>
            Game.GetType("Il2CppAlta.QuickAccessActions." + name, true);

        public static Type GameType(string name) => Game.GetType("Il2Cpp." + name, true);

        public static PropertyInfo Property(object instance, string name)
        {
            var key = (instance.GetType(), name);
            if (!Properties.TryGetValue(key, out var result))
            {
                result = key.Item1.GetProperty(name) ?? throw new MissingMemberException(key.Item1.FullName, name);
                Properties.Add(key, result);
            }
            return result;
        }

        public static object Read(object instance, string name) =>
            instance == null ? null : Property(instance, name).GetValue(instance);

        public static Component Current => CurrentPlayer.GetValue(null) as Component;
        public static Transform Head(Component player) => Read(player, "Head") as Transform;
        public static Vector3 Feet(Component player) => (Vector3)Read(player, "PlayerFeetPosition");
        public static Transform Palm(Component player, string side)
        {
            var hand = Read(player, side) as Component;
            if (!hand) return null;
            var point = Read(Read(hand, "Interactor"), "InteractionPoint") as Transform;
            return point ? point : hand.transform;
        }

        public static IEnumerable<Component> Players()
        {
            // A managed UnityEngine.Object[] and an Il2CppReferenceArray have different signatures.
            var find = typeof(Object).GetMethods().Single(m => m.Name == "FindObjectsOfType" &&
                m.IsGenericMethodDefinition && m.GetParameters().Length == 0);
            var players = (IEnumerable)find.MakeGenericMethod(Player).Invoke(null, null);
            foreach (Component player in players)
                if (player && !(bool)Read(player, "IsLocalPlayer")) yield return player;
        }

        public static bool IsPlayer(Component body) => body && Player.IsInstanceOfType(body);

        public static Component Hand(Component player, string side) => Read(player, side) as Component;
        public static object Interactor(Component hand) => Read(hand, "Interactor");

        // The game's own button object, for example "Interact" or "GrabAssist".
        public static object Button(Component hand, string name)
        {
            var actions = Read(hand, "ActionsManager");
            return Property(actions, "Item").GetValue(actions, new[] { Enum.Parse(ButtonType, name) });
        }

        public static bool Pressed(object button) => button != null && (bool)Read(button, "State");

        public static Transform Child(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = Child(root.GetChild(i), name);
                if (found) return found;
            }
            return null;
        }

        private static MethodInfo Finder(string method, Type type) => typeof(Component).GetMethods().Single(m => m.Name == method &&
            m.IsGenericMethodDefinition && m.GetParameters().Length == 0).MakeGenericMethod(type);

        // The item that owns this part, or the item stored in the slot that owns it.
        public static Component Pickup(Transform part)
        {
            pickupInParent ??= Finder("GetComponentInParent", PickupType);
            dockInParent ??= Finder("GetComponentInParent", DockType);
            var dock = dockInParent.Invoke(part, null) as Component;
            var pickup = pickupInParent.Invoke(part, null) as Component;
            // A slot can sit inside a larger item, such as a bag. The closer one wins.
            if (dock && (!pickup || dock.transform.IsChildOf(pickup.transform)) && Read(dock, "DockedPickup") is Component stored && stored) return stored;
            return pickup;
        }

        private static readonly List<Component> near = new();
        private static float nextNear;

        // Other players, looked up at most every two seconds because searching the scene is slow.
        public static List<Component> Near()
        {
            if (Time.time >= nextNear || Time.time < nextNear - 3)
            {
                nextNear = Time.time + 2;
                near.Clear();
                near.AddRange(Players());
            }
            return near;
        }

        // The other player who wears this item, if any.
        public static Component Wearer(Component pickup)
        {
            if (!pickup || !pickup.gameObject.activeInHierarchy || (bool)Read(pickup, "IsInteractedWith")) return null;
            var slot = Slot(pickup);
            if (!slot || !(bool)Read(slot, "IsOwnedByPlayer")) return null;
            var player = Read(slot, "PlayerController") as Component;
            return player && player != Current ? player : null;
        }

        public static bool IsMineAndStored(Component pickup)
        {
            if (!pickup) return false;
            var slot = Slot(pickup);
            return slot && (bool)Read(slot, "IsOwnedByPlayer") && Read(slot, "PlayerController") as Component == Current;
        }

        // Takes a stored item into an empty hand of this player and lets it go at once.
        public static bool TakeOut(Component pickup)
        {
            foreach (string side in new[] { "RightController", "LeftController" })
            {
                var hand = Interactor(Hand(Current, side));
                if (hand == null || IsHolding(hand) || !Grab(hand, pickup)) continue;
                releasing = hand;
                releaseAt = Time.time + .35f;
                return true;
            }
            return false;
        }

        private static readonly Type CreatureType = Game.GetType("Il2CppAlta.Intelligence.Agent");
        private static readonly PropertyInfo NightFlag = Game.GetType("Il2Cpp.GameTimeManager")?.GetProperty("IsNight");
        private static readonly HashSet<string> Failed = new();

        // Extra knowledge is a bonus. If the game does not offer it, pets simply know less.
        private static T Try<T>(string what, Func<T> ask, T otherwise)
        {
            if (Failed.Contains(what)) return otherwise;
            try { return ask(); }
            catch (Exception error)
            {
                Failed.Add(what);
                MelonLoader.MelonLogger.Warning($"Pet Mod ATT | Pets cannot sense {what}: " + error.GetBaseException().Message);
                return otherwise;
            }
        }

        // 1 is healthy, 0 is down.
        public static float Health(Component player) => Try("health", () =>
        {
            var health = Read(player, "Health");
            float most = (float)Read(health, "MaxHealth");
            return most > 0 ? Mathf.Clamp01((float)Read(health, "Health") / most) : 1;
        }, 1);

        public static bool IsNight => Try("night", () => NightFlag != null && (bool)NightFlag.GetValue(null), false);

        public static IEnumerable<Component> Creatures() => Try("creatures", () =>
        {
            if (CreatureType == null) return Array.Empty<Component>();
            var find = typeof(Object).GetMethods().Single(m => m.Name == "FindObjectsOfType" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0);
            return ((IEnumerable)find.MakeGenericMethod(CreatureType).Invoke(null, null)).Cast<Component>().ToArray();
        }, Array.Empty<Component>());

        // What the player holds, by name. Null for empty hands.
        public static string HeldName(Component player) => Try("held items", () =>
        {
            foreach (string side in new[] { "RightController", "LeftController" })
            {
                var hand = Interactor(Hand(player, side));
                if (hand != null && IsHolding(hand) && Read(hand, "InteractingWith") is Component held && held) return Senses.Tidy(held.gameObject.name);
            }
            return null;
        }, null);

        private static readonly Dictionary<string, (Vector3 At, float When)> HandPlaces = new();

        // The faster hand, in metres per second relative to the head.
        public static float HandSpeed(Component player)
        {
            float best = 0;
            var head = Head(player);
            foreach (string side in new[] { "RightController", "LeftController" })
            {
                var palm = Palm(player, side);
                if (!palm) continue;
                var at = palm.position - head.position;
                if (HandPlaces.TryGetValue(side, out var old) && Time.time > old.When) best = Mathf.Max(best, (at - old.At).magnitude / (Time.time - old.When));
                HandPlaces[side] = (at, Time.time);
            }
            return best;
        }

        private static MethodInfo followBody, asGrounded;

        // The local player as the game's most detailed type, which knows about walking.
        private static object Walker(Component player) => Read(Activator.CreateInstance(Game.GetType("Il2CppAlta.Character.PlayerCharacter", true), (IntPtr)Read(player, "Pointer")), "SmoothLocomotion");

        public static bool CanFly(Component player)
        {
            try { return Read(Walker(player), "CharacterController") is CharacterController; }
            catch (Exception error)
            {
                MelonLoader.MelonLogger.Warning("Pet Mod ATT | Riding is not possible here: " + error.GetBaseException().Message);
                return false;
            }
        }

        public static void HoldWalking(Component player, bool hold)
        {
            foreach (string side in new[] { "RightController", "LeftController" })
            {
                var hand = Hand(player, side);
                if (hand) Property(hand, "IsLocomotingBlocked").SetValue(hand, hold);
            }
            Walker(player).GetType().GetMethod("TreatAsGrounded").Invoke(Walker(player), null);
        }

        // Both thumbsticks work. The one pushed further counts.
        public static Vector2 Stick(Component player)
        {
            var best = Vector2.zero;
            foreach (string side in new[] { "RightController", "LeftController" })
            {
                var hand = Hand(player, side);
                if (!hand) continue;
                var push = (Vector2)Read(Read(Read(hand, "PlayerInput"), "RawInput"), "SmoothLocomotion");
                if (push.sqrMagnitude > best.sqrMagnitude) best = push;
            }
            return best;
        }

        // Moves the body the way the game does it: collide first, then let the player follow. No falling meanwhile.
        public static void MoveBody(Component player, Vector3 step)
        {
            var walker = Walker(player);
            Property(walker, "velocity").SetValue(walker, Vector3.zero);
            ((CharacterController)Read(walker, "CharacterController")).Move(step);
            followBody ??= walker.GetType().GetMethods().Single(m => m.Name == "RepositionCharacter" && m.GetParameters().Length == 0);
            asGrounded ??= walker.GetType().GetMethod("TreatAsGrounded");
            followBody.Invoke(walker, null);
            asGrounded.Invoke(walker, null);
        }

        // Tells servers apart, so each one can have its own pet house.
        public static string ServerId => Try("the server", () =>
        {
            var info = Game.GetType("Il2CppAlta.Networking.JoinedServerInfo", true).GetProperty("Current").GetValue(null);
            return info == null ? "0" : Convert.ToString(Read(info, "Identifier"), System.Globalization.CultureInfo.InvariantCulture).Replace('\t', ' ').Replace('\n', ' ');
        }, "0");

        private static MethodInfo buzz;

        // A short tremble in the hands, with the strength the player chose in the game's settings.
        public static void Buzz(float strength, float seconds, string only = null) => Try("vibration", () =>
        {
            foreach (string side in new[] { "RightController", "LeftController" })
            {
                if (only != null && only != side) continue;
                var hand = Hand(Current, side);
                if (!hand) continue;
                buzz ??= hand.GetType().GetMethods().Single(m => m.Name == "TriggerHaptic" && m.GetParameters().Length == 3 && m.GetParameters()[0].ParameterType == typeof(float));
                buzz.Invoke(hand, new object[] { Mathf.Clamp01(strength), Mathf.Clamp(seconds, .02f, .5f), 80f });
            }
            return true;
        }, false);

        private static readonly Type WaterType = Game.GetType("Il2CppStylizedWaterShader.StylizedWater");
        private static readonly List<Bounds> Lakes = new();
        private static float lakesAt;

        // How deep a place is under water, or zero. Lakes and rivers are flat objects with the game's water look.
        public static float Water(Vector3 place) => Try("water", () =>
        {
            if (WaterType == null) return 0;
            if (Time.time >= lakesAt)
            {
                lakesAt = Time.time + 20;
                Lakes.Clear();
                var find = typeof(Object).GetMethods().Single(m => m.Name == "FindObjectsOfType" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0);
                foreach (var one in ((IEnumerable)find.MakeGenericMethod(WaterType).Invoke(null, null)).Cast<Component>())
                {
                    var skin = one ? one.GetComponent<Renderer>() : null;
                    if (skin && skin.bounds.size.y < 3) Lakes.Add(skin.bounds);
                }
            }
            foreach (var lake in Lakes)
            {
                if (place.x < lake.min.x || place.x > lake.max.x || place.z < lake.min.z || place.z > lake.max.z) continue;
                float deep = lake.max.y - place.y;
                // Further down is a cave below the lake, not its bed.
                if (deep is > 0 and < 2.5f) return deep;
            }
            return 0;
        }, 0f);

        private static object releasing;
        private static float releaseAt;

        public static void FinishTakingOut()
        {
            if (releasing == null || Time.time < releaseAt) return;
            var hand = releasing;
            releasing = null;
            hand.GetType().GetMethods().Single(m => m.Name == "StopInteract" && m.GetParameters().Length == 2).Invoke(hand, new object[] { false, false });
        }

        // Items can have several materials. Copy all of them.
        public static void CopyMaterials(Renderer from, Renderer to)
        {
            var property = Property(from, "sharedMaterials");
            Property(to, "sharedMaterials").SetValue(to, property.GetValue(from));
        }

        public static Component Slot(Component pickup) => Read(pickup, "Dock") as Component;

        // Free to fetch: not held by anyone. Any slot is fine, except what another player is wearing. The game blocks that too.
        public static bool IsFree(Component pickup)
        {
            if (!pickup || !pickup.gameObject.activeInHierarchy || (bool)Read(pickup, "IsInteractedWith")) return false;
            var slot = Slot(pickup);
            if (slot) return !(bool)Read(slot, "IsOwnedByPlayer") || Read(slot, "PlayerController") as Component == Current;
            // Loose items only: parts of a building or machine stay where they are.
            var entity = Read(pickup, "Entity") as Component;
            return (bool)Read(pickup, "IsInteractable") && Read(pickup, "Item") != null && entity && Read(entity, "PrefabRoot") as Component == entity;
        }

        // The stored item closest to a place, for showing what a friend's pet fetches.
        public static Component PickupNear(Vector3 point, float range, Func<Component, bool> fits = null)
        {
            var find = typeof(Object).GetMethods().Single(m => m.Name == "FindObjectsOfType" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0);
            Component best = null;
            range *= range;
            foreach (Component pickup in (IEnumerable)find.MakeGenericMethod(PickupType).Invoke(null, null))
            {
                float far = pickup ? (pickup.transform.position - point).sqrMagnitude : float.MaxValue;
                if (far >= range || fits != null && !fits(pickup)) continue;
                range = far;
                best = pickup;
            }
            return best;
        }

        public static long Id(Component player) => Convert.ToInt64(Read(Read(player, "Entity"), "Identifier"));

        // Sends a short text with the player's own body message, then puts the body back exactly as it was.
        public static bool SendBodyText(string text)
        {
            var player = Current;
            if (!player) return false;
            var type = GameType("CharacterIKController");
            bodyOfPlayer ??= Finder("GetComponentInChildren", type);
            var body = bodyOfPlayer.Invoke(player, null);
            // Not while dead, travelling or adjusting the body.
            if (body == null || !(bool)Read(body, "IsIKControlActive")) return false;
            var targets = new[] { Read(Read(body, "leftHandTarget"), "HandTarget") as Transform, Read(Read(body, "rightHandTarget"), "HandTarget") as Transform, Read(body, "headTarget") as Transform };
            var parents = Array.ConvertAll(targets, x => x.parent);
            var places = Array.ConvertAll(targets, x => x.localPosition);
            var turns = Array.ConvertAll(targets, x => x.localRotation);
            object Settings(string message)
            {
                var settings = Activator.CreateInstance(GameType("IKControllSettings"));
                Property(settings, "IsNetworked").SetValue(settings, true);
                Property(settings, "OutOfBodyMessage").SetValue(settings, message);
                Property(settings, "IsMovingExtensions").SetValue(settings, false);
                Property(settings, "IsDisablingIKCompletely").SetValue(settings, false);
                Property(settings, "IsShowingGhostHands").SetValue(settings, false);
                return settings;
            }
            type.GetMethods().Single(m => m.Name == "DisableIKControl" && m.GetParameters().Length == 1).Invoke(body, new[] { Settings(text) });
            try { type.GetMethod("EnableIKControl").Invoke(body, new[] { Settings("") }); }
            finally
            {
                for (int i = 0; i < targets.Length; i++)
                {
                    targets[i].SetParent(parents[i], false);
                    targets[i].localPosition = places[i];
                    targets[i].localRotation = turns[i];
                }
            }
            return true;
        }

        public static bool IsHolding(object interactor) => (bool)Read(interactor, "IsInteracting");

        // The game's normal grab. The server hears about it exactly like any other grab.
        public static bool Grab(object interactor, Component pickup)
        {
            // Stored items leave through their slot, so the game applies that slot's own rules.
            var slot = Slot(pickup);
            if (slot) pickup = slot;
            var method = interactor.GetType().GetMethods().Single(m => m.Name == "StartInteract" && m.GetParameters().Length == 4);
            return method.Invoke(interactor, new object[] { pickup, false, false, false }) != null;
        }

        public static void CallWithArray(object target, string name, Array values)
        {
            foreach (var method in target.GetType().GetMethods())
            {
                var parameters = method.GetParameters();
                if (method.Name != name || method.IsGenericMethod || parameters.Length != 1) continue;
                var type = parameters[0].ParameterType;
                var ctor = type.IsInstanceOfType(values) ? null : type.GetConstructor(new[] { values.GetType() });
                if (ctor == null && !type.IsInstanceOfType(values)) continue;
                method.Invoke(target, new[] { ctor == null ? values : ctor.Invoke(new object[] { values }) });
                return;
            }
            throw new MissingMethodException(target.GetType().FullName, name);
        }

        public static IEnumerable<Component> Everyone()
        {
            if (Current) yield return Current;
            foreach (var player in Players()) yield return player;
        }

        // Unity's managed API takes T[], whereas Quest wrappers use their own array types built from T[].
        public static void SetArray(object target, string name, Array values)
        {
            var property = target.GetType().GetProperty(name) ?? throw new MissingMemberException(target.GetType().FullName, name);
            if (property.PropertyType.IsInstanceOfType(values))
            {
                property.SetValue(target, values);
                return;
            }
            var ctor = property.PropertyType.GetConstructor(new[] { values.GetType() }) ??
                throw new MissingMethodException(property.PropertyType.FullName, ".ctor(" + values.GetType().Name + ")");
            property.SetValue(target, ctor.Invoke(new object[] { values }));
        }
    }
}
