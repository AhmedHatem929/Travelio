import { useCallback, useEffect, useState } from "react";
import { Link, useParams } from "react-router";
import {
  Breadcrumbs,
  EnglishContentNotice,
  ErrorBanner,
  FavoriteButton,
  LoadingState,
  SafeImage,
  VerifyBadge,
} from "../../components/ui.jsx";
import { useApp } from "../../context/AppContext.jsx";
import { useToast } from "../../context/ToastContext.jsx";
import { useI18n } from "../../i18n/index.js";
import { catalogRepository, guidesRepository } from "../../services/repositories/index.js";
import { resolveCatalogImage } from "../../services/repositories/catalogRepository.js";
import { formatMoney, normalizeRegionCode, regionLabel } from "../../utils/format.js";
import NotFound from "../general/NotFound.jsx";

export default function DestinationDetail() {
  const { slug } = useParams();
  const { isFavorite, toggleFavorite } = useApp();
  const { push } = useToast();
  const { language, t } = useI18n();

  const normalizedCode = normalizeRegionCode(slug);
  const [region, setRegion] = useState(null);
  const [attractions, setAttractions] = useState([]);
  const [guides, setGuides] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);
  const [notFound, setNotFound] = useState(false);

  const load = useCallback(async () => {
    setLoading(true);
    setError(null);
    setNotFound(false);
    try {
      const regions = await catalogRepository.fetchRegions();
      const matched = (regions || []).find((r) => r.code === normalizedCode);
      if (!matched) {
        setNotFound(true);
        return;
      }
      setRegion(matched);
      const [attRes, guidesRes] = await Promise.all([
        catalogRepository.fetchAttractions({ regionCode: matched.code, locale: language, pageSize: 24 }),
        guidesRepository.fetchGuides({ regionCode: matched.code, pageSize: 6 }),
      ]);
      setAttractions(attRes?.items || []);
      setGuides(guidesRes?.items || []);
    } catch (err) {
      setError(err);
    } finally {
      setLoading(false);
    }
  }, [language, normalizedCode]);

  useEffect(() => {
    load();
  }, [load]);

  if (loading) return <LoadingState />;
  if (notFound || !region) return <NotFound />;

  const title = language === "ar" ? region.nameAr || region.nameEn : region.nameEn;
  const saved = isFavorite("destinations", region.code);

  return (
    <>
      <Breadcrumbs
        items={[
          { href: "/", label: t("common.home") },
          { href: "/destinations", label: t("nav.destinations") },
          { label: title },
        ]}
      />
      <div className="wrap">
        <ErrorBanner error={error} onRetry={load} />
        <section className="detail-hero">
          <SafeImage src={resolveCatalogImage(region.code)} alt={title} fallbackLabel={title} />
          <div className="detail-hero-copy">
            <p className="kicker">{regionLabel(region.code, language)}</p>
            <h1>{title}</h1>
            <p className="lede">{region.descriptionEn}</p>
            <div className="cta-row">
              <FavoriteButton
                active={saved}
                label={t("destinations.saveDestination")}
                onClick={() => {
                  toggleFavorite("destinations", { id: region.code, slug: region.code, name: title });
                  push(saved ? t("favorites.toastRemovedGeneric") : t("favorites.toastAdded"));
                }}
              />
              <Link className="btn btn-primary" to={`/plan?region=${encodeURIComponent(region.code)}`}>
                {t("destinations.planAround")}
              </Link>
            </div>
          </div>
        </section>
        <EnglishContentNotice />
      </div>

      <div className="wrap detail-grid">
        <article className="detail-main">
          <section className="detail-section">
            <h2>{t("destinations.nearbyPlaces")}</h2>
            {attractions.length === 0 ? (
              <p className="muted">{t("attractions.emptyTitle")}</p>
            ) : (
              <div className="nearby-grid">
                {attractions.map((a) => (
                  <Link key={a.id} to={`/attractions/${a.slug}`} className="nearby-card">
                    <strong>{a.name}</strong>
                    <span className="small muted">
                      {a.areaName}
                      {a.estimatedVisitMinutes ? ` · ${Math.round((a.estimatedVisitMinutes / 60) * 10) / 10}h` : ""}
                      {a.admissionEstimate && !a.admissionEstimate.isUnknown
                        ? ` · ${formatMoney(a.admissionEstimate.minAmount, a.admissionEstimate.currency, language)}`
                        : ""}
                    </span>
                  </Link>
                ))}
              </div>
            )}
          </section>
        </article>

        <aside className="side-panel">
          <p className="kicker" style={{ margin: 0 }}>
            {t("destinations.relatedGuides")}
          </p>
          <p className="small muted">{t("destinations.guidesNote")}</p>
          {guides.map((g) => (
            <div key={g.id} className="side-guide-item">
              <Link to={`/guides/${g.id}`}>
                <strong>{g.displayName}</strong>
              </Link>
              <div className="small muted">{g.languages?.join(", ")}</div>
              <VerifyBadge status={g.verificationStatus} />
            </div>
          ))}
        </aside>
      </div>
    </>
  );
}
