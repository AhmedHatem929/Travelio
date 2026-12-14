import { useMemo } from "react";
import { useApp } from "../context/AppContext.jsx";
import { ar } from "./locales/ar.js";
import { en } from "./locales/en.js";

const LOCALES = { en, ar };

function getByPath(obj, key) {
  return key
    .split(".")
    .reduce(
      (acc, part) => (acc && acc[part] !== undefined ? acc[part] : undefined),
      obj,
    );
}

function interpolate(template, params) {
  if (typeof template !== "string" || !params) return template;
  return template.replace(/\{\{(\w+)\}\}/g, (_, k) =>
    params[k] !== undefined ? String(params[k]) : "",
  );
}

export function createTranslator(language = "en") {
  const active = LOCALES[language] || en;
  return function t(key, params) {
    const value = getByPath(active, key) ?? getByPath(en, key) ?? key;
    return interpolate(value, params);
  };
}

export function useI18n() {
  const { language, setLanguage } = useApp();
  const t = useMemo(() => createTranslator(language), [language]);
  return {
    language,
    setLanguage,
    isRtl: language === "ar",
    t,
  };
}
