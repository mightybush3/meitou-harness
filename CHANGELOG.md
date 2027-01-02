# Changelog: [Meitou-Client] Harness

**Requires the Meitou client. This is not a vanilla Kenshi mod.**

What changes for players, newest first. The form follows [Keep a Changelog 1.1.0](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

## [0.3.2] - 2027-01-02

Needs Meitou 0.53.0 or later and Vehicle Framework 0.5.0 or later. Steam's Vehicle Framework (0.6.0) needs Meitou 0.60.0 or later.

Checked by automated tests without the game window: with Vehicle Framework 0.6.0 on Meitou 0.60.0, 0.62.0, 0.63.0 and 0.64.0, and with 0.5.4
on Meitou 0.57.0.

### Fixed

- The mod works with Vehicle Framework 0.6.0. Before, the game did not load it: 0.3.1 accepted only 0.5.
- With Vehicle Framework 0.6.0, **Board** with Shift held gives the selected characters seats as permanent jobs. On a cart or wagon the
  animal now gets the shafts and no person does. Before this fix, a person could get the shafts, which left the animal without a place.
  A seat that is somebody's job stays theirs, also while they are away. Only the shafts go to the animal you select, even if they are
  another animal's job.
- An animal that has the shafts as its job, or comes on a call to the crew, is hitched when it gets there. Before, it could walk there
  and stay unhitched. Animals that guard, follow or pass by are not hitched.

## [0.3.1] - 2027-01-01

Needs Meitou 0.53.0 or later and Vehicle Framework 0.5.

### Added

- Animal shops now also sell the heavy draft harness, as often as the draft cart kit. Before, you had to craft it.

### Changed

- A destroyed cart or wagon no longer knocks anybody out. The coachman, the passengers and the animal get off and stay on their feet, and
  people close by are not knocked over either. Before, all of them lay on the ground for 5 to 8 seconds. Somebody who was already knocked
  out is put down beside the wreck. A hard crash can still hurt people and throw them from their seats, also when it destroys the vehicle.

## [0.3.0] - 2027-01-01

Needs Meitou 0.53.0 or later and Vehicle Framework 0.5.

### Added

- The draft wagon carries four passengers besides its coachman. They sit on the wagon bed. Several can board at once, or you can pick
  a seat in the Board menu.
- An empty cart or wagon can be packed back into its kit with Pack up on its menu. It must stand still, with no animal hitched, nobody
  in it, nothing in its storage or held on the mouse out of it, and no damage. You get the kit and the fitted harness back; what does
  not fit lies at your feet.

### Changed

- Wagons no longer move by themselves in a fight: their combat AI is off, so that a passenger cannot take over the reins. You can turn
  it back on; a passenger then drives if the coachman is knocked out. Wagons from older saves are switched off too, unless you had
  already chosen a combat setting for them.
- Wagons in older saves get the new seats when loaded. The coachman and the animal keep their places; a person who stood in a wagon's
  shafts moves to the bed.
- When several board a wagon together, the animal gets the shafts and each person a seat.
- The wagon's vehicle window shows a Bed seats part, which cannot be taken out.
- A kit can no longer be assembled from a bed, a cage or a vehicle's deck. Packing up follows the same rule: the character must be on
  their own feet.
- If you go back to 0.2.0 after saving with 0.3.0, everyone riding a wagon is left standing.

### Fixed

- An animal sent to the shafts from the front or the side is now hitched. Before, it walked there and stayed unhitched.
- A character or animal that has just stepped out of the way of another vehicle's horn can now take a seat, be hitched or assemble a kit
  at once. Before, that failed until the short pause was over.
- The mod's text in the launcher names the Vehicle Framework it really needs (0.5).

## [0.2.0] - 2026-12-24

Needs Meitou 0.53.0 or later and Vehicle Framework 0.5. The version number stayed the same through the dated changes below.

### Changed

- 2026-12-26: Needs Meitou 0.53.0 or later, without an upper limit. Before, each build was for one Meitou version only.
- 2026-12-26: Needs Vehicle Framework 0.5; older ones no longer work. Saves made with 0.4.3 load with their carts, harnesses, cargo
  and riders. If Meitou does not load this mod because the two do not fit, do not save: the save would lose its carts.
- 2026-12-26: With Vehicle Framework 0.5 a cart stands still for the first second after its coachman sits down.
- 2026-12-24: Moved to Meitou 0.47.1 and Vehicle Framework 0.4.3.

### Fixed

- 2026-12-25: Harnesses and kits cost what they should: 600, 1500 and 3500 for the harnesses, 4000 for the cart kit and 12000 for
  the wagon kit, before what a town or trader adds. Shops had sold them for the price of their materials.

## [0.1.0] - 2026-12-24

Needs Meitou 0.46.2 and Vehicle Framework 0.3.2.

### Added

- A draft cart and a draft wagon, drawn by one animal and driven by a coachman, both with storage.
- You get a cart or a wagon as a kit. Whoever carries the kit can assemble it from their menu. Then fit a harness in the vehicle
  window.
- Light, medium and heavy draft harnesses. The animal has to be wide enough for its harness and fit between the shafts.
- Kits and harnesses are sold in animal, bull and adventure shops. You can also craft them at the Leather Armour Crafting Bench
  after the research Draft harnesses and Draft wagons.
- If a cart cannot move, a message says why: no animal, or one that does not fit.
- Somebody who rides an animal, or sits on a cart of Meitou Mounts, has to get off before taking a seat in a vehicle.
