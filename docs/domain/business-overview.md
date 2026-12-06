# Business Overview

> Phase 1 — Shared Core. Source of truth: [`docs/planning/phase-01-implementation-plan.md`](../planning/phase-01-implementation-plan.md).

## What is a TMS?

A **Transportation Management System (TMS)** helps a transport company plan, execute and bill the movement of goods.
Typical responsibilities are: accepting transport orders from customers, assigning vehicles from the company's fleet,
tracking shipments on the road, and settling (billing) the freight once delivery is complete.

This repository contains a **deliberately simplified road TMS** used as training material for GitHub Copilot CLI /
agentic development workshops. It is a neutral shared baseline (a simple monolith: ASP.NET Core API + Angular + SQLite),
not a production system. All data is synthetic.

## Business areas and supported processes

### Transport Orders

- Create a transport order (status `Draft`) with customer name, origin, destination, cargo description, cargo weight,
  distance and planned pickup/delivery dates.
- Edit the order — only while it is `Draft`.
- Approve the order (`Draft → Approved`).
- Assign a vehicle to an approved order (`Approved → Assigned`), which creates a vehicle reservation for the planned period.
- Cancel the order before transport starts (`Draft/Approved/Assigned → Cancelled`). This releases any reservation;
  the assigned vehicle stays recorded on the order.
- List orders (newest first, filterable by status) and view details.

### Fleet Management

- Register vehicles (registration number, manufacturer, model, vehicle type, max capacity); new vehicles are `Available`.
- Update vehicle data and manually set status to `Available`, `Maintenance` or `OutOfService`
  (`Reserved` and `InTransit` are managed by the system).
- Find vehicles available for an order, or for a period and a minimum capacity. A vehicle counts as available when:
  - it is not in `Maintenance`/`OutOfService`;
  - it has no overlapping `Active` reservation;
  - its capacity is large enough.

  A `Reserved` or `InTransit` vehicle can therefore be offered for a later, non-overlapping period.
- View a vehicle's reservations.

### Shipment Tracking

- Start a shipment for an assigned order (`Assigned → InTransit`); a `ShipmentStarted` tracking event is recorded.
- Record tracking events while in transit: `VehicleDeparted`, `LocationUpdated`, `ShipmentDelayed`.
- A timestamped `ShipmentDelayed` event creates one persistent `Open` delay alert per transport order. Exact retries
  return the original event, and later delay events do not replace the alert's original source event (BR-011).
- Deliver the shipment (`InTransit → Delivered`); a `ShipmentDelivered` event is recorded, the reservation is completed
  and the vehicle is released. BR-011 defines resolution of its delay alert on delivery; that lifecycle operation is
  not included in ticket 01.
- List shipments and view their chronological event history.

### Freight Settlement

- Create exactly one settlement for a delivered order (`Delivered → Settled`).
- Cost = distance × rate per km (from the request or the freight rate for the vehicle type) + additional charges.
  Currency is always `PLN`.
- List settlements and view details with additional charges.

### Dashboard

- Summary counters: total orders, draft orders, approved orders, active shipments, delivered shipments,
  available vehicles, total transport costs (PLN), and the 5 most recent transport orders.

## Actors

The application has **no authentication or roles**; the actors below are conceptual, used to describe who would perform an action.

| Actor | Typical actions |
|---|---|
| Dispatcher / transport planner | Creates, edits, approves and cancels orders; assigns vehicles; starts shipments |
| Fleet manager | Registers vehicles, updates vehicle data, puts vehicles into maintenance / out of service |
| Driver / tracking operator | Records tracking events and confirms delivery |
| Settlement (billing) clerk | Creates settlements with additional charges |
| Manager | Views the dashboard |
| Customer | Not a system user; appears only as a name on the order |

## Out of scope (Phase 1)

- Authentication, authorization, users and roles.
- Customer, carrier, driver or location master data (no Customer/Carrier/Stop entities).
- Multi-stop routes, route optimization, maps/geolocation, ETA calculation.
- Multiple currencies, taxes, invoicing, payments.
- Integrations (telematics, ERP, EDI), messaging, event bus/outbox.
- DDD tactical patterns, CQRS/MediatR, event sourcing, microservices, modular monolith.
- Docker, cloud deployment; the app runs on `localhost` only.
- The Greenfield/Legacy lab branches — later phases. Copilot customization (agents, skills, instructions) was added
  early; see the root [AGENTS.md](../../AGENTS.md).

See also: [Ubiquitous language](ubiquitous-language.md) · [Business rules](business-rules.md) ·
[Transport lifecycle](transport-lifecycle.md).
