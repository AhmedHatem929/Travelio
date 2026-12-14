import { apiRequest, buildQueryString, downloadAuthorizedFile } from "../api/apiClient.js";

export const adminRepository = {
  async fetchAnalyticsSummary() {
    return apiRequest("/api/v1/admin/analytics/summary");
  },

  async fetchStaleSources() {
    return apiRequest("/api/v1/admin/sources/stale");
  },

  async addFactSource(payload) {
    return apiRequest("/api/v1/admin/sources", {
      method: "POST",
      body: JSON.stringify(payload),
    });
  },

  async fetchProviderQueue(status = "", page = 1, pageSize = 20) {
    const qs = buildQueryString({ status, page, pageSize });
    return apiRequest(`/api/v1/admin/providers${qs}`);
  },

  async fetchProviderApplications(status = "Pending", page = 1, pageSize = 20) {
    const qs = buildQueryString({ status, page, pageSize });
    return apiRequest(`/api/v1/admin/providers/applications${qs}`);
  },

  async decideProviderApplication(providerId, decision, decisionNotes = null) {
    return apiRequest(`/api/v1/admin/providers/${encodeURIComponent(providerId)}/application-decision`, {
      method: "POST",
      body: JSON.stringify({ decision, decisionNotes }),
    });
  },

  async fetchSubscriptionPlans() {
    return apiRequest("/api/v1/admin/providers/subscription-plans");
  },

  async updateSubscriptionPlan(providerType, payload) {
    return apiRequest(`/api/v1/admin/providers/subscription-plans/${encodeURIComponent(providerType)}`, {
      method: "PUT",
      body: JSON.stringify(payload),
    });
  },

  async downloadProviderEvidence(providerId, fileName = "evidence.bin") {
    return downloadAuthorizedFile(`/api/v1/admin/providers/${encodeURIComponent(providerId)}/evidence`, fileName);
  },

  async decideProviderVerification(providerId, decision, decisionNotes) {
    return apiRequest(`/api/v1/admin/providers/${encodeURIComponent(providerId)}/decision`, {
      method: "POST",
      body: JSON.stringify({ decision, decisionNotes }),
    });
  },

  async fetchReportsQueue(status = "", page = 1, pageSize = 20) {
    const qs = buildQueryString({ status, page, pageSize });
    return apiRequest(`/api/v1/admin/reports${qs}`);
  },

  async updateReportCase(reportId, payload) {
    return apiRequest(`/api/v1/admin/reports/${encodeURIComponent(reportId)}`, {
      method: "PATCH",
      body: JSON.stringify(payload),
    });
  },

  async fetchDisputesQueue(status = "", page = 1, pageSize = 20) {
    const qs = buildQueryString({ status, page, pageSize });
    return apiRequest(`/api/v1/admin/disputes${qs}`);
  },

  async updateDispute(disputeId, payload) {
    return apiRequest(`/api/v1/admin/disputes/${encodeURIComponent(disputeId)}`, {
      method: "PATCH",
      body: JSON.stringify(payload),
    });
  },

  async moderateReview(reviewId, payload) {
    return apiRequest(`/api/v1/admin/reviews/${encodeURIComponent(reviewId)}`, {
      method: "PATCH",
      body: JSON.stringify(payload),
    });
  },

  async fetchUsers(page = 1, pageSize = 20) {
    const qs = buildQueryString({ page, pageSize });
    return apiRequest(`/api/v1/admin/users${qs}`);
  },

  async assignUserRole(userId, role) {
    return apiRequest(`/api/v1/admin/users/${encodeURIComponent(userId)}/roles`, {
      method: "POST",
      body: JSON.stringify({ role }),
    });
  },

  async fetchAuditLogs(entityType = "", page = 1, pageSize = 20) {
    const qs = buildQueryString({ entityType, page, pageSize });
    return apiRequest(`/api/v1/admin/audit-logs${qs}`);
  },

  async createAttraction(payload) {
    return apiRequest("/api/v1/admin/attractions", {
      method: "POST",
      body: JSON.stringify(payload),
    });
  },

  async archiveAttraction(id) {
    return apiRequest(`/api/v1/admin/attractions/${encodeURIComponent(id)}`, {
      method: "DELETE",
    });
  },

  async createActivity(payload) {
    return apiRequest("/api/v1/admin/activities", {
      method: "POST",
      body: JSON.stringify(payload),
    });
  },

  async archiveActivity(id) {
    return apiRequest(`/api/v1/admin/activities/${encodeURIComponent(id)}`, {
      method: "DELETE",
    });
  },

  async createSouvenirShop(payload) {
    return apiRequest("/api/v1/admin/souvenir-shops", {
      method: "POST",
      body: JSON.stringify(payload),
    });
  },

  async archiveSouvenirShop(id) {
    return apiRequest(`/api/v1/admin/souvenir-shops/${encodeURIComponent(id)}`, {
      method: "DELETE",
    });
  },
};
