# 0001: The host runs the game, the client mirrors it

**Date:** 2026-12-24
**Status:** Accepted. Card M2.5 tests the riskiest part.

## Context

Both players must always see the same hospital. There are two usual ways to do that:

- **Lockstep:** both PCs run the full simulation and only share inputs. It needs very little bandwidth, but both copies must produce identical results forever.
- **Host authority:** one PC simulates and sends the results.

The game's simulation depends on frame time, an unseeded shared random generator, Unity's navigation agents, and behaviour trees that are ticked a few per frame. None of these gives the same result on two PCs.

## Decision

The host runs the simulation. The client turns its simulation off, shows what the host sends, and sends commands for player actions.

## Consequences

- Drift cannot build up silently, because there is only one source of truth.
- Each system needs its own sync code. That is most of the work in this project.
- The client must look right without its own AI. If M2.5 shows that it does not, the fallback is to let client characters run local animation logic that the host corrects.
- Client actions take one round trip to confirm, so building and carrying need local previews.
- The host's PC and connection decide how well the game runs for both.
