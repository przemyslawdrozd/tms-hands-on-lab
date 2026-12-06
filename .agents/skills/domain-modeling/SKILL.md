---
name: domain-modeling
description: Build and sharpen the TMS domain model. Use when discussing domain terminology, editing docs/domain/ubiquitous-language.md, or recording or editing an ADR in docs/decisions.
---

# Domain Modeling

Actively build and sharpen the project's domain model as you design. This is the *active* discipline: challenging terms, inventing edge-case scenarios, and writing the glossary and decisions down the moment they crystallise. (Merely *reading* `docs/domain/ubiquitous-language.md` for vocabulary is not this skill: that's a one-line habit any skill can do. This skill is for when you're changing the model, not just consuming it.)

## Repository-specific conventions

Before creating or editing domain documentation, follow the repository's `AGENTS.md` and inspect its existing
domain and decision documents. In the TMS repository:

- Keep domain terminology in `docs/domain/ubiquitous-language.md`; do not create a root `GLOSSARY.md` unless the
  user explicitly asks for one.
- Record architecture decisions in `docs/decisions/`, following `docs/decisions/README.md` and its next ADR number.
  Do not create `docs/adr/`.
- Business rules live in `docs/domain/business-rules.md` (BR-001..BR-010) and the lifecycle in
  `docs/domain/transport-lifecycle.md`. When a resolved term changes a rule or a transition, flag the needed change to
  those files and to the code; do not edit rule behaviour from this skill alone.
- Respect accepted decisions and repository instructions. Domain modeling here does not authorize introducing DDD
  aggregates, CQRS, repositories, or other patterns the TMS architecture explicitly defers.

## During the session

### Challenge against the existing terminology

When the user uses a term that conflicts with the repository's glossary or equivalent terminology document, call it
out immediately. "The project vocabulary defines 'cancellation' as X, but you seem to mean Y. Which is it?"

### Sharpen fuzzy language

When the user uses vague or overloaded terms, propose a precise canonical term. "You're saying 'account': do you mean the Customer or the User? Those are different things."

### Discuss concrete scenarios

When domain relationships are being discussed, stress-test them with specific scenarios. Invent scenarios that probe edge cases and force the user to be precise about the boundaries between concepts.

### Cross-reference with code

When the user states how something works, check whether the code agrees. If you find a contradiction, surface it: "Your code cancels entire Orders, but you just said partial cancellation is possible. Which is right?"

### Update the project's domain vocabulary inline

When a term is resolved, update `docs/domain/ubiquitous-language.md` right there, using its existing table format
(Term | Meaning | Implementation). Don't batch these up.

Keep the Implementation column to a short mapping (entity, field or "not an entity"). Do not treat the document as a
spec, a scratch pad, or a place for implementation decisions.

### Offer ADRs sparingly

Only offer to create an ADR when all three are true:

1. **Hard to reverse**: the cost of changing your mind later is meaningful
2. **Surprising without context**: a future reader will wonder "why did they do it this way?"
3. **The result of a real trade-off**: there were genuine alternatives and you picked one for specific reasons

If any of the three is missing, skip the ADR. Write it in `docs/decisions/` in the short format of
`docs/decisions/README.md`, with the next free number.
