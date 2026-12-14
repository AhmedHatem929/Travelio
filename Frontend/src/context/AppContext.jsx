import { createContext, useCallback, useContext, useEffect, useMemo, useState } from "react";
import { appConfig } from "../config/appConfig.js";
import {
  getAuthSession,
  getGuestToken,
  hasAuthenticatedSession,
  setGuestToken as persistGuestToken,
  subscribeAuthSession,
} from "../services/api/apiClient.js";
import { authRepository, hasAnyRole, normalizeUser } from "../services/repositories/authRepository.js";
import { readStorage, STORAGE_KEYS, writeStorage } from "../services/storage/storageService.js";

const emptyFav = { destinations: [], attractions: [], guides: [], places: [] };

const AppContext = createContext(null);

export function AppProvider({ children }) {
  const [language, setLanguage] = useState(
    () => readStorage(STORAGE_KEYS.prefs, { language: "en" }).language,
  );
  const [favorites, setFavorites] = useState(() => readStorage(STORAGE_KEYS.favorites, emptyFav));
  const [planner, setPlanner] = useState(() => readStorage(STORAGE_KEYS.planner, null));
  const [activeItineraryId, setActiveItineraryId] = useState(() =>
    readStorage(STORAGE_KEYS.activeItineraryId, null),
  );
  const [itinerary, setItinerary] = useState(null);
  const [session, setSession] = useState(() => getAuthSession());
  const [authReady, setAuthReady] = useState(() =>
    !appConfig.isBackendConfigured() || (!appConfig.useCookieAuth && !hasAuthenticatedSession()),
  );

  const user = useMemo(() => normalizeUser(session?.user || null), [session]);

  useEffect(() => subscribeAuthSession((nextSession) => setSession(nextSession)), []);

  useEffect(() => {
    let active = true;
    const hydrate = async () => {
      if (!appConfig.isBackendConfigured() || (!appConfig.useCookieAuth && !hasAuthenticatedSession())) {
        if (active) setAuthReady(true);
        return;
      }
      try {
        await authRepository.getMe();
      } catch {
        // Invalid/unrefreshable token is cleared by apiClient
      } finally {
        if (active) setAuthReady(true);
      }
    };
    hydrate();
    return () => {
      active = false;
    };
  }, []);

  useEffect(() => {
    writeStorage(STORAGE_KEYS.prefs, { language });
    document.documentElement.lang = language === "ar" ? "ar" : "en";
    document.documentElement.dir = language === "ar" ? "rtl" : "ltr";
  }, [language]);

  useEffect(() => writeStorage(STORAGE_KEYS.favorites, favorites), [favorites]);
  useEffect(() => writeStorage(STORAGE_KEYS.planner, planner), [planner]);
  useEffect(() => writeStorage(STORAGE_KEYS.activeItineraryId, activeItineraryId), [activeItineraryId]);

  const login = useCallback(async ({ email, password }) => {
    const next = await authRepository.login({ email, password });
    setSession(next);
    return next.user;
  }, []);

  const register = useCallback(async ({ name, email, password, preferredLanguage, consent }) => {
    return authRepository.register({
      email,
      password,
      fullName: name.trim(),
      preferredLanguage: preferredLanguage || language,
      consentAccepted: Boolean(consent),
    });
  }, [language]);

  const refreshProfile = useCallback(async () => {
    if (!appConfig.isBackendConfigured() || !hasAuthenticatedSession()) return null;
    return authRepository.getMe();
  }, []);

  const updateProfile = useCallback(async ({ fullName, preferredLanguage, consentAccepted }) => {
    const updated = await authRepository.updateMe({ fullName, preferredLanguage, consentAccepted });
    if (preferredLanguage === "en" || preferredLanguage === "ar") {
      setLanguage(preferredLanguage);
    }
    return updated;
  }, []);

  const deleteAccount = useCallback(async () => {
    await authRepository.deleteMe();
    setItinerary(null);
    setActiveItineraryId(null);
    setSession(null);
  }, []);

  const logout = useCallback(async () => {
    try {
      await authRepository.logout();
    } finally {
      setSession(null);
      setItinerary(null);
    }
  }, []);

  const ensureGuestToken = useCallback(async () => {
    if (hasAuthenticatedSession()) return null;
    const existing = getGuestToken();
    if (existing) return existing;
    return authRepository.ensureGuestToken();
  }, []);

  const clearGuestToken = useCallback(() => {
    persistGuestToken(null);
  }, []);

  const toggleFavorite = useCallback((type, itemOrKey) => {
    const key = typeof itemOrKey === "string" ? itemOrKey : itemOrKey?.slug || itemOrKey?.id;
    if (!key) return;
    setFavorites((prev) => {
      const list = prev[type] || [];
      const exists = list.some((entry) => (typeof entry === "string" ? entry : entry.key || entry.id || entry.slug) === key);
      const next = exists
        ? list.filter((entry) => (typeof entry === "string" ? entry : entry.key || entry.id || entry.slug) !== key)
        : [
            ...list,
            typeof itemOrKey === "string"
              ? itemOrKey
              : {
                  key,
                  id: itemOrKey.id,
                  slug: itemOrKey.slug || itemOrKey.id,
                  name: itemOrKey.name || itemOrKey.displayName || key,
                  kind: itemOrKey.kind || null,
                },
          ];
      return { ...prev, [type]: next };
    });
  }, []);

  const isFavorite = useCallback(
    (type, key) =>
      (favorites[type] || []).some(
        (entry) => (typeof entry === "string" ? entry : entry.key || entry.id || entry.slug) === key,
      ),
    [favorites],
  );

  const hasRole = useCallback((...roles) => hasAnyRole(user, roles), [user]);

  const value = useMemo(
    () => ({
      language,
      setLanguage,
      favorites,
      toggleFavorite,
      isFavorite,
      planner,
      setPlanner,
      activeItineraryId,
      setActiveItineraryId,
      itinerary,
      setItinerary,
      user,
      session,
      authReady,
      login,
      register,
      logout,
      refreshProfile,
      updateProfile,
      deleteAccount,
      ensureGuestToken,
      clearGuestToken,
      hasRole,
    }),
    [
      language,
      favorites,
      toggleFavorite,
      isFavorite,
      planner,
      activeItineraryId,
      itinerary,
      user,
      session,
      authReady,
      login,
      register,
      logout,
      refreshProfile,
      updateProfile,
      deleteAccount,
      ensureGuestToken,
      clearGuestToken,
      hasRole,
    ],
  );

  return <AppContext.Provider value={value}>{children}</AppContext.Provider>;
}

export function useApp() {
  const ctx = useContext(AppContext);
  if (!ctx) throw new Error("useApp must be used within AppProvider");
  return ctx;
}
