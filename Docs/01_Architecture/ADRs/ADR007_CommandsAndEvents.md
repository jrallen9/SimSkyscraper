# ADR007: Commands in, events out

**Status:** Accepted (implied by CLAUDE.md: "Separate UI from game state", event-driven or MVP, UI listens for state changes, no polling).

## Context

Presentation must not mutate simulation state directly or poll it every frame, and the simulation must stay deterministic regardless of when in a frame the player clicks.

## Decision

- Presentation changes the simulation only by enqueuing **commands**: plain data objects validated and applied at the start of the next tick, in enqueue order.
- The simulation reports changes as **events**: plain structs queued during the tick and delivered after it ends.
- Every rejection and failure carries a reason code that maps to player-facing text.
- Build previews call the same validation as a read-only query.
- Continuous motion (car and batch positions) is read through queries, not events.
- Pending commands are part of the save.
- The event bus is a plain C# class in the simulation assembly. ScriptableObject event channels, which CLAUDE.md mentions, may be used inside presentation to wire UI, but are not the simulation's bus.

## Consequences

- Player input has up to one tick of latency (200 ms at 1x). Placement previews are immediate, so this should not be felt; verify in milestone 1.
- A recorded command list plus a starting save reproduces a session, which gives replay-based tests for free.
- Subscribers must unsubscribe when views are destroyed; a debug check reports leaked subscriptions.
