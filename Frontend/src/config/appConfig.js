/**
 * Centralized frontend runtime configuration.
 * Reads safe Vite environment variables (VITE_*) without hardcoding secrets.
 */
const rawBaseUrl = (import.meta.env.VITE_API_BASE_URL || "").trim().replace(/\/+$/, "");
const normalizedBaseUrl = rawBaseUrl.replace(/\/api\/v1$/i, "");
const sameOriginApi = rawBaseUrl.startsWith("/");

export const appConfig = {
  appName: "Travelio",
  regionScope: ["cairo-giza", "luxor", "aswan"],
  apiBaseUrl: normalizedBaseUrl,
  useCookieAuth: import.meta.env.VITE_AUTH_MODE === "cookie" && sameOriginApi,
  dataMode: import.meta.env.VITE_DATA_MODE === "mock" ? "mock" : "api",
  apiTimeoutMs: Number(import.meta.env.VITE_API_TIMEOUT_MS) || 15000,
  egpPerUsdEstimate: 48,
  isBackendConfigured() {
    return this.dataMode === "api" && (Boolean(this.apiBaseUrl) || sameOriginApi);
  },
};
