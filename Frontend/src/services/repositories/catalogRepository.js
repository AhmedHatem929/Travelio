import { images } from "../../data/catalog.js";
import { apiRequest, buildQueryString } from "../api/apiClient.js";

const FALLBACK_IMAGES = {
  "cairo-giza": images.cairoDawn,
  "giza-plateau": images.gizaPlateau,
  "great-pyramid-giza": images.gizaPlateau,
  "sphinx-of-giza": images.sphinx,
  "egyptian-museum-tahrir": images.museum,
  "islamic-cairo": images.islamicCairo,
  "khan-el-khalili": images.khanMarket,
  luxor: images.luxorCols,
  "karnak-temple": images.karnak,
  "luxor-temple": images.luxorTemple,
  "valley-of-the-kings": images.valleyKings,
  aswan: images.nileDusk,
  "philae-temple": images.philae,
  "aswan-souq": images.aswanSouq,
};

export function resolveCatalogImage(slugOrRegion, media = []) {
  if (Array.isArray(media) && media.length > 0 && media[0]?.url) {
    return media[0].url;
  }
  const key = String(slugOrRegion || "").toLowerCase();
  if (FALLBACK_IMAGES[key]) return FALLBACK_IMAGES[key];
  if (key.includes("giza") || key.includes("cairo") || key.includes("museum")) return images.gizaPlateau;
  if (key.includes("luxor") || key.includes("karnak") || key.includes("valley")) return images.karnak;
  if (key.includes("aswan") || key.includes("philae") || key.includes("nubia")) return images.philae;
  return images.cairoDawn;
}

export const catalogRepository = {
  getImages() {
    return images;
  },

  async fetchRegions() {
    return apiRequest("/api/v1/regions", { skipAuth: true });
  },

  async fetchAttractions(filters = {}) {
    const qs = buildQueryString({
      search: filters.search,
      regionCode: filters.regionCode,
      category: filters.category,
      interest: filters.interest,
      maxVisitMinutes: filters.maxVisitMinutes,
      wheelchairAccessibleOnly: filters.wheelchairAccessibleOnly,
      locale: filters.locale || "en",
      page: filters.page || 1,
      pageSize: filters.pageSize || 12,
    });
    return apiRequest(`/api/v1/attractions${qs}`, { skipAuth: true });
  },

  async fetchAttraction(slugOrId, locale = "en") {
    const qs = buildQueryString({ locale });
    return apiRequest(`/api/v1/attractions/${encodeURIComponent(slugOrId)}${qs}`, { skipAuth: true });
  },
};
