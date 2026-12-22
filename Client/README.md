# Client

The MediSharp web frontend: Vue 3, Vite, TypeScript, Pinia, Vue Router and Tailwind CSS.

For setting up the whole project (database, API, Docker, deployment), see the [main README](../README.MD).

## Getting started

Requires Node.js 24 (see `.nvmrc`).

```sh
npm install
npm run dev
```

The app runs at <http://localhost:5173>. Start the API too (`dotnet run --launch-profile https` in `Server/`), otherwise every API call fails.

## How the client reaches the API

The client needs no `.env` file. It always calls `/api/...` on its own address:

- In development, Vite forwards `/api` to `https://localhost:7004` (the `proxy` in `vite.config.ts`).
- In production, nginx forwards `/api` to the server container (`nginx.conf`).

If your API runs on another address, set `API_URL` when you start the client:

```sh
# bash
API_URL=http://localhost:5174 npm run dev
# PowerShell
$env:API_URL = "http://localhost:5174"; npm run dev
```

Do not set `VITE_API_URL`. It makes the browser call the API directly, which bypasses the proxy and fails on CORS.

## Commands

| Command                   | What it does                                                                |
| ------------------------- | --------------------------------------------------------------------------- |
| `npm run dev`             | Start the dev server with hot reload on port 5173                           |
| `npm run build`           | Type-check and build for production into `dist/`                            |
| `npm run build-only`      | Build without the type check                                                |
| `npm run type-check`      | Type-check only, with `vue-tsc`                                             |
| `npm run preview`         | Serve the built app from `dist/` on port 4173                               |
| `npm run test:unit`       | Run the unit tests with Vitest in watch mode                                |
| `npm run test:ci`         | Run the unit tests once                                                     |
| `npm run test:coverage`   | Run the unit tests once with a coverage report in `coverage/`               |
| `npm run test:lighthouse` | Run Lighthouse on every route, reports in `lighthouse-reports/` (build first) |
| `npm run test:a11y`       | Run axe accessibility checks on every route, reports in `a11y-reports/` (build first) |
| `npm run lint`            | Lint with oxlint and ESLint and fix what can be fixed                       |
| `npm run format`          | Format `src/` with Prettier                                                 |
| `npm run check`           | Lint and format check without fixing, the same as CI                        |

Before you push, run `npm run check`, `npm run type-check` and `npm run test:ci`. CI runs the same checks.

`test:lighthouse` and `test:a11y` test the built app and start their own preview server on port 4173, so run `npm run build` first and keep that port free. Both use your installed Google Chrome. The pages to test come from `src/router/routes.ts`, so a new route is tested automatically. The Lighthouse thresholds are in `lighthouserc.cjs`, the coverage settings in `vitest.config.ts`.

Most pages need a login, so both checks log in first, per page, with a seed user of the role the route needs (`e2e/auth.ts`). They read the 2FA code from the email file the API writes, like the end-to-end tests do. So before you run them locally, start the API with the `Tests` launch profile (Development seed users, emails in `Server/bin/test-mails`) and point the preview server at it: `API_URL=https://localhost:5071`. Another mail folder can be set with `MAIL_PICKUP_DIR`. CI does the same in the `client (Lighthouse & axe)` job.

## Folder structure

| Folder                 | Contents                                                |
| ---------------------- | ------------------------------------------------------- |
| `src/views/`           | One component per page, grouped by feature              |
| `src/components/`      | Reusable components (layout, form elements, icons)      |
| `src/composables/`     | Reusable logic, such as the API helpers and `useForm`   |
| `src/services/`        | The axios instance (`api.ts`) and the API calls per part |
| `src/stores/`          | Pinia stores                                            |
| `src/router/`          | The routes of the app                                   |
| `src/types/`           | Shared TypeScript types                                 |
| `src/utils/`           | Small helpers without state                             |
| `e2e/`                 | Scripts for the Lighthouse and accessibility checks     |

Unit tests live next to the code in `__tests__` folders.

## Recommended editor setup

[VS Code](https://code.visualstudio.com/) with the extensions from `.vscode/extensions.json`, including [Vue (Official)](https://marketplace.visualstudio.com/items?itemName=Vue.volar).
