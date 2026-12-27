import { defineConfig } from '@playwright/test';
import fs from 'node:fs';
import path from 'node:path';

// Give it a throwaway demo that is already open (`--throwaway --pages <file>`) to skip the minutes a new one takes.
const isOpen = !!process.env.HUMANS_SCREEN_MANIFEST;
// Also read by the workers, which load this file again.
const list = process.env.HUMANS_SCREEN_MANIFEST ??= path.join(__dirname, 'playwright', '.auth', 'demo.json');

export default defineConfig({
  projects: [
    { name: 'screens', testDir: './screens' },
    { name: 'accounts', testDir: './screens', testMatch: /accounts\.setup\.ts/ },
    {
      name: 'access', dependencies: ['accounts'], testDir: './tests',
      testMatch: /(?:onboarding|teams)\.spec\.ts/,
      grep: /Onboarding review access|can open (?:My Teams|the Create Team form)/,
    },
  ],
  webServer: isOpen ? undefined : {
    // Throwaway: these checks change people, plans and settings.
    command: `dotnet run --project ../Humans.DemoData -v quiet -- --throwaway --pages "${list}"`,
    wait: { stdout: /Open http:/ }, // printed once the list is written
    stdout: 'pipe',
    timeout: 20 * 60_000,
    // Time to take its database with it.
    gracefulShutdown: { signal: 'SIGTERM', timeout: 60_000 },
  },
  workers: 1, // The language switch writes the signed-in person's preference.
  retries: 0,
  timeout: 180_000,
  expect: { timeout: 5_000 },
  reporter: [['list']],
  use: {
    browserName: 'chromium',
    baseURL: fs.existsSync(list) ? JSON.parse(fs.readFileSync(list, 'utf8')).url : undefined,
    locale: 'en-US',
    serviceWorkers: 'block',
    screenshot: 'only-on-failure',
    launchOptions: { args: ['--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE localhost'] },
  },
});
