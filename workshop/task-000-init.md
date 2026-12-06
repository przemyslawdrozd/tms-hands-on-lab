# TASK-000 — Initialize the workshop environment

Prepare and verify this repository on a participant's Windows machine so that the TMS backend, frontend, tests and
the Copilot customizations work before the first workshop task.

Run it from the repository root in Copilot CLI, for example: `Execute workshop/task-000-init.md`.

## Rules

- Follow the root `AGENTS.md`. Do not modify application code, tests, docs or Copilot configuration.
- Never install or upgrade system tools (.NET SDK, Node.js, Git, SQLite) yourself. Show the exact command and let the
  participant run it, or ask for explicit confirmation first.
- Never change the persistent execution policy, PATH, Git, npm or NuGet configuration. Use process scope only, for
  example `pwsh -ExecutionPolicy Bypass -File <script>`.
- Never reset or delete `src/Tms.Api/App_Data/tms-lab.db` without explicit confirmation.
- Never run `git init`, `git commit` or `git push`.
- Report real command output. Do not mark a step as passed without evidence.
- Stop at each **Gate** until the participant answers.

## Step 1 — Repository check

1. Confirm the working directory is the repository root (`Tms.slnx`, `AGENTS.md`, `scripts/` exist).
2. Run `git --no-pager status --short` and report local changes without touching them.

## Step 2 — Prerequisites (read-only)

1. Run `.\scripts\check-prerequisites.ps1`. It installs nothing and exits with 1 when a required tool is missing.
2. Report the table: Windows, PowerShell, Git, .NET SDK (`global.json`), ASP.NET Core runtime, `dotnet-ef` (local
   tool), Node.js, npm, plus the optional tools.
3. Interpret the statuses:
   - `READY` / `UPDATE RECOMMENDED`: continue.
   - `RESTART REQUIRED`: the tool is installed but this session's PATH is stale. Tell the participant to restart the
     terminal and Copilot CLI, then run this task again.
   - `MISSING` / `INCOMPATIBLE`: list the "Recommended actions" from the script output.
   - `dotnet-ef` `MISSING` alone is not blocking; Step 4 restores it.

**Gate 1:** if a required tool is missing, recommend `.\scripts\setup-environment.ps1 -WhatIf` (preview) and then
`.\scripts\setup-environment.ps1` run by the participant in their own terminal (it asks `[y/N]` per install). Wait for
the participant, then re-run Step 2. Do not continue while a required tool is not ready.

## Step 3 — Copilot customizations

1. `copilot instruction list`: expect `AGENTS.md`, `.github/copilot-instructions.md` and
   `architecture.instructions.md`.
2. `copilot skill list`: expect the project skills `tms-local-dev`, `architecture-visualization`, `code-review`,
   `domain-modeling`, `grilling`, `grill-with-docs`, `to-spec`, `to-tickets`, `implement-spec`, `retro`.
3. List `.github/agents/*.agent.md`: expect `orchestrator`, `solution-architect`, `tms-domain-analyst`,
   `tms-test-engineer`, `backend-developer`, `frontend-developer`.
4. Report anything missing. If a model named in an agent's frontmatter is not available to the participant, report
   it; do not edit the agent.

## Step 4 — Project setup

1. Run `.\scripts\setup.ps1` (allow several minutes). It restores local .NET tools, NuGet packages, runs `npm ci` in
   `frontend/` and initializes the database with `--init-db`. It is safe to repeat; seeding is idempotent and does not
   reset existing data.
2. `npm ci` warnings about install scripts or deprecated packages are harmless; only a non-zero exit is a failure.
3. Confirm `src/Tms.Api/App_Data/tms-lab.db` exists.

## Step 5 — Build and tests

1. `dotnet build Tms.slnx`.
2. `cd frontend; npm run build`.
3. `.\scripts\run-tests.ps1` and report passed, failed and skipped counts per suite. Tests never use `tms-lab.db`.

## Step 6 — Run the application

Use the `tms-local-dev` skill:

1. Check whether ports 5080 and 4200 already respond; do not start duplicates.
2. Start the backend (`.\scripts\start-backend.ps1`) as a background task and wait for
   `http://localhost:5080/health` to return `Healthy`.
3. Start the frontend (`.\scripts\start-frontend.ps1`) as a background task and wait for `http://localhost:4200/` to
   return HTTP 200.
4. Smoke test: `http://localhost:5080/api/transport-orders` returns a non-empty list (20 orders on a fresh database),
   `http://localhost:5080/api/dashboard/summary` and `http://localhost:5080/openapi/v1.json` respond.

**Gate 2:** ask whether to keep both servers running or stop them now (stop only the tasks you started).

## Troubleshooting

Use the troubleshooting tables in `docs/getting-started.md` (section 8) and `docs/development/environment-setup.md`
(section 8) before improvising. Common cases: stale PATH after an install, ports 5080/4200 already in use (identify
the process and ask before stopping it), execution policy, unsupported Node.js version. The ports are fixed: the dev
proxy targets 5080 and CORS allows only 4200.

## Report

Finish with:

| Area | Status (OK / ACTION NEEDED / FAILED) | Evidence |
|---|---|---|
| Prerequisites | | |
| Copilot customizations | | |
| Setup (`setup.ps1`) | | |
| Build | | |
| Tests | | |
| Backend `/health` | | |
| Frontend `:4200` | | |

Then list the actions the participant must still take, in order. The environment is ready only when every row is
`OK`.
