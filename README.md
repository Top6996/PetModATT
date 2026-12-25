# Pet Mod ATT

Pets for **A Township Tale** on Meta Quest, made for the **Modding Tavern** client.
They follow you, fetch things, talk, fight, race, hatch from eggs in rare colors, wear outfits and let you fly on their back.

### [⬇ Download Pet Mod ATT 2.2](https://github.com/Top6996/PetModATT/raw/main/Download/PetModATT.Client.v2.2.dll)

![Fused pets](docs/fusions.jpg)

## Install

1. Download [`PetModATT.Client.v2.2.dll`](https://github.com/Top6996/PetModATT/raw/main/Download/PetModATT.Client.v2.2.dll).
2. Put it in the `Mods` folder of your Modding Tavern client.
3. Delete any older `PetModATT` DLL from that folder. Keep only one.
4. Start the game, open the **Y wheel** and pick the **bone**.

Nothing goes on the server. To see each other's pets, you and your friends all need version 2.2.

## The pets

| Pet | What it's like |
| --- | --- |
| Cat | Fluffy, purrs and meows |
| Kitsune | Nine-tailed fox with blue flames |
| Bunny Boy | Cheerful, in a big hoodie |
| Donald Trump | Talks with real clips from White House videos |
| The Grump | Masked hero who complains about everything |
| Galaxy Dragon | Flies beside you, with moving stars in its skin |

## The wheel

| Orb | What it does |
| --- | --- |
| **Choose Pet** | Calls a pet. Pick the same one again to send it away. |
| **Fuse** | Mixes your pet with a second one, 30 mixes in all. Pick **Un-fuse** to split them. |
| **Tricks** | Sit, Spin, Backflip, Dance, Special Move, Show Off |
| **Fight → Challenge Player** | Point the red orbs at a friend and click. Their pet fights yours if they say yes. |
| **Fight → Wild Battle** | Fights a random pet |
| **Fight → Giant Boss** | Up to four pets against one giant. Friends nearby are asked to help. |
| **Fight → Pet Race** | Click a spot 4 to 25 meters away and race a friend's pet or a wild one there |
| **Play → Fly** | Ride the dragon. Look where you want to go and push the thumbstick. Press again to land. |
| **Play → Shoulder Ride** | The pet sits on your shoulder. |
| **Play → Pet House** | Places a home for your pets. Each server remembers its own spot. |
| **Play → Guard Here** | The pet watches a spot and warns you when someone comes. |
| **Play → Pointer On/Off** | Point with your right index finger to send the pet, fetch an item or follow a player. |
| **My Pet** | Change its size and color, see your egg, and how far the next level is |

![Each pet fights in its own way](docs/fights.jpg)

## Levels, eggs and rare colors

Every pet has its own friendship level from 1 to 10. Higher levels glow, sparkle and get a bigger entrance.

| What you do | Points |
| --- | --- |
| Beat a giant boss | 10 |
| Win a battle | 6 |
| Win a race | 4 |
| Lose a battle or race | 3 |
| It fetches something for you | 2 |
| Pet it | 1.5 |
| High five or fist bump | 1 |
| Have it do a trick | 0.4 |
| Keep it out with you | 0.35 a minute |

Fights, races and new levels also earn mystery eggs. Carry one around or hold it to keep it warm until it hatches. There are 24 rare colors to find: gold, shadow, crystal and sunset for every pet.

![Gold, shadow, crystal and sunset](docs/colors.jpg)

![Flying and the pet house](docs/play.jpg)

Hold your hand up high and still for a **high five**, or hold out a closed fist for a **fist bump** (with the pointer off).

Also try petting it, waving at it, or crouching and looking at it to call it over.
Pets remember you: the more time you spend together, the higher their friendship level.

## Good to know

- Version 2.2 is new and has only been tested on a computer, not on a headset yet.
- Some servers may pull you back while flying or not allow it. Ask the server owner if you're not sure.
- Battles never touch real health or items, and you can walk through the house.
- A pet can only take something another player wears after that player says yes.
- The mod keeps its memory in one file on your headset: `UserData/PetModATT/memory.txt`.

## What's in here

| Folder | Contents |
| --- | --- |
| `Download` | The finished mod, ready to install |
| `Client` | The mod itself (C#), with all models, pictures and sounds in `Client/Assets` |
| `Tools` | Scripts that made the models, animations, icons and sounds (Blender 5.3 and Python) |
| `Tests` | Logic tests, plus a simulated play-through in Unity 2022.2 |
| `Server` | An empty placeholder. You don't need it. |

## Build it yourself

You need the .NET 8 SDK or newer, the PC version of A Township Tale and MelonLoader 0.6.5.
The game's own files are not included here.

```
dotnet build Client/PetModATT.Client.csproj -c Release -p:GameDir="C:\path\to\A Township Tale" -p:MelonLoaderDir="C:\path\to\MelonLoader\net6"
```

The DLL ends up in `Client/bin/Release/net8.0`. To run the logic tests:

```
cd Tests
dotnet run -c Release
```

The Kitsune's original Blender file is not included, so `Tools/kitsune.py` can't be run from this copy. The finished model is in `Client/Assets`.

## Credits

- **Bunny Boy's voice:** [Cici Fyre](https://cicifyre.itch.io/free-voice-clips-pack-bright-female), a real voice actor (CC0)
- **Donald Trump's voice:** official White House videos, public domain. A joke, not endorsed by anyone.
- **The Grump's voice:** computer-made with [Chatterbox](https://github.com/resemble-ai/chatterbox)
- Built with help from Claude Code

This is a fan project. It is not made or endorsed by Alta, the makers of A Township Tale.
