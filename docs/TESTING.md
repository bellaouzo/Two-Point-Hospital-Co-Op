# Testing

## What "fully synced" means

The game's save contains everything it keeps about a hospital and a career. So the base game is fully synced when all of these are true for the same mod version:

1. **Inventory complete.** Every saved field reachable from `Level` and `Metagame` is marked synced, derived or personal, with a reason for the last two.
2. **Save diff clean.** On every base-game hospital, both sides pause and serialize, and the result matches apart from an approved list.
3. **No missed actions.** Every button and cursor tool is marked, and the client reports no unexpected writes.
4. **Two people finish the career** together without a blocking bug.

Data can match while the screen looks wrong, and that is why number 4 exists.

## Kinds of test

| Test | Finds | When |
|---|---|---|
| Unit tests (`dotnet test TphCoop.Tests.slnf`, works without the game) | Broken messages, session logic, locks | Every change |
| Launcher tests (part of `dotnet test TphCoop.slnx`, need the game to build) | Installing, removing, settings, bug report | Every launcher change |
| Self-test in the game (`launch.ps1 -SelfTest -ExitAtMenu`) | Network library, patching and error handling | Loader or patching changes |
| Two copies on one PC | Most sync bugs | Every sync change |
| Live hashes | Which system drifted | Always on in development |
| Save diff | Anything missed | End of each card that adds sync, and each milestone |
| Bad connection | Ordering and timing bugs | Each milestone |
| Long session | Leaks and slow drift | Each milestone from M4 |
| Two PCs, two people, through a Steam invite | Everything else | End of each milestone |

## Two copies on one PC

`.\scripts\launch.ps1 -Count 2` starts a `host` and a `client` copy. Each has its own save profile and logs in `%LOCALAPPDATA%\TphCoop\profiles\<name>`. The copies connect by direct IP to `127.0.0.1`, because one Steam account cannot connect to itself.

- `-Run` lets the copies work through steps by themselves: `-Run 'load 901; resume; wait 10; status; quit'`. Give two scripts, separated by a comma, for a different one in each copy. `DevScript.cs` lists all steps. They only work in a test profile.
- To connect the two copies, use the steps `host` and `join`. They wait for each other, so the order of starting does not matter. `pretend` gives a wrong answer in the handshake, to see how it is refused:

  ```powershell
  .\scripts\launch.ps1 -Count 2 -Run 'host; wait-joined; wait-ended; quit','pretend mod; join; wait 2; pretend nothing; join; wait-joined; wait 5; leave; quit'
  ```

- To test the menus, use `click`, `type`, `key` and `wait-text`. A click goes to whatever is on top at that place, so a covered button fails the run:

  ```powershell
  .\scripts\launch.ps1 -Count 2 -Run 'click Co-op; click Host; click Choose career; wait 2; click Two Point Foundation; wait-text is here; wait 3; quit','wait 6; click Co-op; click Join by IP address; type Address=127.0.0.1; click Connect; wait-text Waiting for your friend; wait 5; quit'
  ```

- `dump-content` lists what belongs to a DLC and what is available now. `quit-game` closes the game like a player does.
- `wait-together` waits until the client is in the host's hospital. `autosave`, `save` and `crash` check that a guest's own saves survive.
- `.\scripts\test-save.ps1` stores test saves under a name and copies them into a profile.
- `.\scripts\merge-logs.ps1` prints the logs of both copies in order of time.
- The windows open on top of whatever you are doing.
- Always start test copies through the script. The game folder's `TPH.exe` started by hand uses your **real** saves.
- With a profile, the mod stops the game at once if it ever points at another folder. The script also compares the real save folder before and after the run.
- Keep a set of test saves: a new hospital, a medium one, a very large one, and one with an event running. So far there is only a medium one.
- Check both windows. A bug often shows on the side that did *not* act.

## Launcher

Test it on a separate copy of the game **without** a mod loader. The development copy has its own loader, so the launcher refuses it. Never use your normal game folder for a test of installing or removing.

1. Build with `dotnet build src/TphCoop.Launcher -c Release` and start `TphCoop.Launcher.exe` from `bin\Release\net472`.
2. Choose the copy and install.
3. `.\scripts\launch.ps1 -InstalledCopy <folder>` starts that copy the way the launcher does, but with a test profile. "Start the game" in the launcher uses your **real** saves, like normal play.
4. Remove, and compare the folder with how it was before.

