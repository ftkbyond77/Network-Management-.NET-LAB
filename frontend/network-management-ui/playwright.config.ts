import { defineConfig } from '@playwright/test';

/**
 * Needs a running platform: BASE_URL, or the development server by default.
 * E2E_SEND_TRAFFIC=1 sends test traffic. Only for an empty platform that is deleted
 * afterwards: on yours, the tests must not mix invented numbers with real ones.
 * Uses Edge, which Windows already has. CI sets BROWSER_CHANNEL=chromium.
 */
export default defineConfig({
  testDir: 'e2e',
  outputDir: 'test-results',
  fullyParallel: true,
  workers: 3,
  timeout: 45_000,
  reporter: [['list'], ['junit', { outputFile: 'test-results/e2e.xml' }]],
  use: {
    baseURL: process.env['BASE_URL'] ?? 'http://localhost:4200',
    // The platform makes its own certificate.
    ignoreHTTPSErrors: true,
    channel: process.env['BROWSER_CHANNEL'] ?? 'msedge',
    viewport: { width: 1440, height: 900 },
    screenshot: 'only-on-failure',
  },
  projects: [
    { name: 'sign-in', testMatch: 'sign-in.setup.ts' },
    { name: 'pages', testMatch: '*.spec.ts', dependencies: ['sign-in'], use: { storageState: 'test-results/session.json' } },
  ],
});
