# Phase 0 spike: harness engine (route B)

Date 2026-12-24. Engine: Meitou 0.46.2. All runs headless on copies of `Meitou-Mounts/testdata/save-ride`.

## 0. Summary

- **VF commit `c2fabd5` (the chosen pin) does not build against 0.46.2.** 18 compile errors. It does build against
  Meitou.References 0.47.1 (0 warnings, 0 errors), so it needs the newer engine although its manifest says `>=0.40.0`.
- **Used instead: `0bbc611`** (2026-12-22 18:39), still VF 0.3.2 by manifest, the newest commit that builds on 0.46.2. It has
  components, `Walks` and `Animals` seats, and `SeatBodyOrder`. It is unmodified.
- **Mad Beep: `1119df9`**, the last 0.4.1 commit. Its current `main` (`9630465`) is 0.4.2 and needs VF `>=0.4.0` and game `>=0.47.0`.
- **Route B works.** A vehicle with a shaft seat and a `Required` harness slot (engine, no `Burn`) moves with the harness fitted,
  refuses without it, and a small stateless gate stops it when the shaft is empty.

Upstream references below are `VF:<path>:<line>` at **`0bbc611`**, under `upstream-build/src/VehicleFramework/`
(`upstream/VehicleFramework` itself stays checked out at `c2fabd5`). `V/` is `src/VehicleFramework/Vehicles/`.

## 1. Build

`tools/build-upstream.sh` exports each pinned commit and builds it against
`meitou.references/0.46.2/assemblies/net11.0/ref`. Both: 0 warnings, 0 errors.

`c2fabd5` on 0.46.2 fails on APIs the 0.46.2 references lack: `IMeitouCanvas.FitText/MeasureText/Image/ImageButton`, `MeitouClick`,
`MeitouUiApi.IsHudDockShown`, the HUD callback signature (`Display/VehicleHud.cs`, `Display/VehicleToolbar.cs`) and
`GroundMaps.ClearsFeatures` (`V/FoliageCollision.cs:268`). Re-check with `VF_COMMIT=c2fabd5 tools/build-upstream.sh`.
The five commits before it (`fc8d00f` .. `8f3f261`) each give 17 errors.

What `0bbc611` lacks compared with `c2fabd5`: vehicle toolbar, HUD and per-vehicle settings; debug window and cheats; chain rope and
collision shape fixes; click-versus-held move orders, including the **`StopVehicle` command** (use `VehicleSystem.DriveTo(id, null)`).

The spike mod's source also compiles unchanged against VF `c2fabd5` + Meitou.References 0.47.1, so a later engine update is not a
rewrite for the calls used here (compile check only).

## 2. mod-check, plain mod set

Kenshi Ride + VF 0.3.2 (`0bbc611`) + Mad Beep 0.4.1 + Meitou Mounts, 2000 ticks:

```
mod       KenshiRidingMeitou: loaded from 3857112386 (KenshiRidingMeitou)
mod       VehicleFramework: loaded from VehicleFramework (VehicleFramework)
mod       MadBeep: loaded from MadBeep (MadBeep)
mod       meitou-mounts: loaded from MeitouMounts (MeitouMounts)
ok        one thread, twice: every tick agrees
ok        1 against 4 threads: every tick agrees
PASS      2000 ticks agree run to run and across thread counts
```

VF logged no degraded-feature line. (Workshop VF 0.2.1 logs two on 0.46.2.)

## 3. Route B mechanics

`tools/spike/`: a test wagon (four wheels, coachman seat, a `Walks` + `Animals` shaft seat, a `Required` `harness` slot whose stock
component is `ComponentDefinition` `Watts = 1500, Burn = 0`; base power `VehiclePower.Engine(0)`), a script that orders it about, and
the gate:

```csharp
if (vehicles.View(world, id) is { Goal: not null } view && view.Riders[ShaftSeat].IsNone)
    vehicles.DriveTo(id, null);
```

The coachman is a squad member; the Garru is spawned fresh into the squad. Drive orders are ordinary `MoveOrder`s to the coachman.
Log (the same in all three worlds of the run, which then PASSes 2000 ticks for determinism):

```
spawned wagon 1: operable=True watts=1500 topSpeed=60 burn=0
PASS P1 control: fitted, shaft empty, no gate: moved 281.4, speed 50.5, watts=1500
PASS P2 gate: fitted, shaft empty: moved 0.0, goal none
listener Boarded vehicle 1 seat 1
PASS P3 gate: fitted, Garru in the shaft: moved 86.1, speed 36.0
Garru: in shaft seat=True, passive=True, horizontal gap to seat point 1.2
INFO ordered exit, 39 ticks after the order while driving: shaft=still taken, speed 41.3
listener Left vehicle 1 seat 1
PASS P4 gate: puller lost mid-drive (measured from 70 ticks later): moved 0.2, speed 0.0
PASS P5 no component, Garru in the shaft, no gate: moved 0.0, operable=False, missing=[harness], watts=0
PASS P6 gate: component reinstalled, Garru in the shaft: moved 247.6, speed 51.8
```

Findings:

1. **VF alone does not require a puller** (P1). The gate is needed.
2. **VF alone refuses a missing harness** (P5): `Operable` is false (`V/VehicleDefinition.cs:2663`, `:2855`) and a player `MoveOrder`
   posts "... can't move without: Harness" (`V/VehicleOrders.cs:268-272`; the message itself was not captured in the log).
3. **The harness is an ordinary item.** `RemoveComponent` put it into the coachman's inventory and `InstallComponent` took it back
   (P5, P6), with the ITEM record made by `VehicleComponents.AddRecords` (`V/VehicleComponents.cs:33`).
