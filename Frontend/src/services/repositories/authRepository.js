import { appConfig } from "../../config/appConfig.js";
import {
  apiRequest,
  ensureGuestSession,
  getAuthSession,
  refreshAuthSession,
  resetCsrfRequestToken,
  setAuthSession,
  setGuestToken,
} from "../api/apiClient.js";

const ROLE_PRIORITY = ["Admin", "Moderator", "Editor", "Provider", "Traveler"];

export function resolvePrimaryRole(roles = []) {
  for (const candidate of ROLE_PRIORITY) {
    if (roles.some((r) => r.toLowerCase() === candidate.toLowerCase())) {
      return candidate;
    }
  }
  return roles[0] || "Traveler";
}

export function normalizeUser(raw) {
  if (!raw) return null;
  const roles = Array.isArray(raw.roles) ? raw.roles : [];
  const fullName = raw.fullName || raw.name || raw.email || "Traveler";
  return {
    userId: raw.userId,
    email: raw.email,
    fullName,
    name: fullName,
    preferredLanguage: raw.preferredLanguage || "en",
    emailConfirmed: Boolean(raw.emailConfirmed),
    consentAccepted: raw.consentAccepted ?? true,
    consentAcceptedAt: raw.consentAcceptedAt || null,
    roles,
    role: resolvePrimaryRole(roles),
    createdAt: raw.createdAt || null,
    emailVerificationStatus: raw.emailVerificationStatus || null,
  };
}

export function hasAnyRole(user, allowedRoles = []) {
  if (!user) return false;
  if (!allowedRoles.length) return true;
  const userRoles = (Array.isArray(user.roles) && user.roles.length ? user.roles : [user.role]).filter(Boolean);
  return allowedRoles.some((allowed) => {
    const normalized = allowed.toLowerCase() === "guide" ? "provider" : allowed.toLowerCase();
    return userRoles.some((r) => r.toLowerCase() === normalized);
  });
}

function storeAuthPayload(data) {
  const user = normalizeUser(data);
  const session = {
    accessToken: appConfig.useCookieAuth ? null : data.accessToken,
    refreshToken: appConfig.useCookieAuth ? null : data.refreshToken,
    expiresAt: data.expiresAt,
    user,
  };
  setAuthSession(session);
  return session;
}

export const authRepository = {
  async login({ email, password }) {
    const data = await apiRequest("/api/v1/auth/login", {
      method: "POST",
      skipAuth: true,
      body: JSON.stringify({ email, password }),
    });
    resetCsrfRequestToken();
    return storeAuthPayload(data);
  },

  async register({ email, password, fullName, preferredLanguage = "en", consentAccepted = true }) {
    const data = await apiRequest("/api/v1/auth/register", {
      method: "POST",
      skipAuth: true,
      body: JSON.stringify({
        email,
        password,
        fullName,
        preferredLanguage,
        consentAccepted,
      }),
    });
    return data;
  },

  async verifyEmail({ userId, token }) {
    return apiRequest("/api/v1/auth/verify-email", {
      method: "POST",
      skipAuth: true,
      body: JSON.stringify({ userId, token }),
    });
  },

  async resendVerification(email) {
    return apiRequest("/api/v1/auth/resend-verification", {
      method: "POST",
      skipAuth: true,
      body: JSON.stringify({ email }),
    });
  },

  async ensureGuestToken() {
    return ensureGuestSession();
  },

  async refresh() {
    return refreshAuthSession();
  },

  async getMe() {
    const profile = await apiRequest("/api/v1/users/me");
    const current = getAuthSession();
    const user = normalizeUser(profile);
    if (appConfig.useCookieAuth) {
      setAuthSession({ expiresAt: current?.expiresAt || null, user });
    } else if (current) {
      setAuthSession({ ...current, user });
    }
    return user;
  },

  async updateMe({ fullName, preferredLanguage, consentAccepted }) {
    const profile = await apiRequest("/api/v1/users/me", {
      method: "PUT",
      body: JSON.stringify({ fullName, preferredLanguage, consentAccepted }),
    });
    const current = getAuthSession();
    const user = normalizeUser(profile);
    if (current) {
      setAuthSession({ ...current, user });
    }
    return user;
  },

  async deleteMe() {
    await apiRequest("/api/v1/users/me", { method: "DELETE" });
    resetCsrfRequestToken();
    setAuthSession(null);
    setGuestToken(null);
  },

  async logout() {
    const current = getAuthSession();
    try {
      await apiRequest("/api/v1/auth/logout", {
        method: "POST",
        skipAuth: true,
        skipGuestToken: true,
        body: JSON.stringify({
          refreshToken: appConfig.useCookieAuth ? null : current?.refreshToken,
        }),
      });
    } finally {
      resetCsrfRequestToken();
      setAuthSession(null);
    }
  },
};
