import {
  apiRequest,
  buildQueryString,
  ensureGuestSession,
  hasAuthenticatedSession,
} from "../api/apiClient.js";

export const planningRepository = {
  async generatePlan(payload) {
    if (!hasAuthenticatedSession()) {
      await ensureGuestSession();
    }
    return apiRequest("/api/v1/trips/plan", {
      method: "POST",
      body: JSON.stringify(payload),
    });
  },

  async listMyItineraries(page = 1, pageSize = 20) {
    const qs = buildQueryString({ page, pageSize });
    return apiRequest(`/api/v1/itineraries${qs}`);
  },

  async getItinerary(id) {
    return apiRequest(`/api/v1/itineraries/${encodeURIComponent(id)}`);
  },

  async getSharedItinerary(shareCode) {
    return apiRequest(`/api/v1/itineraries/shared/${encodeURIComponent(shareCode)}`, {
      skipAuth: true,
      skipGuestToken: true,
    });
  },

  async updateStops(id, stops) {
    return apiRequest(`/api/v1/itineraries/${encodeURIComponent(id)}/stops`, {
      method: "PUT",
      body: JSON.stringify({ stops }),
    });
  },

  async renameItinerary(id, title) {
    return apiRequest(`/api/v1/itineraries/${encodeURIComponent(id)}`, {
      method: "PATCH",
      body: JSON.stringify({ title }),
    });
  },

  async deleteItinerary(id) {
    return apiRequest(`/api/v1/itineraries/${encodeURIComponent(id)}`, {
      method: "DELETE",
    });
  },

  async exportItinerary(id) {
    return apiRequest(`/api/v1/itineraries/${encodeURIComponent(id)}/export`);
  },
};
