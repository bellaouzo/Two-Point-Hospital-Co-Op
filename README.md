# Two Point Hospital Co-op

A mod for two players to run the same hospital together in Two Point Hospital.

**Status: early development. Two players can connect and stand in the same hospital, but it does not move on the second screen yet.**

## The goal

- One shared hospital, bank account, staff, story and career.
- Everything is synced: patients, visitors, building, research, events, objectives and the career map.
- It looks and plays like singleplayer, with a second person.
- Each player keeps their own camera, menus, overlays and settings.

DLC is turned off in co-op at first. It will be added after the base game is fully synced.

## How it will work

One player hosts and runs the game. The other joins and sees a live copy of it. The host's save holds the shared career, and the joining player's own saves are never changed.

You invite a friend through Steam, and Steam handles the connection, so there is no port forwarding. Both players need to own the game on Steam for this. Connecting by IP address also works, for LAN or for playing without Steam.

A launcher installs the mod, holds the settings and starts the game, so there are no files to copy by hand. It is built but not released yet. Starting the game from Steam will still give you the normal game, so start from the launcher before you accept an invite.

## Requirements

| | |
|---|---|
| Game | Two Point Hospital 1.29.52 for Windows, the same build for both players |
| Mod loader | BepInEx 5, 64-bit |
| Players | 2 |
| Steam | Needed for invites. Not needed for connecting by IP address |

Each player needs their own copy of the game. The mod contains no game files.

## Roadmap

The [Trello board](https://trello.com/b/IChIM22L) tracks every task (it is private for now). Milestones, in order:

| | Milestone | What it adds |
|---|---|---|
| M0 | Foundations | Mod loads, tools, tests |
| M1 | Connect and join | Steam invites, host, join, load the host's hospital |
| M2 | Mirrored world | Time and people move the same on both screens |
| M3 | Building together | Rooms, items and plots |
| M4 | Staff, patients and visitors | Hiring, treatment and everyone in the hospital |
| M5 | Money and management | Finance, research, marketing and stats |
| M6 | Story and events | Objectives, letters, challenges and disasters |
| M7 | Career, map and saves | Unlocks, travel, saving and rejoining |
| M8 | Looks and sounds like singleplayer | Audio, icons, menus and extras |
| M9 | Prove it and release | Full playthrough and first release |
| Later | DLC | Everything the DLC adds |

## Building

You need Windows, the .NET SDK 10 and your own copy of the game.

1. Make a **separate copy** of your game folder. Never use your normal one.
2. Copy `TphCoop.local.props.example` to `TphCoop.local.props` and set `GameDir` to that copy.
3. Run these in PowerShell:

```powershell
.\scripts\install-loader.ps1 -IsSeparateCopy   # once: installs BepInEx into the copy
.\scripts\launch.ps1 -Deploy                   # builds, tests, installs and starts the mod
.\scripts\launch.ps1 -Count 2                  # starts a host and a client copy
```

To run only the unit tests, without the game: `dotnet test TphCoop.Tests.slnf`

The launcher is in `src\TphCoop.Launcher`. Its build needs the game, and downloads the mod loader once.

Test copies keep their saves in `%LOCALAPPDATA%\TphCoop\profiles`, away from your real ones.

## For contributors

- [Architecture](docs/ARCHITECTURE.md)
- [Sync matrix](docs/SYNC-MATRIX.md)
- [Game internals](docs/GAME-INTERNALS.md)
- [Protocol](docs/PROTOCOL.md)
- [Conventions](docs/CONVENTIONS.md)
- [Testing](docs/TESTING.md)
- [Decisions](docs/decisions/)

This is an unofficial fan project. It is not affiliated with Two Point Studios or SEGA.
