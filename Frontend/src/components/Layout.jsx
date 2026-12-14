import { useEffect, useState } from "react";
import { Outlet, useLocation } from "react-router";
import { useI18n } from "../i18n/index.js";
import { Footer } from "./Footer.jsx";
import { Header } from "./Header.jsx";
import { Toasts } from "./ui.jsx";

function PageSkeleton({ label }) {
  return (
    <div className="page-skeleton" role="status" aria-label={label}>
      <div className="skeleton-intro" aria-hidden="true">
        <span className="skeleton-shape skeleton-eyebrow" />
        <span className="skeleton-shape skeleton-title" />
        <span className="skeleton-shape skeleton-copy" />
        <span className="skeleton-shape skeleton-copy skeleton-copy-short" />
      </div>
      <div className="skeleton-cards" aria-hidden="true">
        {Array.from({ length: 3 }, (_, index) => (
          <div className="skeleton-card" key={index}>
            <span className="skeleton-shape skeleton-image" />
            <span className="skeleton-shape skeleton-row" />
            <span className="skeleton-shape skeleton-row skeleton-row-short" />
          </div>
        ))}
      </div>
      <div className="skeleton-lower" aria-hidden="true">
        <span className="skeleton-shape skeleton-lower-block" />
        <span className="skeleton-shape skeleton-lower-block" />
      </div>
    </div>
  );
}

export function Layout() {
  const { t } = useI18n();
  const location = useLocation();
  const [readyPath, setReadyPath] = useState(null);
  const loading = readyPath !== location.pathname;

  useEffect(() => {
    const timer = window.setTimeout(() => setReadyPath(location.pathname), 320);
    return () => window.clearTimeout(timer);
  }, [location.pathname]);

  return (
    <div className="app-shell">
      <a className="skip-link" href="#main">
        {t("common.skipToContent")}
      </a>
      <Header />
      <main id="main" className={`page ${loading ? "is-loading" : "is-ready"}`} aria-busy={loading}>
        {loading ? <PageSkeleton label={t("common.loading")} /> : <Outlet />}
      </main>
      <Footer />
      <Toasts />
    </div>
  );
}
