---
name: retro
description: "Conduct a retrospective on a coding session."
disable-model-invocation: true
---

The user has asked for a **retrospective**. You are suggesting improvements to the coding agent's **environment** to improve future runs.

## Steps

1. Use the `writing-for-agents` skill for the style guide when it is available in the active environment. If it is
   unavailable, follow the repository's existing instructions and conventions instead of invoking an unavailable
   tool.

2. Read the primary sources for the session the user specifies. This may mean searching through session logs on this machine. If the user doesn't specify a session, default to the current one.

3. Look for candidates for improvement in these categories.

- **Navigation**: how easy was it for the agent to find the right files? Are there hidden dependencies between files? Would a **navigation pointer** make it easier? _Use when_ the session took a long time to find a piece of information.
- **Automated checks**: are there automated checks that could catch errors the agent made? Linting, typing, tests, filesystem linters? Read the repo's own check command first (its `package.json`/build-tool `lint`/`check` scripts, its CI workflow), so a check that already exists but sits unwired or silently broken is the finding, not a reinvention. A repo with no **guardrail** (no pre-commit hook and no CI job running its lint/typecheck/test command) is itself a finding: an un-linted repo is a standing missed opportunity, not a neutral default. _Use when_ the agent made a mistake an automated check could have caught, or the repo has no guardrail at all.
- **Coding standards**: should the **reviewer agent** be given a new rule to enforce? Should an existing rule be removed or clarified? Classify the violation first: a **mechanical** one (a fixed syntactic pattern, a banned API, an import shape, a file-location rule) gets a deterministic check, full stop: in this repository usually an xUnit test (for example an architecture test over project references or a reflection-based rule) or a Vitest spec, since there is no linter; a new pre-commit hook or CI job is a proposal for the user. Default to building the check over writing the rule. Reserve written reviewer rules (see "Files" below) for genuine **judgement calls** (cross-file consistency, "matches the surrounding style," anything no guardrail could ever substitute for). _Use when_ the reviewer agent failed to catch a mistake.
- **Global AGENTS.md**: are there any steering instructions that should be moved to coding standards (or automated checks) instead? _Use when_ the AGENTS.md file is particularly large - in the repo OR the user's global scope.
- **Tool economy**: did the agent make expensive tool calls that could be streamlined? Is there any custom tooling (CLI's, MCP's) that is particularly token-inefficient? _Use when_ the agent made an expensive tool call.
- **No-ops**: look for instructions in steering files that don't modify the agent's behavior. _Use when_ the steering files are large and unwieldy.
- **Information access**: look for opportunities to increase the agent's access to information. Teeing dev server logs, readonly access to third-party services. _Use when_ a crucial piece of information was not available to the agent.

4. Present these candidates to the user, in order of severity.

## Reference

### Implementation vs Review

Remember that all work goes through two stages: implementation and review. The implementation agent has the most **context pressure**. They are responsible for exploration, writing code, and debugging failures.

The review agent has the least context pressure - it receives a diff, so no exploration needed. It often does not need to write code or debug.

This means that the review agent should be responsible for imposing coding standards, not the implementation agent.

### Files

Steering files in this repository:

- Root `AGENTS.md`: loaded into every session. It holds universal safety rules, commands, architecture invariants and
  a context map to the nested files. Keep it short; move anything area-specific to a nested file or a doc.
- Nested `AGENTS.md` (`frontend/`, `src/Tms.Infrastructure/`, `tests/`): read on demand through the context map.
- `.github/copilot-instructions.md`: a thin pointer plus agent/skill routing. Never duplicate `AGENTS.md` there.
- `.github/instructions/*.instructions.md`: path-scoped rules (`applyTo`).
- `.github/agents/*.agent.md`: custom agents. Skills live in `.github/skills/` and `.agents/skills/`.
- Review standards: there is no `CODING_STANDARDS.md`. The `code-review` skill lists the sources it uses; propose new
  reviewer rules there (or in the matching nested `AGENTS.md`), not in the root `AGENTS.md`.
- Docs: `docs/domain`, `docs/architecture`, `docs/decisions` are reference files pointed to by the files above. Look
  for existing docs before writing new ones.
- Skills: use skills for procedures (their description goes into the agent's context window) or for user-invoked
  commands. Follow the advice in the `writing-for-agents` skill.

Known baseline gaps (report them only when the session shows a concrete cost): no CI, no lint or format script, no
hooks. The only automated checks are `dotnet build`, `npm run build` and `.\scripts\run-tests.ps1`.
