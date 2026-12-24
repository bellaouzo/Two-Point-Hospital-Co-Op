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
| Unit tests | Broken messages, session logic, locks | Every change |
| Two copies on one PC | Most sync bugs | Every sync change |
| Live hashes | Which system drifted | Always on in development |
| Save diff | Anything missed | End of each card that adds sync, and each milestone |
| Bad connection | Ordering and timing bugs | Each milestone |
| Long session | Leaks and slow drift | Each milestone from M4 |
| Two PCs, two people, through a Steam invite | Everything else | End of each milestone |

## Two copies on one PC

`.\scripts\launch.ps1 -Count 2` starts a `host` and a `client` copy. Each has its own save profile and logs in `%LOCALAPPDATA%\TphCoop\profiles\<name>`. The copies connect by direct IP to `127.0.0.1`, because one Steam account cannot connect to itself.

- Always start test copies through the script. The game folder's `TPH.exe` started by hand uses your **real** saves.
- With a profile, the mod stops the game at once if it ever points at another folder. The script also compares the real save folder before and after the run.
- Keep a set of test saves: a new hospital, a medium one, a very large one, and one with an event running. Store them outside the repo.
- Check both windows. A bug often shows on the side that did *not* act.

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
| Invite accepted while the game is closed, in a hospital, or already in a session | Game starts or asks first, then joins. Never loses unsaved progress silently |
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
