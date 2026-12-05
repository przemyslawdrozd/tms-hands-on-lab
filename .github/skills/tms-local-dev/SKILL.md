---
name: tms-local-dev
description: Start, check, or stop the local TMS backend and frontend, and safely handle local database resets.
---

# TMS local development

Use this skill when asked to start, check, restart, or stop the local TMS applications.
The repository is Windows-based and provides PowerShell scripts for these tasks.

## Start

- Check whether the backend on port 5080 and frontend on port 4200 are already responding before starting anything; do not launch duplicate servers.
- If needed, start the backend with `.\scripts\start-backend.ps1` in a detached background shell. Wait for `http://localhost:5080/health` to return HTTP 200 with a healthy database.
- Then, if needed, start the frontend with `.\scripts\start-frontend.ps1` in a detached background shell. Verify `http://localhost:4200/` returns HTTP 200.
- Keep each server's background task available for log inspection and stopping. Report the URLs, health results, and any task identifiers. If startup or health checks fail, inspect that task's output and report the failure; do not silently claim success.

## Check status

- Request `http://localhost:5080/health` and `http://localhost:4200/`.
- Report each endpoint's actual response. If an endpoint is unavailable, inspect the corresponding background task's output when available; do not start another server unless the existing one is confirmed stopped or failed.
- Use `/tasks` to inspect background shell output and identify the exact task to stop.

## Stop

- Use `/tasks` to stop only the background shell task that launched the requested server, then verify its port is no longer listening.
- If the port belongs to a process that is not one of these background tasks, identify it and ask before stopping it. Do not kill an unidentified process.

## Database reset

- A reset permanently deletes local TMS data. Before running it, explain that impact and ask for explicit confirmation.
- After confirmation, run `.\scripts\reset-database.ps1` without `-Force` so its own typed `RESET` confirmation remains enabled. Do not reset the database as part of starting, checking, or stopping the applications.
