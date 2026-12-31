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
- Save a loadout under a name, and load, replace or delete it later. Weapons, fuel and cargo places are saved.
- Drag the panel where you like, or fold it with the button in its corner.

Every choice goes through the game's own menus, so prices, supply and restrictions stay the game's.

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

Placing cargo works in single player only.

A recon truck on its way to the nose of the C-75. The green frame shows where it will stand:

![Dragging a unit in the cargo bay](pictures/cargo-drag.jpg)

The APC moved to the ramp, where it goes out first:

![The APC at the ramp, in the panel and in the aircraft](pictures/cargo-bay.jpg)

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

## Build

You need the .NET SDK and the game with BepInEx installed. No game files are part of this repository.

```
dotnet build -c Release -p:GameDir="C:\path\to\Nuclear Option"
```

The result is `bin/Release/netstandard2.1/Loadmaster.dll`.

Built for the game on Unity 6000.3. If a game update changes something the mod relies on, that half of the mod switches itself off and says so in the BepInEx log.
