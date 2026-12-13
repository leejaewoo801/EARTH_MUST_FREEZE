import { defineConfig } from '@playwright/test';
import { env } from 'node:process';

const port = Number(env.PLANNER_E2E_PORT ?? 1421);
const baseURL = `http://127.0.0.1:${port}`;

export default defineConfig({
  testDir: './tests/e2e',
  use: { baseURL, channel: 'msedge', viewport: { width: 1450, height: 920 } },
  webServer: {
    command: `npm run build && npm exec -- vite preview --host 127.0.0.1 --port ${port} --strictPort`,
    port, reuseExistingServer: false, timeout: 45000,
  },
});
