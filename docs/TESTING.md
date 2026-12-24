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
  .\scripts\launch.ps1 -Count 2 -Run 'click Co-op; click Host; click Choose career; wait 2; click Two Point Foundation; wait-text is here; wait 3; quit','wait 6; click Co-op; click Join by IP address; type Address=127.0.0.1; click Connect; wait-text You are connected; wait 5; quit'
  ```

- `.\scripts\test-save.ps1` stores test saves under a name and copies them into a profile.
- `.\scripts\merge-logs.ps1` prints the logs of both copies in order of time.
- The windows open on top of whatever you are doing.
- Always start test copies through the script. The game folder's `TPH.exe` started by hand uses your **real** saves.
- With a profile, the mod stops the game at once if it ever points at another folder. The script also compares the real save folder before and after the run.
- Keep a set of test saves: a new hospital, a medium one, a very large one, and one with an event running. So far there is only a medium one.
- Check both windows. A bug often shows on the side that did *not* act.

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
