# 0006: Players use a launcher

**Date:** 2026-12-24
**Status:** Accepted. Built, except that Host and Join still lead through the game's menu (card M1.15).

## Context

Installing a mod by copying a DLL and a mod loader into the game folder is easy to get wrong, and hard to undo. Players also need a place for settings, for joining a friend, and for finding out what went wrong.

## Decision

Players download one program: the launcher.

| Part | What it does |
|---|---|
| Install | Finds the game (Steam library or a chosen folder), checks its version, installs, updates, repairs and removes the mod |
| Play | Host, join a friend, connect by IP address, or play without the mod |
| Settings | Player name, port, password, and co-op options. Written to a file that the mod reads |
| Help | Shows what is wrong in plain words, opens the logs and collects a bug report |

- **Technology:** WPF on .NET Framework 4.7.2. Every Windows 10 and 11 PC already has it, so the launcher stays a small download with nothing extra to install, and it can use `TphCoop.Core`.
- **The normal game stays normal.** The loader is installed switched off. The launcher switches it on for one start with `--doorstop-enabled true`. Starting the game from Steam gives the unmodified game.
- **The launcher knows every file it added.** Removing the mod removes exactly those files.
- **The game still has its own Host and Join screens** (card M1.4). The launcher is a second way in, not the only one. Steam invites have to work inside the game.

## Consequences

- It must check downloads against known checksums, and it never touches saves, Steam files or ownership checks.
- An unsigned program triggers a Windows warning on first start. The guide has to explain that until releases are signed.
- The mod loader and the mod are bundled, with their licences, so installing works offline.
- To confirm on M1.13: that the switch works when the game is started through Steam.
- The rule to leave the original game folder alone is for development. For players the launcher does change it, but only by adding files.
