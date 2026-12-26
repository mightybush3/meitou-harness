# Meitou Harness

A local add-on for [Meitou Vehicle Framework](https://github.com/deseven/MeitouVehicleFramework) (VF): carts and wagons that animals draw.
Companion track to Meitou Mounts, which never references VF. Built and checked headlessly against Meitou 0.49.1 and VF 0.4.3; **not yet
tried in game**.

## What it adds

| Thing | How you get it |
|---|---|
| **Draft cart** (one animal, coachman, 20x20 storage) | "Draft cart kit": Animal stuff and bull stuff shops, or craft it |
| **Draft wagon** (one animal, coachman, two 24x24 storages) | "Draft wagon kit": adventure shops, or craft it |
| **Draft harness**, light / medium / heavy | Animal shops (light, medium), bull shops (medium, heavy), or craft it |

- Base prices: harnesses 600 / 1500 / 3500, cart kit 4000, wagon kit 12000. These design values are the final shop base price,
  whatever the game's CONSTANTS price multipliers (town and trader factors still apply); where the ingredients are worth more, their
  worth is the price.
- Crafting is at the vanilla **Leather Armour Crafting Bench**, after the research **Draft harnesses** (level 2; light and medium
  harness, cart kit) and **Draft wagons** (level 3; heavy harness, wagon kit).
- A character carrying a kit has **Assemble draft cart / wagon** on their menu. The kit is used up only if the vehicle appears.
- A new vehicle has **no harness**. Fit one in the vehicle window; then hitch an animal to the shafts (the game's ordinary boarding
  order) and seat a person as coachman.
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

Width, then which harnesses take it (L light, M medium, H heavy, - none). Young is a teen (age 0.5), grown is age 1; values are
the base game's age scales, and the ranges cover the variants in the load order measured (`data/mods.cfg` in your Kenshi folder,
2026-12-24). "Size" is the engine's pathfind footprint times the age scale, grown, base game then that load order; it is **not**
what the shafts go by.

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

Widths of every other animal race in that load order are in `src/AnimalWidths.cs`. An animal whose mesh is not there (a mod added
later) is refused until it is measured. Only width is checked: long-bodied animals (raptors, horses, tyrants) have their tails
drawn through the swingletree and the vehicle. Whatever is wider than 22 waits for a wide-shaft variant.

While this mod is loaded, a character held by another mod (a Kenshi Ride rider, a Meitou Mounts cart passenger) cannot take a seat in
**any** VF vehicle until that mod lets them go. Without this, VF would overwrite the other mod's hold.

## Build

Copy `Local.props.example` to `Local.props` (gitignored) and set `MeitouGameDir` in it first.

```sh
git clone https://github.com/deseven/MeitouVehicleFramework upstream/VehicleFramework
git clone https://github.com/deseven/MeitouMadBeep upstream/MadBeep
tools/build-upstream.sh                              # VF and Mad Beep v0.4.3 into upstream-build/
dotnet build MeitouHarness.csproj -c Release         # out/MeitouHarness/
dotnet test tests/MeitouHarness.Tests.csproj -c Release
tools/fixture/run.sh <empty work folder>             # headless; needs Meitou-Mounts built and its testdata
```

`meitou-tools mod-check` does **not** run a mod's data phase, so under it none of the items or researches exist. `tools/runner` is the
same check with the data phase run first (it calls the tool's own private steps by reflection, so an engine update may break it).

## Install

Nothing is installed by the build. The mods folder below is the `mods/` folder in your Kenshi folder, where local mods live.

**Before you start:** close the game and back up your saves, `continue-mods.cfg` in the Meitou install folder (the load order Meitou reads) and `data/mods.cfg`. A save that holds VF content should not be expected
to load after going back to an older VF.

VF and Mad Beep come from the Workshop (0.4.3, for Meitou 0.47.x). `upstream-build/` is only what this mod compiles and is tested
against; it is not installed.

1. Remove any local `VehicleFramework` or `MadBeep` folder from the mods folder. A local folder with the same name replaces the
   Workshop copy, so an old local build would hide the Workshop update.
2. Delete the old `MeitouHarness` folder from the mods folder if there is one, then copy `out/MeitouHarness` there.
3. In the Meitou launcher's mod list, enable **VehicleFramework** and, below it, **MeitouHarness**.
4. Start the game and check the log for `meitou-harness initialized`, for no `seat guard off` or `drive gate off`, and that the line `VehicleFramework: loaded from …` names the Workshop folder, not a local `VehicleFramework` (the engine logs no VF version).

To undo, remove the `MeitouHarness` folder.

### Version history

- **0.2.0:** retargeted to Meitou 0.47.1 and VF 0.4.3. VF's patched methods (`VehicleEngines.Step`, `VehicleRiders.CanSit`) and the
  properties read (`Vehicle.Definition`, `Vehicle.Riders`) have the same signatures. VF 0.4 seats an animal by its own riding clip (only one whose race data has a `vehicle ride` animation, which a mod must add),
  but not on a seat that walks, so a harnessed animal in the shafts still walks.
- **0.1.0:** first release, for Meitou 0.46.2 and a local VF 0.3.2 build.

## In-game checklist

Spawn test items with the dev console's `give "<name>"` or the debug menu's item picker (category "Meitou Harness").

- [ ] The kits and harnesses appear in the shops listed above.
- [ ] Both researches appear; after them the bench offers the items.
- [ ] Assemble a cart and a wagon next to each other: neither tips or jumps.
- [ ] The meshes are drawn, textured, with wheels on the ground and turning. Look at the cart's shafts against its bed.
- [ ] Fit a harness, hitch a Garru (boarding order), seat a coachman: it drives. Turn, brake, climb a slope.
- [ ] The animal's walk in the shafts looks right. Try a bull, and a land bat with the heavy harness. Check the widest (a grown pack Garru, a beak thing) against the shafts.
- [ ] Empty shafts, a goat with the heavy harness, and an iron spider: it stays, with one message.
- [ ] Pick up a kit while the game is paused: the **Assemble** row appears only after time runs for a moment. This is a known
      limitation, not a fault.
- [ ] Knock the animal out under way: the vehicle stops.
- [ ] Save and load with a hitched animal and a loaded storage.
- [ ] Right-click the cart with a Kenshi Ride rider, then with a Meitou Mounts passenger selected: neither boards, both keep their seat.
- [ ] Destroy a vehicle: no one is hurt by it.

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

AGPL-3.0 (`LICENSE`), because this project links VF. It is for local use; if it is ever distributed, its source must go with it.

## Attribution

- Meitou Vehicle Framework and Mad Beep, Copyright (C) 2026 Ivan Novohatski (https://d7.wtf/), AGPL-3.0. Used unmodified, built from
  source. VF's own third-party notices are in its `mod/THIRD_PARTY_NOTICES.md`.
- Meitou Client (the engine) by VlcekM, GPL-3.0.
