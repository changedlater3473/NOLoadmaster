# Loadmaster

A BepInEx mod for **Nuclear Option** that makes loading an aircraft visual.

[All features](FEATURES.md)

![The CI-22 Cricket with its weapons shown on the silhouette](pictures/stations.jpg)

## Weapon stations

In the aircraft selection screen, a panel shows the silhouette of your aircraft.

- Every station is a dot. Click a dot, its weapon or its flag, and pick from the list that opens beside it.
- Loaded weapons hang under their stations as solid shapes, nose forward. The number in the dot is how many are carried.
- A flag beside the aircraft gives the short designation, such as `AAM-29`.
- A pair of left and right stations changes together. Pick **Left and right apart** in the list to load them differently.
- Save a loadout under a name, and load, replace or delete it later. Weapons, fuel, cargo and its places are saved.
- The same list has ready-made loadouts: **Air to air**, **Air to ground** and **Mixed**, and for special jobs **Anti-ship**, **Cruise missiles**, **Submunitions** and **Anti-radar**. Loadmaster picks them by the game's own weapon ratings from what the airbase offers, so they fit every aircraft. An aircraft only gets those it has weapons for. They never contain nuclear weapons or cargo, and your fuel stays as it is.
- The panel opens in the middle of the screen. Drag it where you like, or fold it with the button in its corner.
- The camera stands still instead of circling the aircraft. The buttons **Quarter**, **Front**, **Side**, **Rear** and **Above** move it, on a folded panel too; press **Side** again for the other side. You can still look around with the mouse. For the game's circling camera, set `Circles` under `[Camera]` in `BepInEx/config/local.loadmaster.cfg` to `true`.
- While the panel is open, the game's own weapon lists at the bottom are hidden; the description stays, in a box as high as its text. They stay on an aircraft with a station that the silhouette cannot show. Fold the panel to get them back, or set `Hide game lists` to `false` in `BepInEx/config/local.loadmaster.cfg`.

Every choice goes through the game's own menus, so prices, supply and restrictions stay the game's.

The list of loadouts, with the ready-made ones for the CI-22:

![The loadout list open, with Air to air and Air to ground ready-made](pictures/loadout-manager.jpg)

Click a station and its weapons are listed right there:

![The weapon list open beside the outer left wing station](pictures/weapon-list.jpg)

The same aircraft with a jammer on one wing only, saved as a loadout:

![A loadout saved under the name Convoy escort](pictures/loadouts.jpg)

## Cargo bay

Open **Manage Cargo** on an aircraft with a cargo bay.

- Drag a unit to its place. The others make room, and a frame shows where it will stand.
- Right click turns a unit.
- The number on each unit is its place in the drop order: number 1, nearest the ramp, goes out first.
- **Let the game pack** goes back to the game's own layout.

In multiplayer it works too, and nobody else needs the mod. Every player's game packs your cargo by itself, so the others see the units in the game's own places. The drop order is the same for everybody: Loadmaster loads the units in an order that makes the game drop them just as you placed them. Some places have no such order; then the unit goes back and the panel says so.

A recon truck on its way to the nose of the C-75. The green frame shows where it will stand:

![Dragging a unit in the cargo bay](pictures/cargo-drag.jpg)

The APC moved to the ramp, where it goes out first:

![The APC at the ramp, in the panel and in the aircraft](pictures/cargo-bay.jpg)

### With Cargo Manager Plus

[Cargo Manager Plus](https://github.com/RAGessler/CargoManagerPlus) by RAGessler is a cargo menu with search, sorting, unit stats and a drop order you set by dragging, in multiplayer too. Loadmaster does not need it. If it is installed, Loadmaster leaves cargo to it and does not start its own cargo screen; everything else in Loadmaster stays the same.

Saved loadouts work with both. They keep the units in their loading order, so a drop order set in Cargo Manager Plus comes back. Places set by hand in Loadmaster are only used without it; with it, the game packs the units.

The pictures show the menu of Cargo Manager Plus, not of Loadmaster. Seven units, with the two AFV6 first in the drop order:

![Cargo Manager Plus: the drop order before](pictures/cargo-manager-plus-1-before.jpg)

A Hexhound dragged to the tail, so that it drops first:

![Cargo Manager Plus: dragging a unit to the front of the drop order](pictures/cargo-manager-plus-2-dragging.jpg)

The new order, in the menu and in the aircraft:

![Cargo Manager Plus: the drop order after](pictures/cargo-manager-plus-3-after.jpg)

## Install

1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (x64, Mono) into the game folder.
2. Put `Loadmaster.dll` into `BepInEx/plugins/Loadmaster/`.
3. Start the game.

Saved loadouts are in `BepInEx/config/Loadmaster.loadouts.txt`, and the panel's position in `BepInEx/config/local.loadmaster.cfg`.

## Updates

When the game starts, the mod asks github.com whether there is a newer version. If there is, a button in the panel's title bar installs it, and it counts from the next start of the game. The download is checked against the fingerprint GitHub gives for it, and if anything goes wrong the old version stays.

`Mode` under `[Updates]` in `BepInEx/config/local.loadmaster.cfg`:

- `Ask` (default): show the button
- `Auto`: install without asking
- `Off`: never connect

## With UI Plus

[UI Plus](https://github.com/deworadityapanji-ai/UIPlus) has a loadout view of its own. With both mods installed, Loadmaster hides UI Plus's pylon markers, weapon list and loadout presets, and leaves the rest of it alone. Your UI Plus presets are not deleted. To see both views, set `Hide its loadout view` under `[UI Plus]` in `BepInEx/config/local.loadmaster.cfg` to `false`.

## Build

You need the .NET SDK and the game with BepInEx installed. No game files are part of this repository.

```
dotnet build -c Release -p:GameDir="C:\path\to\Nuclear Option"
```

The result is `bin/Release/netstandard2.1/Loadmaster.dll`.

Built for the game on Unity 6000.3. If a game update changes something the mod relies on, that part of the mod switches itself off and says so in the BepInEx log.
