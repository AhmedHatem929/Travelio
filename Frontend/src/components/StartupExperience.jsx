import { useEffect, useState } from "react";
import { useI18n } from "../i18n/index.js";
import { readStorage, STORAGE_KEYS, writeStorage } from "../services/storage/storageService.js";
import { BrandMark } from "./ui.jsx";

export function StartupExperience({ children }) {
  const { t } = useI18n();
  const [showSplash, setShowSplash] = useState(() => !readStorage(STORAGE_KEYS.introSeen, false));

  useEffect(() => {
    if (!showSplash) return undefined;
    writeStorage(STORAGE_KEYS.introSeen, true);
    const timer = window.setTimeout(() => setShowSplash(false), 2000);
    return () => window.clearTimeout(timer);
  }, [showSplash]);

  return (
    <>
      <div inert={showSplash} aria-hidden={showSplash}>
        {children}
      </div>
      {showSplash ? (
        <div className="startup-splash" role="status" aria-label={t("common.loading")}>
          <div className="startup-splash-content">
            <BrandMark className="splash-mark" />
            <span className="splash-brand">{t("common.brand")}</span>
          </div>
        </div>
      ) : null}
    </>
  );
}