A test copy takes the launcher's choice from its own profile folder instead of the game folder: `profiles\<name>\tphcoop-start.txt`. The lines are `time` (UTC, not older than 10 minutes), `mode`, `steam`, `slot`, `new` and `address`, as in `StartRequest.cs`.

The launcher reads some lines of `coop.log` to tell how a start went: "Main menu reached", "Co-op is off" and "Ended (...)". When you change those texts, change `CoopLog.cs` and `Trouble.cs` too.

The program carries the mod's files. Do not hand out the `.pdb` files, because they contain folder names of the PC that built them.

## State tool

`.\scripts\state.ps1` works on saves, without the game running.

| Command | What it does |
|---|---|
| `inventory` | Checks the list of saved fields and shows how many are marked in each system |
| `inventory update` | Run after a game update. Adds and removes fields, and keeps all marks |
| `verify <saves>` | Checks that real saves contain exactly what the tool expects |
| `diff <left> <right>` | Compares two saves. With `--players`, fields marked personal are skipped |

Its lists are in `tools/state`:

| File | Contents |
|---|---|
| `inventory.csv` | Every saved field, with a status: unmarked, synced, derived, personal or dlc |
| `systems.csv` | The card for each system. When a system is finished, set `complete` to `yes`. From then on an unmarked field in it is an error |
| `allowed-differences.csv` | Differences that the unmodified game also makes, each with a reason |
| `asset-types.txt`, `also-saved.txt`, `never-saved.csv` | Help for finding the fields. Change them when `verify` says so |

To compare a running host and client, pause both and use the `dump` step:

```powershell
.\scripts\launch.ps1 -Count 2 -Run 'load 901; pause; dump now; quit'
.\scripts\state.ps1 diff <host>\dumps\now.level.json <client>\dumps\now.level.json --players
```

Pause before a dump. Otherwise time goes on between two steps, and that shows up as differences.

To see that a client changes nothing by itself, let it dump twice with time in between and compare the two. Only the camera, `GameTime`, `TimelineManager`, `LookAtComponent`, `CharacterLookAtManager`, `RandomLookAtCameraPOI`, `TannoyManager` and animation parameters may differ:

```powershell
.\scripts\launch.ps1 -Count 2 -Run 'load 901; resume; host; wait-together; wait-ended; quit','join; wait-together; speed 2; dump a; wait 30; dump b; leave; quit'
```

`raise-event all` tells the client's game that every kind of event happened, including a year end, without anything really happening. Between two dumps it shows what is missing in `HostOnly`. Money, statistics, reputation, research and the career must stay the same. What remains is bookkeeping for people who were "fired" or "died" while they are still there.

`dump-ids` writes all saved entities. Right after joining, the files of both copies are identical. `log-days` writes a line at each new day, and `hold` acts like a story message on the host.

Keep your hands off the keyboard: the windows have the focus, and Space pauses. After `leave`, wait about 9 seconds before loading something, because the visit is still closing.

## Comparing what people do

```powershell
powershell -ExecutionPolicy Bypass -Command "& .\scripts\launch.ps1 -Count 2 -Run 'load 901; resume; host; wait-together; wait 2; film visit 90; quit','join; wait-together; wait 2; film visit 90; quit'"
python scripts\compare-films.py visit --video
```

The step `film <name> <seconds>` follows the next patient who arrives, with the camera of both copies. It takes pictures and writes down where everybody is and what they do, all with the time of the shared stage clock. The script compares both lists moment by moment and puts the pictures side by side into `%LOCALAPPDATA%\TphCoop\profiles\visit.mp4`. It needs Python with Pillow, and ffmpeg.

- *Place* is the person, *body* is their spine. Bodies are only compared while both cameras see them, because Unity does not move the others.
- Always look at the video too. It shows what nobody thought of measuring.
- `make <what>` lets something happen on the host: `ghost`, `visitor`, `staff`, `fired`, `deaths`, `angry`, `sick`, `vehicles`. `add-patients 270` fills the hospital.
- `network normal` before `host` and `join`, in both copies, makes the connection as slow as in the table below.
- `dump-people <name>` writes who is here, with names, ranks, traits, looks and body parts. Pause first, then compare both files.
- With verbose logging, the log has the traffic, the time per frame, and every animation that had to be put right.
- Six minutes take about 450 MB for each copy, in `film` in the test profiles.

