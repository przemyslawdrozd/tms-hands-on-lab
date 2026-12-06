# GF-002 — Planned Vehicle Maintenance Windows

As a fleet manager, I want to schedule maintenance for a vehicle in advance so that dispatchers cannot plan transports
for a vehicle that will be in the workshop.

## Business Requirements

- A fleet manager can schedule a maintenance window for a vehicle with a start, an end and a reason.
- A vehicle must not be assigned to a transport order whose planned period overlaps a scheduled maintenance window.
- A maintenance window must not be scheduled over a period in which the vehicle is already committed to a transport.
- Vehicle availability search must not offer vehicles that are in maintenance during the requested period.
- The rules must hold when a dispatcher and a fleet manager act on the same vehicle at the same time.
- A fleet manager can view the maintenance windows of a vehicle.

## Stretch Goal

A fleet manager can cancel a maintenance window that has not started yet.

Explore the existing codebase in the context of this feature. Identify the architectural decisions it requires and
how it relates to the existing vehicle statuses and reservation rules. Use specialized agents where appropriate.

Do not implement anything yet.
