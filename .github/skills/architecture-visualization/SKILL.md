---
name: architecture-visualization
description: Generates an evidence-based architecture overview with exactly two Mermaid diagrams - backend components (C4 L3) and data flow/persistence - from the real codebase and its documentation, for AS-IS or TO-BE architecture. Use when asked to visualize, diagram, draw or document the architecture, show backend components, or show how data flows and is persisted.
compatibility: Optional - renders SVG only when the Mermaid CLI (mmdc) is already on PATH. Never installs it.
metadata:
  version: "2.0"
---

# Architecture visualization

Produce exactly three files: two Mermaid diagrams and one Markdown overview that explains them.
Accuracy beats completeness: every element shown as existing must be traceable to code, configuration or docs.

## Outputs (fixed)

| File | Content | Mermaid type |
|---|---|---|
| `backend-components.mmd` | Component diagram (C4 L3) of the backend API: entry points, services, persistence gateway, cross-cutting handlers, database | `flowchart LR` |
| `data-flow.mmd` | Data flow: where data originates, how it is transformed and validated, where it is stored, and how persistence failures are translated | `flowchart LR` |
| `architecture-overview.md` | Built from `assets/diagram-template.md`; embeds both diagrams with key points and evidence | – |

Do not generate any other diagram type (system context, container, module dependency, sequence, deployment,
frontend, infrastructure). If the user needs one, say it is out of scope of this skill.

## Workflow

- [ ] 1. **Scope** – Determine whether the view is **AS-IS** (current) or **TO-BE** (proposed). Default: AS-IS.
- [ ] 2. **Gather** – Read `docs/architecture/system-overview.md` and relevant ADRs; they are inputs, not proof.
- [ ] 3. **Verify in code** – Confirm every component, dependency and data step you intend to draw and record
      its evidence (`path:line`). Code wins over docs; record any drift. Primary sources: DI registration and
      middleware (`Program.cs`), controllers, services, `ITmsDbContext`/`TmsDbContext`, EF configurations,
      migrations, seeding, `PersistenceGuard`, exception handling.
- [ ] 4. **Draft** – Read `references/diagram-guidelines.md`, then write both `.mmd` files.
- [ ] 5. **Validate** – Run the [Validation](#validation) checks; fix and re-check until all pass.
- [ ] 6. **Save** – Write the three files to this skill's `output/` directory, overwriting previous versions.
- [ ] 7. **Report** – Short summary in the [Report format](#report-format).

## Output rules

- Directory: `output/` inside this skill's folder (create it if missing). Never write to `assets/`.
- TO-BE: prefix files with `to-be-` (`to-be-backend-components.mmd`, `to-be-data-flow.mmd`,
  `to-be-architecture-overview.md`) and reuse AS-IS ids/names for unchanged elements.
- The Markdown must embed the exact content of both `.mmd` files.
- SVG only if `mmdc` is already available: `mmdc -i output/<name>.mmd -o output/svg/<name>.svg`.
  Never install Mermaid CLI or run it through a package runner that downloads it; report that SVG was skipped.

## Validation

- **Syntax** – Render with `mmdc` when available; otherwise review against the gotchas below. `.mmd` and
  embedded copies are identical.
- **Evidence** – Every node and edge shown as existing has a cited source; unverified elements are marked
  TO-BE/assumed and listed under assumptions.
- **Complexity** – Within the limits in `references/diagram-guidelines.md`.
- **Legibility** – Every node has a name and type/technology; non-obvious edges have a label; legend present.
- **Location** – Only the three expected files are written, all under `output/`.

## Gotchas

- Quote labels containing `()`, `[]`, `{}`, `:`, `/`, `#`, `;` or `@`; use `<br/>` for line breaks.
- `end` as a lowercase node id breaks flowcharts; ids must be unique across nodes and subgraphs.
- Use `flowchart` with the C4 class styles from the guidelines, not native `C4Component` syntax.
- DI-registered implementations and SQLite triggers are easy to miss; check `Program.cs` and migrations.

## Report format

```text
View:   AS-IS | TO-BE
Files:  <three paths under output/>
SVG:    generated | skipped (<reason>)
Drift:  <doc vs code differences, or "none found">
Open:   <assumptions and questions>
```
