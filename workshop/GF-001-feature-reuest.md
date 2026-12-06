# GF-001 — Transport Delay Alerts

As a transport dispatcher, I want to receive alerts about delayed shipments so that I can react quickly to delivery disruptions.

## Business Requirements

- Registering a `ShipmentDelayed` event should automatically create an alert.
- An alert must be associated with its transport and source event.
- An alert must contain a description, date and status.
- Reprocessing the same event must not create duplicate alerts.
- A dispatcher must be able to view active alerts.

## Stretch Goal

A dispatcher can acknowledge an alert, changing its status from `Open` to `Acknowledged`.

Explore the existing codebase in the context of this feature. Use specialized agents where appropriate.

Do not implement anything yet.