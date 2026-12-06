import { defineConfig } from '@playwright/test';

// The tests run against the production build and a mocked engine (see e2e/mockEngine.ts), so they need no
// backend. `npm run test:e2e` builds first; set E2E_SKIP_BUILD=1 to reuse an existing build.
export default defineConfig({
	testDir: 'e2e',
	fullyParallel: true,
	forbidOnly: !!process.env.CI,
	retries: process.env.CI ? 1 : 0,
	reporter: process.env.CI ? [['list'], ['html', { open: 'never' }]] : 'list',
	use: {
		baseURL: 'http://localhost:4173',
		viewport: { width: 1400, height: 1000 },
		trace: 'retain-on-failure',
		acceptDownloads: true
	},
	webServer: {
		command: process.env.E2E_SKIP_BUILD
			? 'npm run preview -- --port 4173'
			: 'npm run build && npm run preview -- --port 4173',
		url: 'http://localhost:4173',
		reuseExistingServer: !process.env.CI,
		timeout: 180_000
	}
});
