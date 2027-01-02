# [Meitou-Client] Harness

**Requires the Meitou client. This is not a vanilla Kenshi mod.**

An add-on for [Meitou Vehicle Framework](https://github.com/deseven/MeitouVehicleFramework) (VF): carts and wagons that animals
draw. It needs Meitou 0.53.0 or later and VF 0.5.0 or later. VF 0.6.0, the one Steam installs now, needs Meitou 0.60.0 or later
itself. Version 0.3.2 was checked by automated tests without the game window, with VF 0.6.0 on Meitou 0.60.0, 0.62.0,
0.63.0 and 0.64.0, and with VF 0.5.4 on Meitou 0.57.0: driving, passengers, packing up, saving, wrecks and what the
animal shops sell. Seat jobs were checked with VF 0.6.0 only. **Not yet tried in game.**

## About this project: AI made

All of the code in this repository was written by AI, and it's heavily vibe coded. Most of the ideas, design and
balancing are mine.

It's 100% open source. Anyone, human or otherwise, is free to use it, change it and build on it under the terms in
[LICENSE](LICENSE).

Two favors I'd ask, though they aren't conditions:

- **Credit me** with a link to this repository if you use my ideas.
- **Show me what you make.** Open an issue here with a link, so I can follow your progress.

If you can do what the AI and I are doing, but 10x better, please do. I'd love to see it.

## Install

**Before you begin:** you need Kenshi and [Meitou](https://github.com/VlcekM/MeitouClient) 0.60.0 or later, which Steam's Vehicle
Framework needs. If you already have a Vehicle Framework 0.5 in the `mods` folder of Kenshi, Meitou 0.53.0 or later is enough. Make a
copy of your save.

1. Subscribe to [Vehicle Framework](https://steamcommunity.com/sharedfiles/filedetails/?id=3851326722) in the Steam Workshop and
   wait until Steam has downloaded it.
2. Close the game and the Meitou launcher.
3. Open the [Releases page](../../releases) of this repository and download the newest `Meitou-Client-Harness-<version>.zip`. It is
   under **Assets**. Do not take "Source code" from that list: it is not the finished mod.
4. Open the ZIP and drag the folder `MeitouHarness` into the `mods` folder of Kenshi. To find that folder, right-click Kenshi
   in Steam and choose **Manage > Browse local files**.
5. Check that you now have the file `mods\MeitouHarness\MeitouHarness.mod`. If there is one more folder in between,
   move the inner folder up.
6. Start the Meitou launcher and open **Mods**. Make sure that **VehicleFramework** and **MeitouHarness** are ticked, and that
   VehicleFramework is higher in the list. The button **Arrange** sorts them for you.
7. Check that the row of MeitouHarness does not say "Will not load".
8. Press **Main menu**, or **Play** if there is no such button. Then load your save in the game. Do not press **Continue** this
   first time: an older launcher then starts the game without the new mod.

To see that everything runs, open `log.txt` in the Meitou version folder. To find that folder, open **Versions** in the launcher,
choose your version and press **Open folder**. The log has a line with `meitou-harness initialized`, and no line with
`seat guard off` or `drive gate off`.

On a server, the server and every player need this same download.

**If the game says that it did not load this mod, do not save.** A save that is loaded without the mod has no carts, wagons, kits or
harnesses, and no cargo that was on them; nothing is put on the ground. The save file itself is fine until you save over it. Find the
cause in the launcher's row for MeitouHarness, for example a missing Vehicle Framework, one older than 0.5.0, or one that needs a
newer Meitou than yours. Then load the save again.

**If Vehicle Framework has the wrong version:** look for a folder `VehicleFramework` in the `mods` folder of Kenshi. A copy there
replaces the one from the Workshop: remove it if you are on Meitou 0.60.0 or later. Do not go back to an older Vehicle Framework: saves
made with the newer one may not load.

### Update

1. Close the game and the Meitou launcher.
2. Delete the folder `MeitouHarness` in the `mods` folder.
3. Put the new folder in its place. The mod stays ticked.

[CHANGELOG.md](CHANGELOG.md) lists what changed in each version.

### Remove

Empty your carts and wagons first: without the mod they are gone, with everything on them, and so are kits and harnesses. Then
close the game and the launcher, and delete the folder `MeitouHarness` from the `mods` folder.

### Build it from source

You can also build the mod yourself: see [Build](#build). That makes the folder `out/MeitouHarness`. Use it in step 4 instead of
the folder from the ZIP. You still need Vehicle Framework from the Workshop.

## What it adds

| Thing | What it is |
|---|---|
| **Draft cart** | For one animal, a coachman and 20x20 storage. Comes as a **Draft cart kit** |
| **Draft wagon** | For one animal, a coachman, four passengers and two 24x24 storages. Comes as a **Draft wagon kit** |
| **Draft harness**, light / medium / heavy | A cart or wagon moves only with one fitted |

## Where to find them in the game

Traders sell all five items, and you can make them yourself.

### Buy them

| Trader | Towns |
|---|---|
| **General shops** that sell crops | Bark, Black Scratch, Brink, Farming Village, Heft, Heng, Stoat |
| **Animal trader** of the nomads | Settled Nomad Village |
| **Farm leaders** of the Holy Nation | The farms named Holy Farm |
| **Adventure shops** (books, maps, first aid kits) | Admag, Black Scratch, Farming Village, Flats Lagoon, Heft, Sho-Battai, Spring, Squin, World's End |

A shop draws its goods anew at each restock, so it does not always have every item. This is how often an item is there after a restock:

| Item | General shop | Animal trader | Farm leader | Adventure shop |
|---|---|---|---|---|
| Light draft harness | 85% | 95% | never | never |
| Medium draft harness | 85% | 95% | 60% | never |
| Heavy draft harness | 60% | 70% | 35% | never |
| Draft cart kit | 60% | 70% | 35% | never |
| Draft wagon kit | never | never | never | 50% |

The Cannibal Hunters at The Bastion sell the wagon kit too, but have it after only about 1 restock in 16.

- **Base prices:** 600, 1500 and 3500 for the light, medium and heavy harness, 4000 for the cart kit and 12000 for the wagon kit. The town
  and the trader can change that. Mods that change the game's price multipliers do not; where a mod makes the ingredients worth more than
  the base price, their worth is the price.
- **Restocks:** general shops and farm leaders restock every 12 hours of game time, adventure shops and the animal trader every 24, The
  Bastion every 48. A shop waits with its restock while one of your characters is inside.
- **In a save you already play,** a shop that is already stocked gets these goods at its next restock.
- **Your towns can differ.** The table lists the base game's towns at the start of a new game. Mods that change towns or shops can change
  it: with a list of about 800 mods, no farm leader sold these goods. A town whose owner has changed can have other shops too. Mods
  that add goods to the same shops make each item rarer.

The percentages are rounded. They were counted over 300 restocks of each shop by the game's own code, without the game window, on Meitou
0.57.0 and 0.63.0, with this mod, Vehicle Framework and the base game's data.

### Make them

You need a **Leather Armour Crafting Bench** and one of two researches:

- **Draft harnesses** needs the research Leather Armour Crafting, research level 2 and 3 Books.
- **Draft wagons** needs Draft harnesses, research level 3, 4 Books and 1 Ancient Science Book.

| Item | Ingredients | Research |
|---|---|---|
| Light draft harness | 1 Leather, 1 Fabrics | Draft harnesses |
| Medium draft harness | 2 Leather, 1 Iron Plates | Draft harnesses |
| Heavy draft harness | 4 Leather, 3 Iron Plates | Draft wagons |
| Draft cart kit | 4 Iron Plates, 6 Building Material | Draft harnesses |
| Draft wagon kit | 12 Iron Plates, 16 Building Material | Draft wagons |

## How to use them

- A character carrying a kit has **Assemble draft cart / wagon** on their menu. The kit is used up only if the vehicle appears.
- A new vehicle has **no harness**. Fit one in the vehicle window; then hitch an animal to the shafts (the game's ordinary boarding
  order; from further off it walks to the shaft point and is hitched when it gets there) and seat a person as coachman.
- **Four passengers** fit on the wagon's bed, besides the coachman. They sit on the deck: two in front under the canvas, two behind them.
  Board them with the game's ordinary boarding order, one or several at once, or pick a seat in the vehicle's Board menu. You can also
  put a body in a free seat.
- With VF 0.6.0, **Board** with Shift held gives the selected characters seats as permanent jobs. The animal gets the shafts (the one
  that is pulling, if you select several) and each person another seat, as far as the seats go. A person takes the seat they have as
  a job, else the one they sit in, else the next empty one. A seat that is somebody else's job stays theirs, also while they are away.
  Only the shafts go to the animal you select, even if they are another animal's job: that animal then loses the job.
- An animal is also hitched when the shafts are its job and it walks there for it, or when you call the crew back and it comes on that
  call. Only the cart or wagon named in its job counts. An animal that guards, follows or passes by is not hitched.
- **Let go** works whatever job an animal has. One with these shafts as its job walks back after a few seconds, because Vehicle
  Framework sends everyone back to a seat they hold as a job. To keep it out, remove the **Vehicle seat** job from its job list.
- An animal with a **Bodyguard** or **Staying close** job steps out of the shafts again by itself soon after you hitch it to a standing
  cart or wagon, and whenever a driven one stops. Remove both of those jobs from its job list first.
- When several board a wagon together, the animal gets the shafts and each person a seat. A person who still ends up in the wagon's
  shafts moves to a free place on the bed.
- Passengers stay aboard when the coachman or the animal falls (the wagon stops), and when they are knocked out themselves. One who dies
  is put out beside the wagon. The bed seats are open: passengers can be attacked and thrown out, like the coachman.
- A wagon's **combat AI is off**: it does not move by itself in a fight, and no passenger takes the reins. You can turn it back on from
  the wagon. A passenger then takes the bench and drives on when the coachman is down. Wagons from older saves are switched off too,
  unless you had already chosen a combat setting for them. The cart's combat AI is unchanged.
- **Pack up draft cart / wagon**, on the vehicle's own menu, turns it back into its kit. The vehicle must stand still and be whole, with no
  animal hitched, nobody in it, and nothing in its storage or held on the mouse out of it. If it cannot be packed up, a message says why.
  The first selected character who can do it and is near enough gets the kit and the fitted harness. What does not fit lies at their
  feet.
- Whoever assembles a kit or packs up a vehicle must be on their own feet: not in a bed, a cage or a vehicle, and not on a vehicle's deck.
- The vehicle does not move when no animal is in the shafts, or the animal is too narrow for the harness, too wide for the
  shafts, or of a kind that was never measured. This holds for player orders, column following and combat driving. The reason is
  posted once, and again only after it changes or the vehicle has been empty or able to move in between.

| Harness | Width it takes (units of 10 cm) | Typical animals | Power |
|---|---|---|---|
| Light | 4 to 22 | goats, and anything a heavier harness takes | 700 W |
| Medium | 8.5 to 22 | grown bonedogs, young bulls, and up | 1500 W |
| Heavy | 12 to 22 | grown Garru, bulls, land bats, beak things | 3000 W |

A big animal may wear a small harness. **Width** is that of the animal's body mesh times its age scale, so young animals are
narrower. The shafts are 21.3 apart; the limit of 22 lets in a full-grown pack Garru (21.4), whose widest point is above them.

**An animal keeps growing, so what fits today may not fit later.** The width is taken at the age the animal has now: a young one that
is narrow enough can grow too wide, and an old one is wider than a grown one. The vehicle then stops and says the animal is too big.

Width, then which harnesses take it (L light, M medium, H heavy, - none). Young is a teen (age 0.5), grown is age 1; values are
the base game's age scales, and the ranges cover the variants in the modded load order this was measured with (2026-12-24).
"Size" is the engine's pathfind footprint times the age scale, grown, base game then that load order; it is **not** what the
shafts go by.

| Animal | Size | Young width | Grown width |
|---|---|---|---|
| Goat | 4 / 4 | 4.4 L | 6.5 L |
| Bonedog | 8.5 / 4.3 | 6.3 L | 8.9 LM |
| Larger dogs (horse, mountain, pet) | 10-11 / 5-5.8 | 6.5-7.6 L | 10.5-12 LM |
| Bull | 7 / 5-5.5 | 9.2-9.9 LM | 12.7-14 LMH |
| Garru | 7 / 5-5.8 | 11.7-13.1 LM (13.1 also H) | 17.4-20 LMH |
| Land bat | 12.5 / 10 | 9.9 LM | 15.9 LMH |
| Beak thing | 16 / 12 | 11.5-12.4 LM (12.4 also H) | 17.7 LMH |
| Blood spider | 4.2 / 3 | 6.1 L | 8.2 L |
| Gorillo (plain) | 10.2 / 8.5 | 16.4 LMH | 25.3 - |
| Black, war and king gorillo | 13-30 / 9.5-25 | 20-52 (the 20s LMH) | 28-74 - |
| Skin spider | 14 / 10 | 16.4 LMH | 27.3 - |
| Security spider | 3-6 / 2.4-4.8 | 15.4 LMH (II) or 30.8 - | the same |
| Iron (robot worker) spider | 10 / 8 | 51.4 - | 51.4 - |
| Skimmer | 17.6 / 12.8 | 22.6 - | 36.2 - |
| Crimper | 13.5 / 10.5-12.3 | 43-46 - | 43-50 - |
| Leviathan | 60 / 48 | 125 - | 197 - |

Widths of every other animal race in that load order are in the source code, in `src/AnimalWidths.cs`. An animal whose mesh is not there (a mod added
later) is refused until it is measured. Only width is checked: long-bodied animals (raptors, horses, tyrants) have their tails
drawn through the swingletree and the vehicle. Whatever is wider than 22 waits for a wide-shaft variant.

While this mod is loaded, a character held by another mod (a Kenshi Ride rider, a Meitou Mounts cart passenger) cannot take a seat in
**any** VF vehicle until that mod lets them go. Without this, VF would overwrite the other mod's hold.

## Saving, damage and wrecks

- **Saving and loading** keeps the vehicle, who sits in it (passengers and the animal too), the fitted harness and the cargo. It does not
  keep the move order: a vehicle that was under way stands until it is ordered again.
- **A broken vehicle** (less than 30% of its health left) goes on losing health by itself, and is destroyed after about five minutes of
  game time unless it is repaired.
- **A destroyed vehicle** hurts nobody and knocks nobody out. Everyone in it gets off beside it, and its animal is let go. Somebody who was
  already knocked out lies beside the wreck. Only the crash itself, if there was a hard one, can hurt people and throw them from their
  seats, as in every VF vehicle. Part of the cargo lands on the ground round the wreck; the rest is gone (the heavier a thing, the less
  likely it survives, and nothing of 20 kg or more does). The harness stays in the wreck and cannot be taken out.

## Build

Copy `Local.props.example` to `Local.props` (gitignored) and set `MeitouGameDir` in it first.

```sh
git clone https://github.com/deseven/MeitouVehicleFramework upstream/VehicleFramework
git clone https://github.com/deseven/MeitouMadBeep upstream/MadBeep
tools/build-upstream.sh                              # VF v0.6.0 and Mad Beep v0.4.3 into upstream-build/
dotnet build MeitouHarness.csproj -c Release         # out/MeitouHarness/
dotnet test tests/MeitouHarness.Tests.csproj -c Release
tools/fixture/run.sh <empty work folder>             # headless; needs Meitou-Mounts built and its testdata (see the script for OLDSAVE)
```

The build installs nothing. `upstream-build/` is only what this mod compiles and is tested against.

`tools/build-upstream.sh` builds VF v0.6.0, against Meitou 0.60.0. One build of this mod serves VF 0.5 and 0.6.0: a DLL compiled
against either finds everything it calls in the other. The script checks that both clones hold the pinned commits before it deletes
anything. `VF_CLONE` and `MB_CLONE` name clones kept elsewhere, `VF_COMMIT` and `MB_COMMIT` other commits, and `MEITOU_GAME_DIR` other
Meitou assemblies.

`tools/fixture/run.sh` makes nine runs for each save: plain `mod-check`, a driving script, a save with a wagon under way that every later
run loads (then destroys), passengers and packing up, seat jobs and crew calls, which animals get hitched as they pass, edge cases (hitching from every side, people who cannot board, an item on the
mouse, a fight), carts and wagons wrecked standing and under way, and 200 restocks of every animal shop. `MEITOU_GAME_DIR` names the
Meitou version folder, `VF` another Vehicle Framework folder and `MOUNTS` the Meitou Mounts checkout. With `OLDSAVE` and `EXPECT` it also
loads a save made by version 0.2.0 (see the script). The fixture
compiles against VF 0.6.0 only; to run it with VF 0.5, name that folder as `VF` and the 0.6.0 folder as `VF_BUILD`. The seat job run
then fails, as VF 0.5 has no crew call; the hitching run leaves its crew call checks out there.

`meitou-tools mod-check` does **not** run a mod's data phase, so under it none of the items or researches exist. `tools/runner` is the
same check with the data phase run first (it calls the tool's own private steps by reflection, so an engine update may break it).

### Notes on Vehicle Framework versions

What changed in each version of the mod is in [CHANGELOG.md](CHANGELOG.md). These are the details behind it.

- **VF 0.6.0:** the patched methods and the properties read have the same signatures as in 0.5. Two things changed for the
  mod's own rules: **Board** with Shift held gives every selected character a seat as a job, and a crew can be called back to its seats.
  Version 0.3.2 deals those jobs itself and hitches an animal that either brings to its own shafts. It reads which shafts those are
  from the animal's job list, where the framework names a seat `vehicle-seat:<vehicle>:<seat>`. Speeds were not measured again.
- **VF 0.5:** the mod's code did not change. `VehicleEngines.Step` has a third parameter (`bool night`), which the drive gate's patch
  does not bind; `VehicleRiders.CanSit`, `Vehicle.Definition` and `Vehicle.Riders` are unchanged. Speeds, power, masses, prices,
  research and shops stayed the same. VF stops a vehicle's "engine" when its driver gets out, and a start takes 1 s from the moment a
  driver sits down: an order given right after he sat moved the cart 1.03 s later (0.27 s on VF 0.4.3).
- **VF 0.5.1:** VF's direct control (steering with the right button held) is reworked, and no VF setting restores the old behaviour. The
  drive still gives nothing backwards above 30 units/s, but the speed now follows how far away the point is: with the point 9 m
  behind, a cart backs at about 24.5 units/s where it did 26.7, and it keeps backing until the point is 12 m behind it, not 10 m,
  before it turns round. At full power (the point 10 m or more away) VF no longer brakes: a backing cart peaked at 35 units/s in the
  test run, against 29.8 before. Forwards, at full power, VF no longer slows for a turn, for turning round, for a slope or for the
  point; that was not measured for the cart or the wagon.
- **VF 0.4.3:** the patched methods and the properties read have the same signatures as in 0.3.2. VF 0.4 seats an animal by its own
  riding clip (only one whose race data has a `vehicle ride` animation, which a mod must add), but not on a seat that walks, so a
  harnessed animal in the shafts still walks.

## In-game checklist

Spawn test items with the dev console's `give "<name>"` or the debug menu's item picker (category "Meitou Harness").

- [ ] The kits and harnesses appear in the [shops listed above](#where-to-find-them-in-the-game).
- [ ] Both researches appear; after them the bench offers the items.
- [ ] Assemble a cart and a wagon next to each other: neither tips or jumps.
- [ ] The meshes are drawn, textured, with wheels on the ground and turning. Look at the cart's shafts against its bed.
- [ ] Fit a harness, hitch a Garru (boarding order), seat a coachman: it drives. Turn, brake, climb a slope.
- [ ] The animal's walk in the shafts looks right. Try a bull, and a land bat with the heavy harness. Check the widest (a grown pack Garru, a beak thing) against the shafts.
- [ ] Empty shafts, a goat with the heavy harness, and an iron spider: it stays, with one message.
- [ ] Pick up a kit while the game is paused: the **Assemble** row appears only after time runs for a moment. This is a known
      limitation, not a fault.
- [ ] Knock the animal out under way: the vehicle stops.
- [ ] Save and load with a hitched animal and a loaded storage: all is still there, and the vehicle stands until ordered again.
- [ ] With VF 0.6.0, Shift and **Board** on a wagon with people and the animal selected: the animal ends up in the shafts, nobody swaps
      back and forth. Get everyone out, then call the crew back.
- [ ] Right-click the cart with a Kenshi Ride rider, then with a Meitou Mounts passenger selected: neither boards, both keep their seat.
- [ ] Destroy a vehicle with people in it and others close by: no one is hurt or falls over. Look at the explosion it shows.
- [ ] With a bodyguard job on the coachman, hitch the animal, then **Let go**: it stays out, also when he gets out and walks past the
      shafts, and **Pack up** works.
- [ ] Send an animal to the shafts from in front and from the side, among walls or rocks: it ends up hitched.
- [ ] Board a wagon with five people and the animal selected: four sit on the bed. Look at them from the front, the back and
      above: nobody floats, sinks or pokes through the canvas, also a Shek, a Hive person and a skeleton.
- [ ] Look at the coachman's feet against the front board.
- [ ] Right-click an empty, unhitched cart and wagon: **Pack up** gives the kit and the harness.

## Layout

| Path | What |
|---|---|
| `src/` | The mod |
| `meshes/` | Original meshes and material script (vanilla textures), built by `tools/blender/` |
| `data/MeitouHarness.mod` | Header only, so the game lists the mod; the records are made in `src/HarnessData.cs` |
| `tests/` | Unit tests for the rules and definitions |
| `tools/fixture/`, `tools/runner/` | Headless checks |
| `tools/spike/`, `docs/spike.md` | Phase 0 evidence |
| `upstream/`, `upstream-build/` | Upstream clones and builds (gitignored) |

## Licence

Copyright (C) 2026-2027 mightybush3

AGPL-3.0 (`LICENSE`), because this project links VF. If you pass the mod on, its source must go with it.

## Attribution

- Meitou Vehicle Framework and Mad Beep, Copyright (C) 2026 Ivan Novohatski (https://d7.wtf/), AGPL-3.0. Used unmodified, built from
  source. VF's own third-party notices are in its `mod/THIRD_PARTY_NOTICES.md`.
- [Meitou Client](https://github.com/VlcekM/MeitouClient) (the engine) by VlcekM, GPL-3.0.
