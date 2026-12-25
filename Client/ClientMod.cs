using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PetModATT.Client
{
    public sealed class ClientMod : MelonMod
    {
        private sealed class Orb
        {
            public ScriptableObject Action;
            public IntPtr Pointer;
            public GameObject Icon;
            public Type Type;
            public Action<object> Run;
            public Func<bool> Active;
            public bool Alive => Action && Icon;
        }

        private static readonly Pet[] Pets = new Pet[PetKind.All.Length];
        private static readonly Material[] Coats = new Material[PetKind.All.Length];
        private static readonly string[] Extras = { "bone", "pets", "tricks", "sit", "spin", "flip", "dance", "special", "show", "send", "ride", "size", "guard", "yes", "no", "fuse", "play", "fly", "battle", "home", "wild", "challenge", "boss", "race", "look", "color", "egg", "level" };
        private static readonly Dictionary<string, Orb> Orbs = new();
        private static readonly Dictionary<string, Material> ExtraCoats = new();
        private static readonly Dictionary<string, Task<(PetData, PetPicture)>> Files = new();
        private static readonly Pointer pointer = new();
        private static readonly Flight flight = new();
        private static bool nestingFailed, menuWarning, sizeWarning, pointerWarning, houseWarning;
        private static Type template, nesting;
        private static Pet current;
        private static int lastPet;
        private static float nextBuild;

        public override void OnInitializeMelon()
        {
            try
            {
                foreach (var kind in PetKind.All)
                {
                    Load(kind.File, kind.File + ".pet", kind.File + ".tex");
                    Load(kind.File + "-icon", kind.File + "-icon.pet", null);
                    Load(kind.File + "-glow", kind.File + "-glow.pet", null);
                }
                Outfit.Preload();
                House.Preload();
                Pet.GlowSkin = kind => Files[PetKind.All[kind].File + "-glow"].GetAwaiter().GetResult().Item1;
                Pet.CoatOf = CoatOf;
                Pet.Prepare = (kind, color) => Rare.Prepare(kind, color, Files[PetKind.All[kind].File].GetAwaiter().GetResult().Item2);
                Arena.Make = Homes.Make = MakePet;
                Egg.Statue = (kind, color) =>
                {
                    var statue = PetBody.Icon("Pet statue", Files[PetKind.All[kind].File + "-icon"].GetAwaiter().GetResult().Item1, CoatOf(kind, color));
                    statue.transform.GetChild(0).localScale = Vector3.one * .3f;
                    return statue;
                };
                Egg.Hatched = Hatched;
                Memory.Open(System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "PetModATT"));
                Pointer.On = Memory.Setting("pointer", "off") == "on";
                lastPet = Math.Clamp(int.TryParse(Memory.Setting("last pet", "0"), out int before) ? before : 0, 0, PetKind.All.Length - 1);
                foreach (string name in Extras) Load(name + "-icon", name + "-icon.pet", name + "-icon.tex");
                PetSound.Begin();
                var menu = QuestGame.MenuType("QuickAccessMenuController");
                template = QuestGame.MenuType("MuteNonFriendsQuickAccessAction");
                nesting = QuestGame.MenuType("NestingMenuAction");
                // Install the handlers before exposing clones of the native action.
                Hook(template, "Run", nameof(RunOrb));
                Hook(template, "get_IsActive", nameof(OrbActive));
                Hook(menu, "InitializeControllerExtension", nameof(AddBone), true);
                Hook(menu, "Activate", nameof(AddBone));
                try { Hook(nesting, "MarkSelected", nameof(Spread), true); }
                catch (Exception error) { LoggerInstance.Warning("Orbs keep the game's own spacing: " + error.Message); }
                try
                {
                    Hook(QuestGame.MenuType("QuickAccessMenuBubble"), "UpdateContent", nameof(FitIcon), true);
                }
                catch (Exception error)
                {
                    LoggerInstance.Warning("Using the compact default icon size: " + error.Message);
                }
                Share.MakeOrb = name => PetBody.Icon(name, Files[name + "-icon"].GetAwaiter().GetResult().Item1, ExtraCoat(name));
                try { Share.Install(HarmonyInstance, MakePet); }
                catch (Exception error) { LoggerInstance.Warning("Friends will not see your pets: " + error.GetBaseException().Message); }
                LoggerInstance.Msg($"Pet Mod ATT {Info.Version} | Quest Y-menu hooks installed.");
            }
            catch (Exception error)
            {
                LoggerInstance.Error("Quest menu setup failed: " + error);
            }
        }

        private static void Load(string key, string shape, string picture) =>
            Files[key] = Task.Run(() => (PetData.Load(shape), picture == null ? null : PetPicture.Load(picture)));

        private void Hook(Type type, string name, string handler, bool after = false)
        {
            var original = AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.FullName, name);
            var patch = new HarmonyMethod(typeof(ClientMod), handler);
            if (after) HarmonyInstance.Patch(original, postfix: patch);
            else HarmonyInstance.Patch(original, prefix: patch);
        }

        // IL2CPP can return different managed wrappers for the same native action.
        private static IntPtr Native(object obj) => (IntPtr)QuestGame.Read(obj, "Pointer");
        private static Orb Find(object action)
        {
            var pointer = Native(action);
            foreach (var orb in Orbs.Values)
                if (orb.Pointer == pointer) return orb;
            return null;
        }

        // Also recognises orbs left by another copy of this mod.
        private static bool IsOurs(object action) => Find(action) != null ||
            (QuestGame.Read(action, "name") as string)?.StartsWith("PetModATT", StringComparison.Ordinal) == true;

        private static ScriptableObject[] Loaded(Type type)
        {
            var all = typeof(Resources).GetMethods().Single(m => m.Name == "FindObjectsOfTypeAll" &&
                m.IsGenericMethodDefinition && m.GetParameters().Length == 0);
            var results = (IEnumerable)all.MakeGenericMethod(type).Invoke(null, null);
            return results.Cast<ScriptableObject>().Where(x => x).ToArray();
        }

        private static Orb MakeOrb(string key, Type type, Func<ScriptableObject> source, string title, Material coat, out object action, string icon = null)
        {
            var asset = source();
            asset.name = "PetModATT." + title;
            asset.hideFlags = HideFlags.DontUnloadUnusedAsset;
            var orb = new Orb { Action = asset, Pointer = Native(asset), Type = type };
            orb.Icon = PetBody.Icon(key + "-icon", Files[(icon ?? key) + "-icon"].GetAwaiter().GetResult().Item1, coat);
            // Use the native action wrapper, even if Unity returned a base proxy.
            action = Wrap(orb);
            QuestGame.Property(action, "displayName").SetValue(action, title);
            QuestGame.Property(action, "prefab").SetValue(action, orb.Icon);
            return Orbs[key] = orb;
        }

        private static Material ExtraCoat(string key)
        {
            if (!ExtraCoats.TryGetValue(key, out var coat) || !coat)
                ExtraCoats[key] = coat = PetBody.Coat(Files[key + "-icon"].GetAwaiter().GetResult().Item2);
            return coat;
        }

        private static ScriptableObject NewNest()
        {
            try
            {
                var source = Loaded(nesting).FirstOrDefault(x => !x.name.StartsWith("PetModATT"));
                if (source) return Object.Instantiate(source);
            }
            catch (Exception error)
            {
                MelonLogger.Warning("Pet Mod ATT | Creating the bone menu directly: " + error.GetBaseException().Message);
            }
            var create = typeof(ScriptableObject).GetMethods().Single(m => m.Name == "CreateInstance" &&
                m.IsGenericMethodDefinition && m.GetParameters().Length == 0);
            var made = create.MakeGenericMethod(nesting).Invoke(null, null) as ScriptableObject;
            return made ? made : throw new InvalidOperationException("The game did not create a nested menu.");
        }

        private static object NewArray(Type type, params object[] actions)
        {
            var array = Activator.CreateInstance(type, (long)actions.Length);
            var item = type.GetProperty("Item");
            for (int i = 0; i < actions.Length; i++) item.SetValue(array, actions[i], new object[] { i });
            return array;
        }

        private static object Wrap(Orb orb) => Activator.CreateInstance(orb.Type, orb.Pointer);

        private static Material CoatOf(int kind)
        {
            if (!Coats[kind]) Coats[kind] = PetBody.Coat(Files[PetKind.All[kind].File].GetAwaiter().GetResult().Item2);
            return Coats[kind];
        }

        // The normal picture, or a rare one.
        private static Material CoatOf(int kind, int color) => color <= 0 ? CoatOf(kind) : Rare.Coat(kind, color, Files[PetKind.All[kind].File].GetAwaiter().GetResult().Item2);

        private static Pet MakePet(int kind) => new(PetKind.All[kind], Files[PetKind.All[kind].File].GetAwaiter().GetResult().Item1, CoatOf(kind),
            PetKind.All[kind].File == "dragon" ? Files["dragon-glow"].GetAwaiter().GetResult().Item1 : null);

        private static Pet Ready(int kind)
        {
            if (Pets[kind] == null || !Pets[kind].Exists) Pets[kind] = MakePet(kind);
            Pets[kind].Changed = Share.Tell;
            return Pets[kind];
        }

        // Builds one pet at a time in quiet moments, so nothing stutters later.
        private static void BuildAhead()
        {
            if (Orbs.Count == 0 || Time.time < nextBuild) return;
            nextBuild = Time.time + .7f;
            for (int i = 0; i < Pets.Length; i++)
            {
                if (Pets[i] != null && Pets[i].Exists) continue;
                Ready(i);
                return;
            }
            nextBuild = float.MaxValue;
        }

        // Builds the orbs while the world loads, so opening the wheel stays light.
        private static void Prepare(object controller)
        {
            for (int i = 0; i < Coats.Length; i++) CoatOf(i);
            if (Orbs.Count > 0 && Orbs.Values.All(orb => orb.Alive)) return;
            Orbs.Clear();

            var source = Loaded(template).FirstOrDefault(x => !x.name.StartsWith("PetModATT"))
                ?? throw new InvalidOperationException("Wrist action template not loaded yet.");
            Orb Button(string key, string title, Material coat, Action<object> run, Func<bool> active = null, string icon = null)
            {
                var orb = MakeOrb(key, template, () => Object.Instantiate(source), title, coat, out _, icon);
                orb.Run = run;
                orb.Active = active;
                return orb;
            }
            var pets = new List<Orb>();
            for (int i = 0; i < Pets.Length; i++)
            {
                int index = i;
                pets.Add(Button(PetKind.All[i].File, PetKind.All[i].Name, Coats[i], _ => Select(index), () => current != null && current == Pets[index]));
            }
            var fusions = new List<Orb>();
            for (int i = 0; i < Pets.Length; i++)
            {
                int index = i;
                fusions.Add(Button("fuse " + PetKind.All[i].File, "Fuse " + PetKind.All[i].Name, Coats[i], _ => Mine().Fuse(index), () => current != null && current.Fused == index, PetKind.All[i].File));
            }
            var tricks = new List<Orb>
            {
                Button("sit", "Sit", ExtraCoat("sit"), _ => Trick(PetAnimator.Sit)),
                Button("spin", "Spin", ExtraCoat("spin"), _ => Trick(PetAnimator.Spin)),
                Button("flip", "Backflip", ExtraCoat("flip"), _ => Trick(PetAnimator.Flip)),
                Button("dance", "Dance", ExtraCoat("dance"), _ => Trick(PetAnimator.Dance)),
                Button("special", "Special Move", ExtraCoat("special"), _ => Trick(Pet.Special)),
                Button("show", "Show Off", ExtraCoat("show"), _ => Trick(Pet.ShowOff))
            };
            var fight = new List<Orb>
            {
                Button("wild", "Wild Battle", ExtraCoat("wild"), _ => WildBattle(), () => Arena.Busy(current)),
                Button("challenge", "Challenge Player", ExtraCoat("challenge"), _ => Aim(Pointer.Aim.Challenge), () => Pointer.Choosing == Pointer.Aim.Challenge || Arena.Asking),
                Button("boss", "Giant Boss", ExtraCoat("boss"), _ => CallGiant(), () => Arena.GiantHere),
                Button("race", "Pet Race", ExtraCoat("race"), _ => Aim(Pointer.Aim.Race), () => Pointer.Choosing == Pointer.Aim.Race || Arena.Racing > 0)
            };
            var play = new List<Orb>
            {
                Button("fly", "Fly", ExtraCoat("fly"), _ => ToggleFlight(), () => flight.Active),
                Button("home", "Pet House", ExtraCoat("home"), _ => Homes.Toggle(), () => Homes.Placed),
                Button("ride", "Shoulder Ride", ExtraCoat("ride"), _ => Mine().Ride(), () => current != null && current.Riding),
                Button("guard", "Guard Here", ExtraCoat("guard"), _ => ToggleGuard(), () => current != null && current.Guarding),
                Button("send", "Pointer On/Off", ExtraCoat("send"), _ => TogglePointer(), () => Pointer.On)
            };
            var look = new List<Orb>
            {
                Button("size", "Change Size", ExtraCoat("size"), _ => Mine().NextSize()),
                Button("color", "Change Color", ExtraCoat("color"), _ => Mine().NextColor(), () => current != null && current.Color > 0),
                Button("egg", "Egg", ExtraCoat("egg"), _ => Egg.Toggle(), () => Egg.Have && Egg.Out),
                Button("level", "Level", ExtraCoat("level"), _ => Trick(Pet.ShowOff))
            };
            if (nestingFailed) return;
            try
            {
                var groups = new List<Orb>
                {
                    Nest("pets", "Choose Pet", pets, controller),
                    Nest("fuse", "Fuse", fusions, controller),
                    Nest("tricks", "Tricks", tricks, controller),
                    Nest("battle", "Fight", fight, controller),
                    Nest("play", "Play", play, controller),
                    Nest("look", "My Pet", look, controller)
                };
                Nest("bone", "Pets", groups, controller);
            }
            catch (Exception error)
            {
                // Still offer everything if the headset build cannot nest menus.
                nestingFailed = true;
                foreach (string group in new[] { "pets", "fuse", "tricks", "battle", "play", "look", "bone" }) Orbs.Remove(group);
                MelonLogger.Warning("Pet Mod ATT | Showing pets directly on the wheel: " + error.GetBaseException());
            }
        }

        // The game has just opened one of the groups. Give the orbs room.
        private static void Spread(object __instance, object __0)
        {
            var orb = Find(__instance);
            if (orb == null || __0 == null) return;
            Wheel.Opened(__instance, __0, Orbs.TryGetValue("bone", out var bone) && bone == orb);
        }

        private static Orb Nest(string key, string title, List<Orb> inside, object controller)
        {
            var orb = MakeOrb(key, nesting, NewNest, title, ExtraCoat(key), out var nest);
            var children = QuestGame.Property(nest, "nestedActions");
            children.SetValue(nest, NewArray(children.PropertyType, inside.Select(Wrap).ToArray()));
            QuestGame.Property(nest, "bubbleDefinition").SetValue(nest,
                QuestGame.Read(QuestGame.Read(controller, "Settings"), "MenuPrefabDefinition")
                ?? throw new InvalidOperationException("The wheel has no bubble definition."));
            return orb;
        }

        private static void AddBone(object __instance)
        {
            try
            {
                var menus = QuestGame.Property(__instance, "quickAccessMenus");
                var actions = menus.GetValue(__instance);
                if (actions == null) return;
                var item = actions.GetType().GetProperty("Item");
                int count = (int)QuestGame.Read(actions, "Length");
                var present = Enumerable.Range(0, count).Select(i => item.GetValue(actions, new object[] { i })).ToArray();
                // Another mod can add its orb after ours, so look at every position. Exactly one bone may stay.
                var ours = present.Where(x => x != null && IsOurs(x)).ToArray();
                int expected = nestingFailed ? Orbs.Count : 1;
                if (ours.Length > 0 && Orbs.Count > 0) ShowTitles();
                if (ours.Length == expected && Orbs.Count > 0 && Orbs.Values.All(orb => orb.Alive) && ours.All(x => Find(x) != null)) return;

                var owner = QuestGame.Read(QuestGame.Read(__instance, "Controller"), "PlayerController");
                if (owner == null || !(bool)QuestGame.Read(owner, "IsLocalPlayer")) return;
                Prepare(__instance);
                ShowTitles();
                var player = QuestGame.Read(owner, "NetworkPlayer");
                if (player == null) return;

                var added = nestingFailed ? Orbs.Values.Select(Wrap).ToArray() : new[] { Wrap(Orbs["bone"]) };
                foreach (var action in added)
                    action.GetType().GetMethod("InitializeForPlayer").Invoke(action, new object[] { player, false });
                var all = present.Where(x => x != null && !IsOurs(x)).Concat(added).ToArray();
                menus.SetValue(__instance, NewArray(menus.PropertyType, all));
                MelonLogger.Msg($"Pet Mod ATT | {(nestingFailed ? "Pet orbs" : "Bone")} on the Y wheel. Removed {ours.Length} old.");
            }
            catch (Exception error)
            {
                if (!menuWarning) MelonLogger.Warning("Pet orbs unavailable, retrying on wheel open: " + error);
                menuWarning = true;
            }
        }

        // UpdateContent resets the icon scale to 0.4. Fit it inside the orb after that reset.
        private static void FitIcon(object __instance, object __0)
        {
            try
            {
                if (__0 == null || Find(__0) == null) return;
                var orb = QuestGame.Read(__instance, "bubbleRenderer") as Renderer;
                var copy = QuestGame.Read(__instance, "activePrefab") as GameObject;
                if (!orb || !copy || copy.transform.childCount == 0) return;
                var diameter = orb.bounds.size;
                var scale = copy.transform.lossyScale;
                float orbDiameter = Mathf.Min(diameter.x, Mathf.Min(diameter.y, diameter.z));
                float parentScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
                if (orbDiameter < .00001f || parentScale < .00001f) return;
                // Icons are one unit across.
                copy.transform.GetChild(0).localScale = Vector3.one * (.6f * orbDiameter / parentScale);
            }
            catch (Exception error)
            {
                if (!sizeWarning) MelonLogger.Warning("Using compact icons: " + error.Message);
                sizeWarning = true;
            }
        }

        private static bool OrbActive(object __instance, ref bool __result)
        {
            var orb = Find(__instance);
            if (orb == null) return true;
            __result = orb.Active != null && orb.Active();
            return false;
        }

        private static bool RunOrb(object __instance, object __0)
        {
            var orb = Find(__instance);
            if (orb == null) return true;
            try
            {
                if (QuestGame.Current && QuestGame.Head(QuestGame.Current)) orb.Run?.Invoke(__0);
            }
            catch (Exception error)
            {
                Dismiss();
                MelonLogger.Error("Pet selection failed: " + error);
            }
            return false;
        }

        // Choosing the pet that is already out calls it home, or puts it away if it is home.
        private static void Select(int index)
        {
            if (current != null && current == Pets[index])
            {
                if (current.Busy) current.ComeBack();
                else Dismiss();
                return;
            }
            Summon(index);
        }

        private static void Summon(int index)
        {
            current?.Hide();
            current = null;
            lastPet = index;
            Memory.Set("last pet", index.ToString());
            var pet = Ready(index);
            current = pet;
            pet.Show(QuestGame.Current);
            MelonLogger.Msg($"Pet Mod ATT | {PetKind.All[index].Name} summoned.");
        }

        // Tricks and the other orbs call the latest pet if none is out.
        private static Pet Mine()
        {
            if (current == null) Summon(lastPet);
            return current;
        }

        private static void Trick(int clip) => Mine().DoTrick(clip);

        // Climb on, or land and climb off. Only pets that fly and stand on four legs can carry someone.
        private static void ToggleFlight()
        {
            if (flight.Active)
            {
                flight.Land();
                return;
            }
            if (!Mine().CanCarry) Summon(Pets.Length - 1);
            if (Arena.Busy(current)) return;
            if (!flight.Begin(QuestGame.Current)) return;
            current.Mount(true);
            MelonLogger.Msg("Pet Mod ATT | Flying. Look where you want to go and push the thumbstick.");
        }

        private static void Fly()
        {
            if (!flight.Active) return;
            try
            {
                // The pet went away or is needed elsewhere: come down gently without it.
                if (current == null || !current.Mounted) flight.Land();
                if (!flight.Tick(Mathf.Min(Time.deltaTime, .05f))) current?.Mount(false);
            }
            catch (Exception error)
            {
                flight.End();
                MelonLogger.Warning("Pet Mod ATT | Flight ended: " + error.GetBaseException().Message);
                current?.Mount(false);
            }
        }

        // Fights and races need both feet on the ground.
        private static bool Grounded()
        {
            if (!flight.Active) return true;
            flight.Land();
            return false;
        }

        private static void WildBattle()
        {
            Pointer.Choose(Pointer.Aim.None);
            if (Grounded()) Arena.Spar(Mine());
        }

        private static void CallGiant()
        {
            Pointer.Choose(Pointer.Aim.None);
            if (Grounded()) Arena.CallGiant(Mine());
        }

        // Shows red or gold orbs out of the finger. The next click decides.
        private static void Aim(Pointer.Aim what)
        {
            if (!Grounded() || Arena.Stop(Mine()) || Arena.Asking) return;
            if (Pointer.Choosing == what)
            {
                Pointer.Choose(Pointer.Aim.None);
                Sign.Hide();
                return;
            }
            Pointer.Choose(what);
            Sign.Tell(what == Pointer.Aim.Challenge ? Sign.Text.PointPlayer : Sign.Text.PointFinish, 6);
        }

        private static void Hatched(int kind, int color)
        {
            if (current == null || current.Kind != kind || color <= 0) return;
            Memory.Of(PetKind.All[kind].File)[Rare.Key(color)] = 1;
            Memory.Of(PetKind.All[kind].File)["color"] = color;
            current.Wear(color);
            Share.Tell(current.Note(false));
        }

        private static void ToggleGuard()
        {
            var pet = Mine();
            if (pet.Guarding) pet.ComeBack();
            else pet.Guard();
        }

        private static void Title(string key, string title)
        {
            if (!Orbs.TryGetValue(key, out var orb) || !orb.Alive) return;
            var action = Wrap(orb);
            QuestGame.Property(action, "displayName").SetValue(action, title);
        }

        // The wheel shows how good the friendship is.
        private static void ShowTitles()
        {
            int kind = current != null ? current.Kind : lastPet;
            var memory = Memory.Of(PetKind.All[kind].File);
            // Titles longer than 24 letters are cut off by the game.
            Title("level", memory.Missing > 0 ? $"Lv {memory.Level}, {memory.Missing} more to go" : $"Lv {memory.Level}, the highest");
            int next = Rare.Next(PetKind.All[kind].File, current != null ? current.Color : (int)memory["color"]);
            bool any = false;
            for (int i = 1; i < Rare.Count; i++) any |= Rare.Has(PetKind.All[kind].File, i);
            Title("color", any ? "Color: " + Rare.Names[next] : "Hatch eggs for colors");
            Title("egg", Egg.Title);
            for (int i = 0; i < Pets.Length; i++)
                if (Orbs.TryGetValue(PetKind.All[i].File, out var orb) && orb.Alive)
                {
                    var action = Wrap(orb);
                    QuestGame.Property(action, "displayName").SetValue(action, $"{PetKind.All[i].Name}  Lv {Memory.Of(PetKind.All[i].File).Level}");
                }
            // The fusion orbs say what would come out. The pet's own orb makes it one pet again.
            int body = current != null ? current.Kind : lastPet;
            for (int i = 0; i < Pets.Length; i++)
                if (Orbs.TryGetValue("fuse " + PetKind.All[i].File, out var orb) && orb.Alive)
                {
                    var action = Wrap(orb);
                    QuestGame.Property(action, "displayName").SetValue(action, i == body ? "Un-fuse" : Fusion.Name(body, i));
                }
        }

        private static void TogglePointer()
        {
            Pointer.On = !Pointer.On;
            Memory.Set("pointer", Pointer.On ? "on" : "off");
            if (Pointer.On) Mine();
            MelonLogger.Msg("Pet Mod ATT | Pointer " + (Pointer.On ? "on." : "off."));
        }

        private static void Point()
        {
            try
            {
                pointer.Paused = current != null && current.IsOffering;
                var goal = pointer.Tick(QuestGame.Current, current != null);
                if (current == null) return;
                if (pointer.Grip != null && current.Take(pointer.Grip)) return;
                if (goal is { } target)
                {
                    var aim = Pointer.Choosing;
                    if (aim == Pointer.Aim.Challenge)
                    {
                        // Missed? Then the red orbs stay for another try.
                        if (!target.Player) return;
                        Pointer.Choose(Pointer.Aim.None);
                        Arena.Challenge(current, target.Player);
                        return;
                    }
                    if (aim == Pointer.Aim.Race)
                    {
                        if (Arena.StartRace(current, target.Point)) Pointer.Choose(Pointer.Aim.None);
                        return;
                    }
                    if (Arena.Busy(current)) return;
                    if (target.Player) current.Visit(target.Player);
                    else if (target.Wearer) current.Ask(target.Item, target.Wearer);
                    else if (target.Item) current.Fetch(target.Item);
                    else current.Go(target.Point);
                    MelonLogger.Msg("Pet Mod ATT | Pet sent to " + (target.Player ? "follow a player." : target.Wearer ? "ask for an item." : target.Item ? "fetch an item." : "a place."));
                }
            }
            catch (Exception error)
            {
                // A pointer problem must not stop the pet itself.
                if (!pointerWarning) MelonLogger.Warning("Pet Mod ATT | Pointer problem: " + error.GetBaseException());
                pointerWarning = true;
            }
        }

        public override void OnLateUpdate()
        {
            PetSound.Poll();
            Memory.Tick(Time.time);
            Footprints.Tick();
            Wheel.Tick();
            try { BuildAhead(); }
            catch (Exception error)
            {
                nextBuild = float.MaxValue;
                MelonLogger.Warning("Pet Mod ATT | Pets will be built when chosen: " + error.GetBaseException().Message);
            }
            Fly();
            Point();
            Share.Tick(current);
            try { Homes.Tick(current); }
            catch (Exception error)
            {
                if (!houseWarning) MelonLogger.Warning("Pet Mod ATT | Pet house problem: " + error.GetBaseException().Message);
                houseWarning = true;
            }
            Egg.Favourite = current != null ? current.Kind : lastPet;
            Arena.Tick(current);
            Egg.Tick();
            Sparks.Tick();
            Sign.Tick();
            if (current == null) return;
            try
            {
                if (!current.Tick()) Dismiss();
            }
            catch (Exception error)
            {
                Dismiss();
                MelonLogger.Error("Pet update stopped: " + error);
            }
        }

        private static void Dismiss()
        {
            if (current != null) Share.Tell(current.Note(true));
            current?.Hide();
            current = null;
        }

        public override void OnApplicationQuit() => Memory.Save(true);

        public override void OnDeinitializeMelon()
        {
            flight.End();
            Arena.Release();
            Homes.Release();
            Egg.Release();
            Sign.Release();
            Sparks.Clear();
            Dismiss();
            foreach (var pet in Pets) pet?.Destroy();
            Memory.Save(true);
            Share.Release();
            pointer.Destroy();
            foreach (var orb in Orbs.Values)
            {
                if (orb.Action) Object.Destroy(orb.Action);
                if (orb.Icon) Object.Destroy(orb.Icon);
            }
            PetSound.Release();
            PetBody.Release();
        }
    }
}
