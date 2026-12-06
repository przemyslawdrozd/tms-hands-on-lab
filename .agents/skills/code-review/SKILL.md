---
name: code-review
description: "Review changes since a fixed point along two axes: Standards (does the code follow this repo's documented coding standards?) and Spec (does the code match the available originating issue/spec?). Use when the user wants to review a branch, PR, work-in-progress changes, or asks to \"review since X\"."
---

Two-axis review of the changes since a fixed point the user supplies:

- **Standards**: does the code conform to this repo's documented coding standards?
- **Spec**: does the code faithfully implement the originating issue / spec?

Assess both axes independently and report them side by side. Follow repository-specific delegation rules; direct review is appropriate for small diffs.

Use an issue tracker only when this repository has one configured and available. A tracker is not required for a
review; do not ask the user to configure one just to review local changes.

## Process

### 1. Pin the fixed point

Whatever the user said is the fixed point (a commit SHA, branch name, tag, `main`, `HEAD~5`, etc.). If they didn't specify one, default to `HEAD`: agents never commit in this repository, so the work under review is the uncommitted (staged and unstaged) change. Ask only when the request suggests another point.

The diff is `git diff --merge-base <fixed-point>` plus the untracked files (`git ls-files --others --exclude-standard`). List the commits with `git log <fixed-point>..HEAD --oneline`.

Before going further, confirm the fixed point resolves (`git rev-parse <fixed-point>`) and the diff is non-empty. A bad ref or empty diff should fail here, not inside two parallel sub-agents.

### 2. Identify the spec source

Look for the originating spec, in this order:

1. A path the user passed as an argument.
2. A local spec from `/to-spec`: `.scratch/<feature-slug>/spec.md` and its `issues/`, matching the feature.
3. A `tms-domain-analyst` specification present in the conversation.
4. Issue references in the commit messages (`#123`, `Closes #45`), fetched only when a configured tracker is available.
5. If nothing is found, ask the user where the spec is using the available question tool. If there is no spec, skip the Spec axis and report "no spec available".

### 3. Identify the standards sources

The standards sources in this repository (there is no `CODING_STANDARDS.md` or `CONTRIBUTING.md`):

- Root `AGENTS.md`: its "Architecture invariants" and "Safety" sections are hard standards.
- The nested `AGENTS.md` for every touched area: `frontend/`, `src/Tms.Infrastructure/`, `tests/`.
- Accepted ADRs in `docs/decisions/`.
- `docs/domain/business-rules.md` for rule IDs and rule behaviour.
- `.editorconfig` and `frontend/.prettierrc`.

`.github/instructions/architecture.instructions.md` describes TO-BE target standards. Never report a diff as violating it when the diff follows the accepted ADRs.

On top of whatever the repo documents, the Standards axis always carries the **smell baseline** below: a fixed set of Fowler code smells (_Refactoring_, ch.3) that applies even when a repo documents nothing. Three rules bind it:

- **The repo overrides.** A documented repo standard always wins; where it endorses something the baseline would flag, suppress the smell.
- **Always a judgement call.** Each smell is a labelled heuristic ("possible Feature Envy"), never a hard violation. Like any standard here, skip anything tooling already enforces.
- **Known TMS overrides.** Do not flag these deliberate patterns:
  - **Primitive Obsession** on fields that `docs/domain/ubiquitous-language.md` documents as plain values rather than entities: customer name, origin, destination, cargo.
  - **Middle Man** for thin controllers that delegate to services, or the missing repository layer (ADR-0006).
  - **Feature Envy** in `DtoMapper`.
  - Missing DDD aggregates, CQRS or MediatR (ADR-0004).

Each smell reads *what it is* → *how to fix*; match it against the diff:

- **Mysterious Name**: a function, variable, or type whose name doesn't reveal what it does or holds. → rename it; if no honest name comes, the design's murky.
- **Duplicated Code**: the same logic shape appears in more than one hunk or file in the change. → extract the shared shape, call it from both.
- **Feature Envy**: a method that reaches into another object's data more than its own. → move the method onto the data it envies.
- **Data Clumps**: the same few fields or params keep travelling together (a type wanting to be born). → bundle them into one type, pass that.
- **Primitive Obsession**: a primitive or string standing in for a domain concept that deserves its own type. → give the concept its own small type.
- **Repeated Switches**: the same `switch`/`if`-cascade on the same type recurs across the change. → replace with polymorphism, or one map both sites share.
- **Shotgun Surgery**: one logical change forces scattered edits across many files in the diff. → gather what changes together into one module.
- **Divergent Change**: one file or module is edited for several unrelated reasons. → split so each module changes for one reason.
- **Speculative Generality**: abstraction, parameters, or hooks added for needs the spec doesn't have. → delete it; inline back until a real need shows.
- **Message Chains**: long `a.b().c().d()` navigation the caller shouldn't depend on. → hide the walk behind one method on the first object.
- **Middle Man**: a class or function that mostly just delegates onward. → cut it, call the real target direct.
- **Refused Bequest**: a subclass or implementer that ignores or overrides most of what it inherits. → drop the inheritance, use composition.

### 4. Run the two review axes

Follow the repository's agent and delegation instructions. For a small diff whose evidence fits a direct review,
review both axes yourself. Use separate parallel sub-agents only when the diff is substantial and the independent
axes benefit from separate context; the built-in read-only `code-review` agent is a suitable sub-agent for either
axis. Do not require a tracker for either axis.

When delegation is appropriate, the **Standards sub-agent prompt** should include:

- Both diff commands and the commit list.
- The list of standards-source files you found in step 3, **plus the smell baseline from step 3** pasted in full (the sub-agent has no other access to it).
- The brief: "Report, per file/hunk where relevant, (a) every place the diff violates a documented standard: cite the standard (file + the rule); and (b) any baseline smell you spot: name it and quote the hunk. Distinguish hard violations from judgement calls: documented-standard breaches can be hard, but baseline smells are always judgement calls, and a documented repo standard overrides the baseline. Skip anything tooling enforces. Under 400 words."

When delegation is appropriate and a spec exists, the **Spec sub-agent prompt** should include:

- Both diff commands and the commit list.
- The path or fetched contents of the spec.
- The brief: "Report: (a) requirements the spec asked for that are missing or partial; (b) behaviour in the diff that wasn't asked for (scope creep); (c) requirements that look implemented but where the implementation looks wrong. Quote the spec line for each finding. Under 400 words."

If the spec is missing, skip the Spec axis and note "no spec available" in the final report. Do not block the review
or require tracker setup.

### 5. Aggregate

Present the two reports under `## Standards` and `## Spec` headings, verbatim or lightly cleaned. Do **not** merge or rerank findings, because the two axes are deliberately separate (see _Why two axes_).

End with a one-line summary: total findings per axis, and the worst issue _within each axis_ (if any). Don't pick a single winner across axes: that's the reranking the separation exists to prevent.

## Why two axes

A change can pass one axis and fail the other:

- Code that follows every standard but implements the wrong thing → **Standards pass, Spec fail.**
- Code that does exactly what the issue asked but breaks the project's conventions → **Spec pass, Standards fail.**

Reporting them separately stops one axis from masking the other.
