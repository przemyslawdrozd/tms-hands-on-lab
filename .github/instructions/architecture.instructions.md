---
applyTo: "docs/decisions/**"
---

# Project Standards

> These are target-state (TO-BE) standards for architecture proposals and future phases (e.g. lab/greenfield).
> The current implementation is deliberately a layered monolith without DDD/CQRS and without repositories. Do not
> describe these patterns as implemented, and do not apply them to existing code without an accepted ADR.

## Architecture

- Use Modular Monolith architecture.
- Follow Domain-Driven Design principles.
- Preserve module boundaries.
- Use CQRS for business operations.

## Technology

- Backend: C# and .NET 10.
- Frontend: Angular.
- Persistence: EF Core.

## Quality

- Every new business rule requires tests.
- Do not introduce unnecessary dependencies.
- Preserve backward compatibility.
