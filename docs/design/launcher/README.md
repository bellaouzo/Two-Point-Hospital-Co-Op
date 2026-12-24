# Launcher design

Approved on 2026-12-24 (card M1.12). Cards M1.13 to M1.15 build it.

| File | Contents |
|---|---|
| `launcher.figcraft` | The source, for FigCraft. Page *Parts* has colours, components and their states. Page *Screens* has every screen with its links |
| `screens/` | Every screen as a picture, at 200% |
| `art/` | Room scenes, portraits, icons and the mark as SVG. The two `.js` files draw them in VectorCraft |

## Rules

- The window is 960 x 600, and 760 x 480 at the smallest. Content that does not fit scrolls.
- The room shows the state: plot (game not found), blueprint (not installed), building (installing), together (ready), waiting (friend not here yet), closed (something is wrong). The text always says the same thing.
- Cyan is the host and orange is the friend, everywhere.
- Headings and buttons use Baloo 2, other text uses Nunito Sans. Both have the SIL Open Font License, which must ship with them.
- All art is our own. Never add art or logos from the game.

## Examples, not real values

Port 7777, the version numbers, the folder, the address, the player name and "14 files" are placeholders.

## Changed after the approval

The pictures in `screens/` show the design from 2026-12-24. The launcher itself has moved on:

- A *Logs* tab. It uses a wide sheet that covers the room, because logs are long. The switch for verbose logging is there, and *Clear* asks once more before it empties the log that shows.
- *Host* has a link that copies the address and port, and *Join* takes both in one box.
- *Game running* shows when the friend is connected, and then both people stand in the room.
- *Settings* has a button that opens the game folder. "Look for updates" is now "Show a notice when co-op can be updated", because the launcher never goes online.

`TphCoop.Launcher.exe --render <output> <work>` (Debug build) makes pictures of every page as it is now.

## Not drawn

- Each refusal reason from the handshake (M1.2) needs its own text in the layout of *12 Could not connect*.
- *10 Starting* and *11 Game running* are drawn for a host. When joining, the name tags swap and the text names the friend's hospital.
- Repair and update use the layout of *04 Installing*.
