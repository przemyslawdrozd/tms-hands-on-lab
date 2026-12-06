# {{System name}} – Architecture overview

| Field | Value |
|---|---|
| View | AS-IS / TO-BE |
| Generated | {{YYYY-MM-DD}} |
| Based on | {{commit/branch, docs consulted}} |

## Legend

| Notation | Meaning |
|---|---|
| Solid arrow | Synchronous call or compile-time dependency (points to the dependency) |
| Dotted arrow | Runtime-only or dynamic dependency |
| Thick arrow | Path under discussion |
| Dashed orange border | Proposed (TO-BE) element |
| Yellow fill | Element with a finding (debt, drift, risk) |

<!-- Remove rows that are not used in any diagram below. -->

## 1. Backend components – {{AS-IS | TO-BE}}

**Purpose:** {{one sentence}} · **Level:** C4 L3 · **Source file:** `backend-components.mmd`

```mermaid
{{paste the exact content of backend-components.mmd}}
```

**Key points**

- {{2–5 bullets}}

**Evidence**

| Element / dependency | Source |
|---|---|
| {{element}} | `{{path:line}}` |

## 2. Data flow and persistence – {{AS-IS | TO-BE}}

**Purpose:** {{one sentence}} · **Level:** Data flow · **Source file:** `data-flow.mmd`

```mermaid
{{paste the exact content of data-flow.mmd}}
```

**Key points**

- {{2–5 bullets}}

**Evidence**

| Element / data step | Source |
|---|---|
| {{element}} | `{{path:line}}` |

## Findings

### Documentation drift

- {{difference between docs and code, or "None found"}}

### Architectural observations

- {{layer violations, hotspots, risks – facts only, with evidence}}

## Assumptions and open questions

- {{anything not verifiable in code; never drawn as existing}}