## Steam, without the game

`tools/TphCoop.SteamTest` tries the mod's lobby and connection code between two PCs, through Valve's example app Spacewar ([0008](decisions/0008-steam-test-tool.md)). Nobody needs the game for it.

- `.\scripts\pack-steam-test.ps1` packs it into `artifacts\steam-test.zip`, with a `HOW-TO.txt` for both players.
- `TphCoop.SteamTest.exe --dry-run` plays both sides in memory. It only shows that the test itself works.
- Alone, you can press H: the lobby has to open. For the rest you need a friend with their own PC and account.
- It writes `steam-test-report.txt`. Put the measured sizes into `docs/PROTOCOL.md`.

## Steam, with two PCs

One PC cannot test Steam, because an account cannot connect to itself. Everything up to the Steam calls is covered by `PeerTransportTests`, and the step `accept-invite` does what an accepted invite does, with the other copy on this PC as the friend.

Both players own the game on Steam, are friends there and start the game from the launcher. Then:

1. Host with Steam, press *Invite friend*, and accept in the main menu.
2. Leave, and accept the next invite inside an own hospital. The question appears, and afterwards the own hospital is saved.
3. Accept an invite while already visiting, and while hosting.
4. Accept an old invite after the host stopped. A message says so.
5. Turn the Steam overlay off and press *Invite friend*. A message explains it, and *Join Game* in the friends list works.
6. Close the client in the Task Manager and invite again at once.
7. Play for an hour. Look in both `coop.log` files for warnings and lost connections.

## Checklist for a sync card

- [ ] Works when the host does it
- [ ] Works when the client does it
- [ ] Both do it at the same moment
- [ ] The target disappears first (sold, left, died)
- [ ] The other player has the matching menu open
- [ ] Works while paused and at the highest speed
- [ ] A player joining afterwards sees it correctly
- [ ] It survives save and load
- [ ] Disconnecting halfway leaves the host's game valid
- [ ] Money, stats and reputation changed exactly once
- [ ] Singleplayer still behaves as before
- [ ] Save diff is clean

Leave out lines that do not apply, and say so on the card.

## Failures that must be handled

| Failure | Expected |
|---|---|
| Different mod, protocol or game version | Refused, with both versions shown |
| Host save uses DLC | Refused, with the reason |
| Steam not running, or the game is not owned on Steam | Steam buttons hidden, direct IP still offered |
| Invite accepted in the main menu, in a hospital, or already in a session | Asks first if something would be lost, then joins. Never loses unsaved progress silently |
| Invite accepted while the game is closed | The normal game opens ([0007](decisions/0007-launcher-before-invite.md)). Starting from the launcher and accepting again works |
| Port blocked or wrong address | Clear message and a way to try again |
| Connection lost | Host keeps playing. Client returns to the menu and can rejoin |
| Snapshot damaged or cancelled | Client returns to the menu, host unaffected |
| Desync | Repaired and logged |
| Error inside the mod | Logged once, game keeps running |

## Measured: people

Two copies on one PC, hospital 901, 45 to 75 seconds each.

| | 35 people | 300 people, normal speed | 300 people, highest speed |
|---|---|---|---|
| Connection | Perfect | Normal | Normal |
| Distance from the host's place, typical and 99% | 0.4 cm, 1 cm | 0.4 cm, 2 cm | 0.5 cm, 6 cm |
| Animations put right | 0 | 0 | Not measured since the last change |
| Most that was sent per second | 5 KB | 43 KB | 55 KB |
| Time per frame, host and client | 0.1 ms, 0.15 ms | 0.9 ms, 0.8 ms | 1.1 ms, 0.9 ms |
| Behind the host | 0.17 s | 0.4 to 0.6 s | 0.4 to 0.6 s |

With 30 people on the connection *Bad*, places were just as exact and the client was 0.6 to 1.1 seconds behind.

## Connection profiles

| Profile | Delay | Loss | Must be |
|---|---|---|---|
| Good | 50 ms | 0% | Same as LAN |
| Normal | 150 ms | 1% | Comfortable |
| Bad | 300 ms | 5% | Slower, but still correct |

## Results by hospital

Card M9.2 fills this in from the game's own hospital list.

| Hospital | Mod version | Years played | Save diff | Notes |
|---|---|---|---|---|
| | | | | |
