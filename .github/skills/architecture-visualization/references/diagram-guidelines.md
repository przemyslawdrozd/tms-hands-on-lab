# Diagram guidelines

Read this before drafting `backend-components.mmd` and `data-flow.mmd`.

## 1. Backend components (C4 L3)

- Boundary = the backend API container only. Show the browser/SPA and the database as external nodes at the edges.
- Show entry points (controllers, health checks), business services, the persistence gateway
  (`ITmsDbContext`, `PersistenceGuard`, `TmsDbContext`) and cross-cutting handlers that change the flow
  (e.g. exception → Problem Details mapping).
- Group by project/layer with `subgraph` (`Tms.Api`, `Tms.Core`, `Tms.Infrastructure`).
- Leave out methods, DTOs, logging, configuration and framework internals. Collapse similar elements
  (e.g. "5 controllers") when needed to stay within limits.

## 2. Data flow and persistence

- Sources → processes → stores → sinks: e.g. HTTP request, seed data, migrations → validation/business rules
  → EF Core conversions → SQLite (tables, triggers) → error translation → Problem Details response.
- Label edges with the data, not the call (e.g. `"order DTO (JSON)"`, `"UTC DateTime"`, `"constraint error"`).
- Show where business rules (BR-xxx) are enforced only when the evidence is explicit.

## 3. Mermaid conventions

- Node ids: short, lowercase, `snake_case`, stable across revisions. Labels carry the text.
- Label pattern: `"<b>Name</b><br/>[Type: Technology]<br/>Short responsibility"`.
- Edge label pattern: verb + mechanism, e.g. `-- "reads/writes (EF Core)" -->`.
- One statement per line; `classDef`/`class` statements at the end of the file.
- Add `%% Source: <path>` comments for non-obvious evidence.

```mermaid
flowchart LR
    spa(["<b>Angular SPA</b><br/>[External]"])
    ctrl["<b>Controller</b><br/>[Component: ASP.NET Core]"]
    db[("<b>Database</b><br/>[Container: SQLite]")]

    classDef external fill:#999999,stroke:#6b6b6b,color:#fff
    classDef container fill:#438dd5,stroke:#2e6295,color:#fff
    classDef component fill:#85bbf0,stroke:#5d82a8,color:#000
    classDef tobe fill:#fff,stroke:#d9480f,stroke-width:2px,stroke-dasharray:5 5,color:#000
    classDef issue fill:#fff3bf,stroke:#e67700,color:#000
    class spa external
    class ctrl component
    class db container
```

| Edge meaning | Syntax |
|---|---|
| Synchronous call / dependency | `a -- "label" --> b` |
| Runtime-only or dynamic dependency | `a -. "label" .-> b` |
| Path under discussion | `a == "label" ==> b` |

Point edges in the direction of the dependency (caller → callee), not the data return.

## 4. Complexity limits

- At most ~15 nodes and ~20 edges per diagram; at most 2 levels of subgraph nesting.
- Prefer a table in the Markdown for exhaustive mappings (e.g. which controller uses which service).

## 5. AS-IS vs TO-BE

- AS-IS draws only what is verified in code/config; unverifiable doc claims go to drift/open questions.
- TO-BE reuses AS-IS ids/names; new or changed elements get class `tobe`; removed elements are listed in text.
- Link a TO-BE diagram to the ADR or proposal that justifies it.
