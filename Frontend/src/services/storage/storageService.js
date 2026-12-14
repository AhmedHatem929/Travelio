/**
 * Centralized client-side storage service.
 * Stores non-sensitive UI preferences, favorites, active itinerary pointer,
 * opaque guest token, and JWT session tokens (no plaintext passwords).
 */
export const STORAGE_KEYS = {
  favorites: "travelio.favorites",
  prefs: "travelio.prefs",
  authSession: "travelio.authSession",
  guestToken: "travelio.guestToken",
  planner: "travelio.planner",
  activeItineraryId: "travelio.activeItineraryId",
  introSeen: "travelio.introSeen",
};

export function readStorage(key, fallback) {
  try {
    const raw = window.localStorage.getItem(key);
    return raw ? JSON.parse(raw) : fallback;
  } catch {
    return fallback;
  }
}

export function writeStorage(key, value) {
  try {
    if (value === undefined || value === null) {
      window.localStorage.removeItem(key);
      return;
    }
    window.localStorage.setItem(key, JSON.stringify(value));
  } catch {
    // Ignore quota or private-browsing storage errors gracefully
  }
}

export function removeStorage(key) {
  try {
    window.localStorage.removeItem(key);
  } catch {
    // Ignore storage errors
  }
}
