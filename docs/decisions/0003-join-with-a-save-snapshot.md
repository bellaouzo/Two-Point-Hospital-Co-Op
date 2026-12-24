# 0003: Joining loads a snapshot made by the save system

**Date:** 2026-12-24
**Status:** Accepted. Cards M1.5 and M1.7 test it.

## Context

A joining player needs the complete current state. Building a separate "full state" message for every system would be a second save system, with its own bugs.

The game already serializes a whole `Level` and `Metagame`, including entity IDs.

## Decision

The host serializes both to memory and sends them. The client loads them with the game's normal loading code, from a temporary folder. The same path is used for rejoining, changing hospital and full resync.

## Consequences

- A new client starts with correct state, including systems that have no live sync yet. Early milestones are playable sooner.
- Entity IDs match from the start.
- The save format also gives us the list of everything to sync, and the final test.
- Joining pauses the game for a moment. The length is unknown until M1.5 measures it.
- State that the game does not save has to be sent separately.
- The client must never write this career into its own save slots, except through the explicit export.
