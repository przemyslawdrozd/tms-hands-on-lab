# ADR-0002: Use Angular for the frontend

- **Status:** Accepted (Phase 1)

## Context
The lab needs a realistic, typed, enterprise-style web UI for five business areas (Transport Orders, Fleet,
Tracking, Settlements, Dashboard) that Copilot can help extend in later phases.

## Decision
Use **Angular 22** (project-local CLI, TypeScript ~6.0) with standalone components, lazy feature routes,
`HttpClient` services per feature, typed interfaces and Reactive Forms. No NgRx and no Angular Material — a small
in-house SCSS UI kit lives in `shared/`. The dev server (`http://localhost:4200`) proxies `/api` and `/health` to the
API at `http://localhost:5080`. Tests run with Vitest (`ng test`).

## Consequences
- Strong typing and opinionated structure fit enterprise participants and agentic code generation.
- Fewer dependencies (no Material/NgRx) keep the baseline small and easy to read.
- Requires Node.js/npm on participant machines.

## Alternatives
- React — less opinionated structure; more choices left to participants.
- Server-rendered Razor/Blazor — single stack, but less representative of typical SPA + API systems.
- Angular Material — richer components but larger dependency surface.
