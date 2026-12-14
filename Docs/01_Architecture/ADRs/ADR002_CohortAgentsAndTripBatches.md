# ADR002: Cohorts and trip batches instead of individual agents

**Status:** Accepted (fixed by CLAUDE.md: "Abstract Agents at Scale", "One MonoBehaviour Per Citizen or Car", "Rubber-Banding"). Scale numbers depend on OD-08.

## Context

The tower must hold on the order of twenty thousand people (OD-08). CLAUDE.md forbids one object per person and also forbids faking movement. The transport network is the core of the game, so queues and capacity must be real.

## Decision

- People exist as **cohorts**: one per occupied room, holding a count and an archetype (schedule curves, needs, patience).
- Movement exists as **trip batches**: a count of people from one cohort making the same trip on the same route, created by the cohort's schedule curve through a fractional accumulator (no randomness needed).
- Batches move through the transport graph and consume real capacity: they stand in queues, board elevator cars up to car capacity, and are split when a car cannot take the whole batch.
- Elevator cars are simulated individually. There are few of them and they are what the player watches.
- Presentation draws a pooled, capped sample of pedestrians from the batches in view. Drawing never affects the simulation.
- People are conserved: every person is in a room or in a batch. A test checks this every stress run.

## Consequences

- Cost scales with rooms and batches, not people.
- Queues, waits and failed trips are measured, not estimated, so the inspector can show real numbers.
- No individual has an identity. Followable named citizens are out of scope for 1.0; a cosmetic "follow this sampled pedestrian" feature remains possible.
- Batch size limits and merge rules need tuning so rush hour does not create thousands of one-person batches.
