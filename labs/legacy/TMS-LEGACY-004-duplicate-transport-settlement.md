# TMS-LEGACY-004 — Duplicate Transport Settlement

## Problem description

The finance department has reported that some completed transport orders can be settled more than once.

This may result in inconsistent financial records and duplicate settlement operations.

## Expected behavior

- A delivered transport order can be successfully settled once.
- Subsequent settlement attempts must be rejected.
- Existing settlement data must remain unchanged.
- Other transport order workflows must continue to work as before.

## Constraints

- Preserve existing application architecture.
- Maintain compatibility with existing API consumers.
- Avoid unrelated refactoring.
- Provide automated regression tests.

## Definition of Done

- Root cause identified and documented.
- Bug reproduced by an automated test.
- Minimal corrective change implemented.
- Relevant regression tests executed.
- Changes independently reviewed.

## References

- [Getting started](../../docs/getting-started.md) — running the backend, frontend and tests locally
- Sample API requests: `src/Tms.Api/Tms.Api.http`