4. **The animal is passive** and adds no power (`V/VehicleRiders.cs:147`, `V/VehicleSystem.cs:1399-1411`). Power comes only from the
   component, so it does not scale with the animal.
5. **An ordered exit waits until the vehicle stops** (`V/VehicleExits.cs:87-88`). The player cannot order the puller out at speed.
   P4 uses `VehicleSystem.Unseat` to stand in for a knock-down, which empties a walking seat (`V/VehicleRiders.cs:153`; not run).
6. **The gate drops the order.** When an animal boards later the wagon does not resume. It is also silent: the add-on should post a
   message.
7. **The add-on's gate must check who is in the shaft.** The seat also takes a person (`V/VehicleRiders.cs:142`), so test
   `VehicleRiders.Animal(cold)` (`:137`), and the species if tiers differ.

Gate limits: it runs in `Inputs`, after VF has taken the player's orders and before its step, so player orders never move the wagon
(P2: 0.0). VF's own column following and combat AI set routes during the step (`V/VehicleColumns.cs:1307`,
`V/VehicleCombat.cs:835`); those could move an empty wagon for one tick at a time. Not exercised.

## 4. Public API read

| Need | Member | Where | Exercised |
|---|---|---|---|
| Get VF | `context.Dependency<VehicleFrameworkMod>(VehicleFrameworkMod.Id)` | `VF:USING_FRAMEWORK.md` | yes |
| Register | `AddVehicle`, `AddComponent`, `AddListener` | `VehicleFrameworkMod.cs:177,191,105` | yes |
| Item records | `VehicleComponents.AddRecords` from `IModDataPhase.EditData` | `V/VehicleComponents.cs:33` | yes |
| Definition types | `VehicleDefinition`, `SlotDefinition.Required`, `ComponentDefinition.Burn`, `SeatDefinition.Walks/Animals` | `V/VehicleDefinition.cs:1365,1388,1131,1228,833,878,897` | yes |
| Spawn, seat | `VehicleSystem.Spawn`, `Seat`, `Unseat`, `DriveTo`, `View`; `Remove` | `V/VehicleSystem.cs:380,532,561,590,1966,485` | yes, except `Remove` |
| Listener | `IVehicleListener` `Spawned/Removed/Boarded/Left/Damaged/Broke/Repaired/Destroyed` | `V/VehicleEvents.cs:11-46` | `Spawned`, `Boarded`, `Left` |
| Commands | `BoardOrder`, `LeaveVehicleOrder`, `InstallComponent`, `RemoveComponent`, `RefitVehicle`, `SpawnVehicle`, `SeatBodyOrder` | `V/VehicleCommands.cs:64,117,228,248,53,27,100` | first four |

Listeners are not called for vehicles loaded from a save (`V/VehicleEvents.cs:14-16`), so the gate reads `View` each tick rather than
tracking state from events. The real add-on finds its wagons through each character's `cold.Riding` (`V/VehicleState.cs:29`); the
spike just held the one id.

## 5. Go / no-go

| Item | Verdict | Note |
|---|---|---|
| VF `c2fabd5` on 0.46.2 | **No-go** | Needs engine 0.47.x |
| VF 0.3.2 (`0bbc611`) + Mad Beep 0.4.1 on 0.46.2 | **Go** | Section 2 |
| **Phase 1** add-on skeleton linking VF | **Go** | The spike mod is that shape |
| Phase 1 spawn from code (`VehicleSystem.Spawn`) | **Go** | Exercised |
| Phase 1 "Assemble" menu verb that consumes a kit | **Go, unproven** | Public engine API expected; not tried |
| Phase 1 sell / craft / research kits | **Go, unproven** | Plain FCS data; not tried |
| Phase 1 VF parts in vendor lists | **Open** | Whether our `EditData` sees Mad Beep's records is untested |
| Phase 1 Mad Beep kits | **Go, unproven** | It loads; no Mad Beep vehicle was spawned |
| **Phase 2** `Walks` + `Animals` shaft seat | **Go** | P3 |
| Phase 2 `Required` no-`Burn` harness engine | **Go** | P5, P6 |
| Phase 2 empty-shaft gate | **Go** | P2, P4; do findings 6, 7 and the gate limits |
| Phase 2 save and load with a hitched animal | **Open** | Not tested; VF saves riders itself. Test first in phase 2 |
| Phase 2 gait, look, turning, slopes per species | **Open** | In game only; only a Garru was used |
| Phase 2 Kenshi Ride rider on the hitched animal (T5) | **Open** | Not tested |

## 6. Installing the self-built VF and Mad Beep

Not done (nothing was installed).

- The ids are the same as the Workshop copies: code ids `VehicleFramework` and `MadBeep`, data files `VehicleFramework.mod` and
  `MadBeep.mod`. Both Workshop mods (0.2.1) are enabled in `mods.cfg` now.
- The two versions cannot run side by side. The engine keys mods by `.mod` file name, and a local folder
  `Kenshi/mods/<Name>/<Name>.mod` **replaces** the Workshop entry of that name (`ModList.Discover` in the `Meitou.Core` source:
  Workshop folders first, then local ones overwrite). So copying `upstream-build/VehicleFramework` and `upstream-build/MadBeep` into
  `Kenshi/mods/` should be enough, with no unsubscribe or `mods.cfg` change. Read from code, not tried in game.
- Removing those folders goes back to 0.2.1. A save that holds 0.3.x-only content should not be expected to survive that.
- An engine update to 0.47.x would let `c2fabd5` build, but Meitou Mounts declares `gameVersion <0.47.0` and would be refused until
  updated. Back up saves before either change.
