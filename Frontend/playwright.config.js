// @ts-check
import { defineConfig, devices } from "@playwright/test";

const frontendUrl = "http://127.0.0.1:5174";
const testApiUrl = "http://127.0.0.1:5001";

export default defineConfig({
  testDir: "./tests",
  fullyParallel: true,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 2 : 0,
  workers: 1,
  reporter: "html",
  use: {
    baseURL: frontendUrl,
    trace: "on-first-retry",
  },
  projects: [
    { name: "chromium", use: { ...devices["Desktop Chrome"] } },
    { name: "firefox", use: { ...devices["Desktop Firefox"] } },
    { name: "webkit", use: { ...devices["Desktop Safari"] } },
  ],
  webServer: [
    {
      command:
        "dotnet run --configuration Release --project ..\\tests\\Travelio.PlaywrightTestHost\\Travelio.PlaywrightTestHost.csproj --no-launch-profile -- --urls http://127.0.0.1:5001",
      url: `${testApiUrl}/_test/health`,
      reuseExistingServer: false,
      timeout: 120_000,
    },
    {
      command: "npm run dev -- --host 127.0.0.1 --port 5174 --strictPort",
      url: frontendUrl,
      reuseExistingServer: false,
      timeout: 30_000,
      env: {
        VITE_API_BASE_URL: testApiUrl,
        VITE_DATA_MODE: "api",
      },
    },
  ],
});
