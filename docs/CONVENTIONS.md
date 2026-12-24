# Conventions

Short on purpose. If a rule gets in the way, change it here in the same commit and say why.

## Layout

```
src/TphCoop.Core/       messages, session, transport, locks. No Unity, no game
src/TphCoop.Plugin/     patches, sync systems, UI, grouped by game system
src/TphCoop.Launcher/   the program that installs the mod and starts the game (WPF)
tests/                  unit tests
tools/                  state tool (inventory and save diff) and its lists, Steam connection test
scripts/                build, deploy, launch, test saves, logs, decompile (PowerShell)
docs/                   documentation
decompiled/             local only, git-ignored
```

## C#

- Target `net472`. Use a current C# language version, but only features that work on this runtime.
- Nullable reference types are on. Warnings are errors.
- Standard .NET naming: `PascalCase` for types and members, `_camelCase` for private fields.
- One main type per file, named after it.
- Prefer files under 400 lines and methods under 50. Split by responsibility, not to hit a number.
- No allocations in code that runs every frame. Reuse buffers and lists.
- No LINQ in per-frame code.

## Harmony patches

- One patch class per patched method, in the folder of the system it belongs to. Methods that are all only switched off share one class with a list (`MirrorPatches.SwitchedOffPatch`).
- Start every patch with the session check, so it does nothing outside co-op.
- Patches are thin. They call into a sync system and hold no logic themselves.
- Prefer hooking a game event to patching a method. Prefer a postfix to a prefix. Use a transpiler only when nothing else works, and explain why in a comment.
- Patches do nothing outside a session. The one exception is `SkipIntroPatch`, and a setting turns it off.
- Patch where state is written, not at the button. A button patch misses the hotkey and the other menu.
- Name targets with `nameof` where the member is public. Every target is checked at startup, and a missing one turns co-op off with a clear message.
- Install patches through `PatchInstaller`. It checks every target first and changes nothing if one is missing.
- A patch never lets an exception reach the game. Put the whole body in a `try`, and call `PluginLog.Caught` in the `catch`. It logs a repeating error once. `PatchInstaller` refuses a patch without a `try`.
- Small methods may be inlined by the runtime and then the patch never runs. Test that each patch fires.

## Sync code

- The client never rolls random numbers for shared state.
- Never keep a game object reference between frames without checking that it still exists. Keep the entity ID.
- Send what happened, not which button was pressed.
- Send the final value along with any change in value. "Balance is now 5,000" fixes a missed update, and "add 100" does not.
- Every command handler on the host handles: target gone, locked, not affordable, no longer valid.

## Logging

- Get a log source for your system with `PluginLog.For("Rooms")`. The file adds the time (UTC), the role and the system name.
- `LogDebug` is for verbose logging, which players switch on in the launcher to find a problem. Without it those lines are not written. Do not collect anything for them while `PluginLog.IsVerbose` is off.
- Never use `Debug.Log` or `Debug.LogError`. The game sends errors from there to its developers.
- No player names, addresses or passwords in the log.

## Messages to the player

- `Notice.Read` for what the player has to know, such as why a session ended. It uses the game's message window and waits until the game can show one.
- `Notice.Say` for short news. `Notice.Hold` for news that stays until `Notice.Release`.
- `PlayerNotice` only when co-op is off, because on an unsupported build the game's own windows may not work.
- A message must never stop the work around it.

## Comments

- Explain why, a game quirk, or a workaround. Do not repeat what the code says.
- No task numbers or plans in code. Those belong on the board.

## Docs

- Plain language and short sentences. State what is known and what is a guess.
- Name game classes and methods, but never paste game code.
- Decision files are never rewritten. A new one replaces an old one, and the old one gets a note on top.

## Git

- Small commits with a short, plain, imperative subject: "Add handshake".
- No AI trailers.
- Never commit game files, decompiled code, saves, logs, local paths or `CLAUDE.md`.
- The protocol version, `docs/PROTOCOL.md` and the code change together.

## Versions

- The mod uses `0.y.z` until the first full release.
- Each release states the game build it supports.
- Bundled libraries are pinned to exact versions, and their licences ship with the mod.
