Also follow the root AGENTS.md.

# Frontend (Angular app)

## Stack
- Angular 22 standalone components, signals, `inject()`, Reactive Forms, `ChangeDetectionStrategy.OnPush` on every component.
- Zoneless: there is no zone.js and no zone polyfill, and `app.config.ts` provides only router, `HttpClient` and the error interceptor.
- No NgRx and no Angular Material. UI comes from the in-house SCSS kit in `src/app/shared/styles` (`_tokens.scss`, `_ui-kit.scss`); reuse its tokens and classes.
- Components are a `.ts` file plus a `.html` template next to it (`.scss` only for `layout/shell`).

## Layout (`src/app`)
- `core/api` — HTTP services, `core/errors` — `ApiError` and `errorInterceptor`, `core/models` — DTO types, `core/notifications` — toasts, `core/utils` — pure helpers (`money.ts`, `date.ts`, `form-utils.ts`).
- `features/<area>` — `dashboard`, `fleet`, `settlements`, `tracking`, `transport-orders`. New screens go here, with a `<area>.routes.ts` loaded lazily from `app.routes.ts`.
- `shared` — reusable components, pipes and styles. `layout` — shell. Avoid new cross-feature imports; move shared code to `shared` or `core`. The one existing exception is the lazy-loaded `settlements/settlement-form` route in `transport-orders.routes.ts`.

## Conventions
- Route parameters are bound with `input.required<T>()` (`withComponentInputBinding` is enabled). Do not read `ActivatedRoute`.
- Make API calls only in `core/api/*.service.ts`, building URLs with `apiUrl()` from `api-url.ts` using relative paths. Dev traffic goes through `proxy.conf.json` (`/api`, `/health` to `localhost:5080`). Never hard-code a backend origin.
- `core/models` mirrors the backend C# DTOs: camelCase properties and string enums. When a backend contract changes, update the models in the same change.
- `errorInterceptor` turns every failure into `ApiError`. Network errors (status 0) and 5xx get a global toast. Features own 4xx presentation (`ruleId`, field errors, inline messages), so do not add a second global handler.
- `previewSettlement` in `features/settlements/settlement-preview.ts` mirrors the backend settlement formula, using `roundMoney` from `core/utils/money.ts`. Keep it aligned with the backend, which is authoritative; never use the preview as the final value.

## Testing
- Vitest runs through `ng test`. Put each `*.spec.ts` next to its source file.
- Use `testProviders()` from `src/app/testing.ts` (router, real interceptor, `provideHttpClientTesting`) and `HttpTestingController` to stub HTTP. Build fixtures with `testing-data.ts` (`makeOrder(overrides)`); add new builders there.

## Commands (run in `frontend/`)
- `npm ci` — install dependencies. `npm start` — dev server on 4200 (start the backend first). `npm run build` — production build.
- `npm run test:ci` — full suite once.
- `npm run test:ci -- --include=src/app/features/dashboard/dashboard.spec.ts` — one spec file.
- `npm run test:ci -- --filter="^Dashboard"` — tests by name.

## Formatting
- Follow `.prettierrc` (printWidth 100, single quotes) and `.editorconfig` (2-space indent, final newline). There is no format or lint script; do not add one.
