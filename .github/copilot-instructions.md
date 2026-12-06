# Copilot instructions for TMS AI Engineering Lab

Follow `AGENTS.md` (repository root) and the nested `AGENTS.md` files it lists in its context map. All universal
rules (safety, commands, architecture invariants, definition of done) live there; do not duplicate them here.

## Custom agents (`.github/agents/`)

- `orchestrator` - multi-step changes that need a controlled SDLC; it delegates to the specialists below.
- `tms-domain-analyst` - read-only spec for a feature or bug against the business rules, the lifecycle and the Problem
  Details contract. Use before implementing a feature, changing a rule or fixing a domain bug.
- `tms-test-engineer` - writes and runs tests only (xUnit, WebApplicationFactory, Angular Vitest). Use to reproduce a
  bug, implement a test plan, close test gaps or add characterization tests before refactoring.
- `solution-architect` - architecture analysis, ADRs and AS-IS/TO-BE diagrams.

## Skills (`.github/skills/`)

- `tms-local-dev` - start, check or stop the local backend/frontend and handle database resets safely.
- `architecture-visualization` - generate the two Mermaid architecture diagrams (components and data flow) from code.
