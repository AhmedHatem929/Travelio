import { appConfig } from "../../config/appConfig.js";
import { readStorage, removeStorage, STORAGE_KEYS, writeStorage } from "../storage/storageService.js";

export class ApiError extends Error {
  constructor(message, status, payload = null, validationErrors = null, retryAfterSeconds = null) {
    super(message);
    this.name = "ApiError";
    this.status = status;
    this.payload = payload;
    this.validationErrors = validationErrors;
    this.retryAfterSeconds = retryAfterSeconds;
  }
}

const sessionListeners = new Set();
let activeRefreshPromise = null;
let cookieAuthSession = null;
let csrfRequestToken = null;
let csrfRequestPromise = null;

export function resetCsrfRequestToken() {
  csrfRequestToken = null;
  csrfRequestPromise = null;
}

if (appConfig.useCookieAuth) {
  removeStorage(STORAGE_KEYS.authSession);
}

export function getAuthSession() {
  if (appConfig.useCookieAuth) return cookieAuthSession;
  return readStorage(STORAGE_KEYS.authSession, null);
}

export function setAuthSession(session) {
  if (appConfig.useCookieAuth) {
    cookieAuthSession = session;
  } else if (session) {
    writeStorage(STORAGE_KEYS.authSession, session);
  } else {
    removeStorage(STORAGE_KEYS.authSession);
  }
  sessionListeners.forEach((listener) => listener(session));
}

export function hasAuthenticatedSession() {
  const session = getAuthSession();
  return appConfig.useCookieAuth
    ? Boolean(session?.user?.userId)
    : Boolean(session?.accessToken);
}

export function subscribeAuthSession(listener) {
  sessionListeners.add(listener);
  return () => sessionListeners.delete(listener);
}

export function getGuestToken() {
  return readStorage(STORAGE_KEYS.guestToken, null);
}

export function setGuestToken(token) {
  if (token) {
    writeStorage(STORAGE_KEYS.guestToken, token);
  } else {
    removeStorage(STORAGE_KEYS.guestToken);
  }
}

function normalizeValidationErrors(errors) {
  if (!errors || typeof errors !== "object") return null;
  const normalized = {};
  for (const [key, val] of Object.entries(errors)) {
    const cleanKey = key.charAt(0).toLowerCase() + key.slice(1);
    normalized[cleanKey] = Array.isArray(val) ? val.join(" ") : String(val);
  }
  return Object.keys(normalized).length ? normalized : null;
}

function parseErrorResponse(status, body, response) {
  const retryHeader = response.headers.get("retry-after");
  const retryAfterSeconds = retryHeader ? Number(retryHeader) || 60 : null;
  const validationErrors = normalizeValidationErrors(body?.errors);

  if (status === 429) {
    const waitMsg = retryAfterSeconds ? ` Try again in ~${retryAfterSeconds}s.` : "";
    return new ApiError(
      body?.detail || `Rate limit exceeded.${waitMsg}`,
      status,
      body,
      validationErrors,
      retryAfterSeconds,
    );
  }

  let message = body?.detail || body?.title || body?.message;
  if (!message && validationErrors) {
    message = Object.values(validationErrors)[0];
  }
  if (!message) {
    message = typeof body === "string" && body ? body : `Request failed (${status})`;
  }

  return new ApiError(message, status, body, validationErrors, retryAfterSeconds);
}

async function parseResponseBody(response) {
  if (response.status === 204) return null;
  const contentType = response.headers.get("content-type") || "";
  if (contentType.includes("application/json") || contentType.includes("application/problem+json")) {
    return response.json();
  }
  return response.text();
}

async function getCsrfRequestToken() {
  if (!appConfig.useCookieAuth) return null;
  if (csrfRequestToken) return csrfRequestToken;
  if (csrfRequestPromise) return csrfRequestPromise;

  csrfRequestPromise = (async () => {
    const response = await window.fetch(`${appConfig.apiBaseUrl}/api/v1/auth/csrf-token`, {
      credentials: "same-origin",
    });
    const body = await parseResponseBody(response);
    if (!response.ok) {
      throw parseErrorResponse(response.status, body, response);
    }
    if (!body?.requestToken) {
      throw new ApiError("The server did not issue an anti-forgery token.", response.status, body);
    }
    csrfRequestToken = body.requestToken;
    return csrfRequestToken;
  })().finally(() => {
    csrfRequestPromise = null;
  });

  return csrfRequestPromise;
}

export async function refreshAuthSession() {
  if (activeRefreshPromise) {
    return activeRefreshPromise;
  }

  const current = getAuthSession();
  if (!appConfig.isBackendConfigured() || (!appConfig.useCookieAuth && !current?.refreshToken)) {
    setAuthSession(null);
    return null;
  }

  activeRefreshPromise = (async () => {
    try {
      const csrfToken = await getCsrfRequestToken();
      const response = await window.fetch(`${appConfig.apiBaseUrl}/api/v1/auth/refresh`, {
        method: "POST",
        credentials: "same-origin",
        headers: {
          "Content-Type": "application/json",
          ...(csrfToken ? { "X-CSRF-Token": csrfToken } : {}),
        },
        body: JSON.stringify(appConfig.useCookieAuth ? {} : { refreshToken: current.refreshToken }),
      });

      if (!response.ok) {
        setAuthSession(null);
        return null;
      }

      const data = await response.json();
      const nextSession = {
        accessToken: appConfig.useCookieAuth ? null : data.accessToken,
        refreshToken: appConfig.useCookieAuth ? null : data.refreshToken,
        expiresAt: data.expiresAt,
        user: {
          userId: data.userId,
          email: data.email,
          fullName: data.fullName,
          roles: data.roles || [],
          emailVerificationStatus: data.emailVerificationStatus,
        },
      };
      setAuthSession(nextSession);
      resetCsrfRequestToken();
      return nextSession;
    } catch {
      setAuthSession(null);
      return null;
    } finally {
      activeRefreshPromise = null;
    }
  })();

  return activeRefreshPromise;
}

