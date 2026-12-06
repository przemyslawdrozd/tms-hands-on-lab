# TMS AI Engineering Lab — Frontend (Phase 1 Shared Core)

Angular 22 standalone app (no Angular Material; small SCSS UI kit in `src/app/shared/styles`).
The API contract mirrors the backend DTOs in `../src/Tms.Core/DTOs` (TypeScript models in `src/app/core/models`).

## Commands (project-local tools only)

| Command | Purpose |
|---|---|
| `npm ci` | Install exact dependencies from `package-lock.json` |
| `npm start` | Dev server on http://localhost:4200; `/api` and `/health` are proxied to http://localhost:5080 (`proxy.conf.json`) |
| `npm run build` | Production build to `dist/frontend` |
| `npm test` | Vitest in watch mode (`ng test`) |
| `npm run test:ci` | Single test run (`ng test --watch=false`) |

`src/environments/environment*.ts` set `apiBaseUrl: ''` (same origin / dev proxy).

## Structure

```text
src/app/
  core/       api services (HttpClient per resource), models (DTOs, enums), ApiError + HTTP error
              interceptor (ProblemDetails incl. ruleId), notification (toast) service, utils (money, dates, forms)
  shared/     status badge, loading, error state, toast container, not-found page, humanize pipe, SCSS UI kit
  layout/     shell: header, sidebar navigation, main area
  features/   dashboard, transport-orders, fleet, tracking, settlements (lazy routes)
```

## Routes

`/dashboard`, `/transport-orders` (`?status=`), `/transport-orders/new`, `/transport-orders/:id`,
`/transport-orders/:id/edit`, `/transport-orders/:id/settle`, `/fleet` (`?status=`, includes availability check),
`/fleet/new`, `/fleet/:id`, `/fleet/:id/edit`, `/tracking` (`?status=InTransit|Delivered|All`, default InTransit),
`/tracking/:id`, `/settlements`, `/settlements/:id`.

## Error handling

The interceptor converts every HTTP failure into an `ApiError` (title, detail, `ruleId`, field `errors`).
Network failures and 5xx responses raise a global toast; 4xx errors are shown in context (inline alert,
field errors mapped onto form controls, error toast). Client-side validation mirrors the backend date and positive-value checks, but the
backend remains the source of truth.
