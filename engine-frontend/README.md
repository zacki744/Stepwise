# Stepwise frontend

SvelteKit (Svelte 5, Tailwind v4, TypeScript). It knows nothing about individual operations: everything comes
from `GET /operations` and the WebSocket protocol of the engine. Design notes: [docs/FRONTEND-STYLE.md](../docs/FRONTEND-STYLE.md).

```sh
npm install
npm run dev          # http://localhost:5173, expects the engine at http://localhost:5053 (change it in the sidebar)
```

## Checks

```sh
npm run lint         # Prettier and ESLint
npm run check        # svelte-check
npm test             # Vitest: layouts, highlights, forms, history, results
npm run test:e2e     # Playwright against the production build and a mocked engine (needs: npx playwright install chromium)
```

The end-to-end tests do not need the backend. `e2e/mockEngine.ts` answers `/operations` and the WebSocket messages,
so a flow can be changed by editing the script of an operation. `E2E_SKIP_BUILD=1` reuses an existing build.

All of these run in the `frontend` job of `.github/workflows/ci.yml`.
