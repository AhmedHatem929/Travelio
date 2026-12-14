import { travelGuideSections } from "../../data/content.js";
import { apiRequest, buildQueryString } from "../api/apiClient.js";

export const contentRepository = {
  getTravelGuideSections() {
    return travelGuideSections;
  },

  async fetchTrustGuide(locale = "en") {
    const qs = buildQueryString({ locale });
    return apiRequest(`/api/v1/trust-guide${qs}`, { skipAuth: true });
  },
};
