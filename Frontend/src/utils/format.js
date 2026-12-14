import { appConfig } from "../config/appConfig.js";

export function formatMoney(value, currency = "EGP", language = "en") {
  if (value == null || Number.isNaN(Number(value))) {
    return language === "ar" ? "غير معروف" : "Unknown";
  }
  const code = (currency || "EGP").toUpperCase();
  const locale = language === "ar" ? "ar-EG" : "en-US";
  try {
    return new Intl.NumberFormat(locale, {
      style: "currency",
      currency: code,
      maximumFractionDigits: 0,
    }).format(Number(value));
  } catch {
    return `${Math.round(Number(value))} ${code}`;
  }
}

export function formatEGP(value, language = "en") {
  return formatMoney(value, "EGP", language);
}

export function formatUSD(egp, rate = appConfig.egpPerUsdEstimate, language = "en") {
  if (egp == null || Number.isNaN(Number(egp))) {
    return language === "ar" ? "غير معروف" : "Unknown";
  }
  return formatMoney(Number(egp) / rate, "USD", language);
}

export function formatDate(iso, language = "en") {
  if (!iso) return "—";
  const parsed = new Date(iso);
  if (Number.isNaN(parsed.getTime())) return iso;
  const locale = language === "ar" ? "ar-EG" : "en-GB";
  return new Intl.DateTimeFormat(locale, {
    day: "numeric",
    month: "short",
    year: "numeric",
  }).format(parsed);
}

export function normalizeRegionCode(codeOrSlug) {
  if (!codeOrSlug) return "";
  const lower = String(codeOrSlug).toLowerCase();
  if (lower === "cairogiza" || lower === "cairo-and-giza" || lower === "cairo-giza" || lower === "cairo" || lower === "giza") {
    return "cairo-giza";
  }
  if (lower === "luxor") return "luxor";
  if (lower === "aswan") return "aswan";
  return codeOrSlug;
}

export function regionLabel(id, language = "en") {
  const code = normalizeRegionCode(id);
  const map =
    language === "ar"
      ? {
          "cairo-giza": "القاهرة والجيزة",
          luxor: "الأقصر",
          aswan: "أسوان",
        }
      : {
          "cairo-giza": "Cairo & Giza",
          luxor: "Luxor",
          aswan: "Aswan",
        };
  return map[code] || id;
}

export function priceBasisLabel(basis, language = "en") {
  if (!basis) return "";
  const key = String(basis);
  const labels =
    language === "ar"
      ? {
          PerPerson: "لكل فرد",
          PerGroup: "لكل مجموعة",
          PerDay: "يوميًا",
          PerHour: "بالساعة",
          PerService: "لكل خدمة",
          Fixed: "سعر ثابت",
          "half-day": "نصف يوم",
          "full-day": "يوم كامل",
          custom: "مخصص",
        }
      : {
          PerPerson: "per person",
          PerGroup: "per group",
          PerDay: "per day",
          PerHour: "per hour",
          PerService: "per service",
          Fixed: "fixed",
          "half-day": "half-day",
          "full-day": "full-day",
          custom: "custom",
        };
  return labels[key] || key;
}

export function normalizeVerificationKey(status) {
  const val = String(status || "unverified").toLowerCase();
  if (val === "verified" || val === "2") return "verified";
  if (val === "pending" || val === "1") return "pending";
  if (val === "suspended" || val === "3") return "suspended";
  return "unverified";
}

export function slugify(value) {
  return String(value || "")
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, "-")
    .replace(/(^-|-$)/g, "");
}
