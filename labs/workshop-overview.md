# Workshop Overview — TMS AI Engineering Lab

## Purpose

This repository is hands-on training material for **GitHub Copilot CLI and agentic software development**.
It contains a deliberately simplified road **Transportation Management System (TMS)** — Transport Orders, Fleet
Management, Shipment Tracking, Freight Settlement and a Dashboard — built as an ASP.NET Core API, an Angular SPA and a
SQLite database. All data is synthetic; the app runs on `localhost` only and has no authentication.

The code on the main line is the **Phase 1 Shared Core**: a neutral, simple monolith that both workshop tracks start from.
It intentionally avoids advanced patterns (DDD, CQRS/MediatR, event sourcing, outbox, microservices) so later phases can
introduce or discover them.

## Phases

| Phase | Name | Content |
|---|---|---|
| 0 | Environment | Toolchain verification and setup scripts |
| 1 | Shared Core | This baseline: domain, business rules, API, UI, seed data, tests, docs |
| 2 | Greenfield Lab | Branch `lab/greenfield` — architecture design, DDD, spec-driven development, agentic feature implementation |
| 3 | Legacy Lab | Branch `lab/legacy` — codebase discovery, reverse engineering, knowledge base, safe refactoring, bug fixing |
| 4 | AI Engineering Environment | Copilot customization and tooling for the labs |
| 5 | Workshop Validation | End-to-end dry run of the workshop |

## Planned branches

The track branches **do not exist yet**; they will be derived from this baseline in later phases:

- **`lab/greenfield`** — starts from the shared core and is used to design and add new capabilities with a deliberate
  architecture (e.g. DDD, specifications driving agentic implementation).
- **`lab/legacy`** — starts from the shared core and is shaped to resemble an inherited codebase that participants
  must explore, document and change safely.

Both tracks share the same domain and business rules.

## Legacy lab tasks

- [TMS-LEGACY-001 — Codebase Discovery](legacy/TMS-LEGACY-001-codebase-discovery.md)
- [TMS-LEGACY-002 — Reverse Engineering & Knowledge Base](legacy/TMS-LEGACY-002-reverse-engineering-knowledge-base.md)
- [TMS-LEGACY-003 — Agent-Ready Codebase](legacy/TMS-LEGACY-003-agent-ready-codebase.md)
- [TMS-LEGACY-004 — Duplicate Transport Settlement](legacy/TMS-LEGACY-004-duplicate-transport-settlement.md)

## Suggested participant prerequisites

- Windows laptop with PowerShell 7 (scripts also work in Windows PowerShell 5.1).
- .NET SDK 10, Node.js 24 + npm (versions: [technology-versions.md](../docs/development/technology-versions.md)).
- Git, GitHub account with GitHub Copilot access, GitHub Copilot CLI.
- Basic C#/ASP.NET Core and TypeScript/Angular reading skills; familiarity with REST and SQL.
- An editor/IDE (e.g. VS Code or Visual Studio).

## Getting started

Follow the [README](../README.md) quick start and [environment setup](../docs/development/environment-setup.md):
check prerequisites, run the setup script, then start the backend (`http://localhost:5080`) and frontend
(`http://localhost:4200`).
