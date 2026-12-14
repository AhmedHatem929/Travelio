import { apiRequest, buildQueryString } from "../api/apiClient.js";

export const providerRepository = {
  async fetchActivities(page = 1, pageSize = 12, locale = "en") {
    const qs = buildQueryString({ page, pageSize, locale });
    return apiRequest(`/api/v1/providers/me/activities${qs}`);
  },

  async createActivity(payload) {
    return apiRequest("/api/v1/providers/me/activities", {
      method: "POST",
      body: JSON.stringify(payload),
    });
  },

  async updateActivity(id, payload) {
    return apiRequest(`/api/v1/providers/me/activities/${encodeURIComponent(id)}`, {
      method: "PUT",
      body: JSON.stringify(payload),
    });
  },

  async archiveActivity(id) {
    return apiRequest(`/api/v1/providers/me/activities/${encodeURIComponent(id)}`, {
      method: "DELETE",
    });
  },

  async fetchShops(page = 1, pageSize = 12, locale = "en") {
    const qs = buildQueryString({ page, pageSize, locale });
    return apiRequest(`/api/v1/providers/me/souvenir-shops${qs}`);
  },

  async createShop(payload) {
    return apiRequest("/api/v1/providers/me/souvenir-shops", {
      method: "POST",
      body: JSON.stringify(payload),
    });
  },

  async updateShop(id, payload) {
    return apiRequest(`/api/v1/providers/me/souvenir-shops/${encodeURIComponent(id)}`, {
      method: "PUT",
      body: JSON.stringify(payload),
    });
  },

  async archiveShop(id) {
    return apiRequest(`/api/v1/providers/me/souvenir-shops/${encodeURIComponent(id)}`, {
      method: "DELETE",
    });
  },

  async addProduct(shopId, payload) {
    return apiRequest(`/api/v1/providers/me/souvenir-shops/${encodeURIComponent(shopId)}/products`, {
      method: "POST",
      body: JSON.stringify(payload),
    });
  },

  async updateProduct(shopId, productId, payload) {
    return apiRequest(
      `/api/v1/providers/me/souvenir-shops/${encodeURIComponent(shopId)}/products/${encodeURIComponent(productId)}`,
      { method: "PUT", body: JSON.stringify(payload) },
    );
  },

  async archiveProduct(shopId, productId) {
    return apiRequest(
      `/api/v1/providers/me/souvenir-shops/${encodeURIComponent(shopId)}/products/${encodeURIComponent(productId)}`,
      { method: "DELETE" },
    );
  },
};

export const subscriptionRepository = {
  async fetchPlans() {
    return apiRequest("/api/v1/provider-subscriptions/plans", { skipAuth: true, skipGuestToken: true });
  },

  async fetchMine(page = 1, pageSize = 10) {
    const qs = buildQueryString({ page, pageSize });
    return apiRequest(`/api/v1/provider-subscriptions/me${qs}`);
  },

  async startOrRenew() {
    return apiRequest("/api/v1/provider-subscriptions/me", { method: "POST" });
  },

  async cancel(id) {
    return apiRequest(`/api/v1/provider-subscriptions/me/${encodeURIComponent(id)}`, { method: "DELETE" });
  },

  async simulateDevelopmentPayment(id) {
    return apiRequest(`/api/v1/provider-subscriptions/me/${encodeURIComponent(id)}/simulate-payment`, {
      method: "POST",
    });
  },
};
