import { apiRequest, buildQueryString } from "../api/apiClient.js";

export const moderationRepository = {
  async fetchReviews(targetType, targetId, page = 1, pageSize = 20) {
    const qs = buildQueryString({ targetType, targetId, page, pageSize });
    return apiRequest(`/api/v1/reviews${qs}`, { skipAuth: true });
  },

  async submitReview(payload) {
    return apiRequest("/api/v1/reviews", {
      method: "POST",
      body: JSON.stringify(payload),
    });
  },

  async submitReport(payload) {
    return apiRequest("/api/v1/reports", {
      method: "POST",
      body: JSON.stringify(payload),
    });
  },

  async submitDispute(payload) {
    return apiRequest("/api/v1/disputes", {
      method: "POST",
      body: JSON.stringify(payload),
    });
  },
};
