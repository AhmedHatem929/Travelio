import { apiRequest, buildQueryString } from "../api/apiClient.js";

export const guidesRepository = {
  async fetchGuides(filters = {}) {
    const qs = buildQueryString({
      search: filters.search,
      regionCode: filters.regionCode,
      language: filters.language,
      specialty: filters.specialty,
      priceBasis: filters.priceBasis,
      minRating: filters.minRating,
      verifiedOnly: filters.verifiedOnly,
      page: filters.page || 1,
      pageSize: filters.pageSize || 12,
    });
    return apiRequest(`/api/v1/guides${qs}`, { skipAuth: true });
  },

  async fetchGuide(id) {
    return apiRequest(`/api/v1/guides/${encodeURIComponent(id)}`, { skipAuth: true });
  },

  async submitOnboarding(metadata, evidenceFile) {
    const formData = new FormData();
    formData.append("metadataJson", JSON.stringify(metadata));
    formData.append("evidenceFile", evidenceFile);
    return apiRequest("/api/v1/providers/onboarding", {
      method: "POST",
      body: formData,
    });
  },

  async fetchOwnApplication() {
    return apiRequest("/api/v1/providers/me/application");
  },

  async updateOwnProfile(payload) {
    return apiRequest("/api/v1/providers/me", {
      method: "PUT",
      body: JSON.stringify(payload),
    });
  },

  async createInquiry(payload) {
    return apiRequest("/api/v1/inquiries", {
      method: "POST",
      body: JSON.stringify(payload),
    });
  },

  async fetchSentInquiries(page = 1, pageSize = 20) {
    const qs = buildQueryString({ page, pageSize });
    return apiRequest(`/api/v1/inquiries/sent${qs}`);
  },

  async fetchReceivedInquiries(page = 1, pageSize = 20) {
    const qs = buildQueryString({ page, pageSize });
    return apiRequest(`/api/v1/inquiries/received${qs}`);
  },

  async updateInquiryStatus(id, payload) {
    return apiRequest(`/api/v1/inquiries/${encodeURIComponent(id)}/status`, {
      method: "PATCH",
      body: JSON.stringify(payload),
    });
  },
};