export async function apiRequest(path, options = {}) {
  if (!appConfig.isBackendConfigured()) {
    throw new ApiError("Backend API is not configured (set VITE_API_BASE_URL and VITE_DATA_MODE=api).", 0);
  }

  const {
    skipAuth = false,
    skipGuestToken = false,
    headers: customHeaders = {},
    _retried = false,
    body: requestBody,
    ...fetchOptions
  } = options;

  const headers = { ...customHeaders };
  const isFormData = typeof FormData !== "undefined" && requestBody instanceof FormData;
  if (!isFormData && !headers["Content-Type"] && requestBody !== undefined) {
    headers["Content-Type"] = "application/json";
  }

  const session = getAuthSession();
  if (!appConfig.useCookieAuth && !skipAuth && session?.accessToken) {
    headers.Authorization = `Bearer ${session.accessToken}`;
  }

  const method = (fetchOptions.method || "GET").toUpperCase();
  if (
    appConfig.useCookieAuth &&
    !["GET", "HEAD", "OPTIONS", "TRACE"].includes(method)
  ) {
    headers["X-CSRF-Token"] = await getCsrfRequestToken();
  }

  const guestToken = getGuestToken();
  if (!skipGuestToken && guestToken && !headers["X-Guest-Token"]) {
    headers["X-Guest-Token"] = guestToken;
  }

  const controller = new AbortController();
  const timeout = window.setTimeout(() => controller.abort(), appConfig.apiTimeoutMs);

  try {
    const response = await window.fetch(`${appConfig.apiBaseUrl}${path}`, {
      ...fetchOptions,
      credentials: "same-origin",
      headers,
      body: requestBody,
      signal: controller.signal,
    });

    const isAuthEndpoint = path.startsWith("/api/v1/auth/");
    if (
      response.status === 401 &&
      !skipAuth &&
      !_retried &&
      !isAuthEndpoint &&
      (appConfig.useCookieAuth || session?.refreshToken)
    ) {
      const refreshed = await refreshAuthSession();
      if (refreshed && (appConfig.useCookieAuth || refreshed.accessToken)) {
        return apiRequest(path, { ...options, _retried: true });
      }
    }

    const parsedBody = await parseResponseBody(response);
    if (!response.ok) {
      throw parseErrorResponse(response.status, parsedBody, response);
    }

    return parsedBody;
  } catch (error) {
    if (error instanceof ApiError) throw error;
    if (error?.name === "AbortError") {
      throw new ApiError("Request timed out while contacting the Travelio server.", 408);
    }
    throw new ApiError(error?.message || "Network error while contacting the Travelio server.", 0);
  } finally {
    window.clearTimeout(timeout);
  }
}

export async function downloadAuthorizedFile(path, fallbackFileName = "download.bin") {
  if (!appConfig.isBackendConfigured()) {
    throw new ApiError("Backend API is not configured.", 0);
  }

  let session = getAuthSession();
  const makeRequest = (token) =>
    window.fetch(`${appConfig.apiBaseUrl}${path}`, {
      credentials: "same-origin",
      headers: token && !appConfig.useCookieAuth ? { Authorization: `Bearer ${token}` } : {},
    });

  let response = await makeRequest(session?.accessToken);
  if (response.status === 401 && (appConfig.useCookieAuth || session?.refreshToken)) {
    session = await refreshAuthSession();
    if (session && (appConfig.useCookieAuth || session.accessToken)) {
      response = await makeRequest(session.accessToken);
    }
  }

  if (!response.ok) {
    const body = await parseResponseBody(response);
    throw parseErrorResponse(response.status, body, response);
  }

  const disposition = response.headers.get("content-disposition") || "";
  const match = disposition.match(/filename\*=UTF-8''([^;]+)|filename="?([^";]+)"?/i);
  const fileName = decodeURIComponent(match?.[1] || match?.[2] || fallbackFileName);
  const blob = await response.blob();
  return { blob, fileName };
}

export async function ensureGuestSession() {
  const existing = getGuestToken();
  if (existing) return existing;
  const result = await apiRequest("/api/v1/auth/guest-session", {
    method: "POST",
    skipAuth: true,
    skipGuestToken: true,
  });
  if (result?.guestToken) {
    setGuestToken(result.guestToken);
  }
  return result?.guestToken || null;
}

export function buildQueryString(params = {}) {
  const sp = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && value !== null && value !== "") {
      sp.set(key, String(value));
    }
  }
  const qs = sp.toString();
  return qs ? `?${qs}` : "";
}
