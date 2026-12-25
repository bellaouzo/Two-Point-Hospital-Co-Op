# 0009: People on the client replay what the host's people look like

**Date:** 2026-12-24
**Status:** Accepted, after the trial in card M2.5. M2.6 to M2.11 build on it.

## Context

People are the hardest part of the mirror. On the host, behaviour trees, Unity's walking system, item interactions and random choices inside the animations all move a person. The client has none of the first three and must not roll dice. The plan was to send movement, changes of the animation set, and the start and end of interactions. Nobody knew whether that looks right.

## Decision

**The host looks at the result, not at the cause.** After every frame it compares each person with what it sent before: place, set of animations, the animation that plays, the values that the animations look at, the item in use. Differences are sent. There are no patches on the many places in the game that start an animation or set a value.

**The client plays everything a moment later, on one timeline.** Every message has the time of the host's stage clock. The client's playhead stays 0.17 seconds behind, so it can smooth the way between two places, and somebody sits down when they stand in front of the chair.

**The game's own code shows interactions.** The client calls `ReserveInteraction`, `StartInteraction` and `EndInteraction`. That handles the item's animation, attached props, extra actors and particles.

**Dice are switched off, and mistakes are put right.** The client's animations still change by themselves, with the same values. When one is not what the host plays for 0.1 seconds, it is changed.

## Result of the trial

Hospital 901, two copies on one PC, both cameras on the same new patient. The client recorded where everybody was, and the host's record of the same moment was compared with it.

The patient came by bus, checked in, waited on a bench, saw the GP, was treated in the De-Lux Clinic and left. That took 231 seconds. About 30 other people were compared as well.

| | Normal speed, 231 s | Highest speed, 60 s |
|---|---|---|
| Moments compared | 74,707 | 20,066 |
| Place of a person, typical and farthest | 0.4 cm, 12 cm | 0.4 cm, 12 cm |
| Body of a person in view, typical and farthest | 0.5 cm, 46 cm | 0.6 cm, 19 cm |
| Another animation than on the host | 0.26% of the time | 0.61% |
| Longest wrong animation | 0.1 s | 0.2 s |
| Sent, with 35 people | not measured | 6 KB per second |

The 46 cm were in the first moment of the film. Almost all corrections come once per person in the first seconds after joining.

Not tried: a slow connection, 300 people, and rooms that the film did not show.

What did not work at first: with Unity's root motion switched off on the client, bodies were beside the chair and the bed, although every person's place was right. Unity then moves the body instead of the person. So root motion stays on, and the client sets the host's place again after each animation step.

## Not chosen

- **Run the behaviour trees on the client too.** They decide things, use random numbers and depend on state that the client does not have.
- **Send only targets and let Unity walk the client's people.** Unity's crowd avoidance gives another way on each PC (`0001`), so people would arrive at different times.
- **Send the bones.** Always right, but far too much data for 300 people.

## Consequences

- The host reads every person in every frame. The cost with 300 people has to be measured in M2.7.
- Something that is only visible for less than one frame is missed. Triggers are, so the client gets the animation that a trigger starts.
- The client's people are 0.17 seconds behind the host, and the delay has to grow with a slow connection (M2.7).
- What a person does to the hospital, such as litter, money or a watered plant, is not part of this. It needs results of its own.
