import { apiRequest, buildQueryString } from "../api/apiClient.js";

export const placesRepository = {
  async fetchActivities(filters = {}) {
    const qs = buildQueryString({
      search: filters.search,
      regionCode: filters.regionCode,
      destinationId: filters.destinationId,
      category: filters.category,
      maxDurationMinutes: filters.maxDurationMinutes,
      maxIndicativePrice: filters.maxIndicativePrice,
      currency: filters.currency,
      locale: filters.locale || "en",
      page: filters.page || 1,
      pageSize: filters.pageSize || 12,
    });
    return apiRequest(`/api/v1/activities${qs}`, { skipAuth: true });
  },

  async fetchActivity(id, locale = "en") {
    const qs = buildQueryString({ locale });
    return apiRequest(`/api/v1/activities/${encodeURIComponent(id)}${qs}`, { skipAuth: true });
  },

  async fetchSouvenirShops(filters = {}) {
    const qs = buildQueryString({
      search: filters.search,
      regionCode: filters.regionCode,
      destinationId: filters.destinationId,
      commercialStatus: filters.commercialStatus,
      locale: filters.locale || "en",
      page: filters.page || 1,
      pageSize: filters.pageSize || 12,
    });
    return apiRequest(`/api/v1/souvenir-shops${qs}`, { skipAuth: true });
  },

  async fetchSouvenirShop(id, locale = "en") {
    const qs = buildQueryString({ locale });
    return apiRequest(`/api/v1/souvenir-shops/${encodeURIComponent(id)}${qs}`, { skipAuth: true });
  },

  async trackReferralClick(attributionCode, sessionHash) {
    const qs = buildQueryString({ sessionHash });
    return apiRequest(`/api/v1/referrals/${encodeURIComponent(attributionCode)}/click${qs}`, {
      method: "POST",
      skipAuth: true,
    });
  },
};
