import { useCallback, useEffect, useState } from "react";
import { Link, useSearchParams } from "react-router";
import { Chip, EmptyState, EnglishContentNotice, ErrorBanner, LoadingState, SafeImage } from "../../components/ui.jsx";
import { useI18n } from "../../i18n/index.js";
import { catalogRepository } from "../../services/repositories/index.js";
import { resolveCatalogImage } from "../../services/repositories/catalogRepository.js";
import { normalizeRegionCode, regionLabel } from "../../utils/format.js";

export default function Destinations() {
  const { language, t } = useI18n();
  const [params, setParams] = useSearchParams();
  const [regions, setRegions] = useState([]);
  const [attractions, setAttractions] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);

  const q = params.get("q") || "";
  const regionFilter = normalizeRegionCode(params.get("region") || "");

  const load = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const [regionsRes, attractionsRes] = await Promise.all([
        catalogRepository.fetchRegions(),
        catalogRepository.fetchAttractions({
          search: q,
          regionCode: regionFilter,
          locale: language,
          pageSize: 50,
        }),
      ]);
      setRegions(Array.isArray(regionsRes) ? regionsRes : []);
      setAttractions(attractionsRes?.items || []);
    } catch (err) {
      setError(err);
    } finally {
      setLoading(false);
    }
  }, [language, q, regionFilter]);

  useEffect(() => {
    load();
  }, [load]);

  const setFilter = (key, value) => {
    const next = new URLSearchParams(params);
    if (!value) next.delete(key);
    else next.set(key, value);
    setParams(next);
  };

  const visibleRegions = regions.filter((r) => {
    if (regionFilter && r.code !== regionFilter) return false;
    if (q) {
      const text = `${r.nameEn} ${r.nameAr} ${r.descriptionEn}`.toLowerCase();
      const hasMatchingSite = attractions.some((a) => a.regionCode === r.code);
      if (!text.includes(q.toLowerCase()) && !hasMatchingSite) return false;
    }
    return true;
  });

  return (
    <div className="wrap-wide" style={{ paddingBottom: 64 }}>
      <p className="kicker" style={{ marginTop: 28 }}>
        {t("destinations.kicker")}
      </p>
      <h1>{t("destinations.title")}</h1>
      <p className="lede">{t("destinations.lede")}</p>
      <EnglishContentNotice />
      <ErrorBanner error={error} onRetry={load} />

      <div className="catalog-layout" style={{ marginTop: 32 }}>
        <aside className="filters">
          <div className="field">
            <label htmlFor="dest-q">{t("destinations.searchLabel")}</label>
            <input
              id="dest-q"
              value={q}
              onChange={(e) => setFilter("q", e.target.value)}
              placeholder={t("destinations.searchPlaceholder")}
            />
          </div>
          <div>
            <p className="small">{t("destinations.regionLabel")}</p>
            <div className="chip-row">
              <Chip active={!regionFilter} onClick={() => setFilter("region", "")}>
                {t("common.all")}
              </Chip>
              {(regions.length ? regions : [
                { code: "cairo-giza" },
                { code: "luxor" },
                { code: "aswan" },
              ]).map((r) => (
                <Chip
                  key={r.code}
                  active={regionFilter === r.code}
                  onClick={() => setFilter("region", regionFilter === r.code ? "" : r.code)}
                >
                  {regionLabel(r.code, language)}
                </Chip>
              ))}
            </div>
          </div>
          <Link className="btn btn-primary" to="/attractions" style={{ marginTop: 12 }}>
            {t("footer.allAttractions")}
          </Link>
        </aside>

        <div>
          {loading ? (
            <LoadingState />
          ) : visibleRegions.length === 0 ? (
            <EmptyState
              title={t("destinations.emptyTitle")}
              text={t("destinations.emptyText")}
              action={
                <button type="button" className="btn btn-ghost" onClick={() => setParams({})}>
                  {t("common.reset")}
                </button>
              }
            />
          ) : (
            visibleRegions.map((r) => {
              const regionSites = attractions.filter((a) => a.regionCode === r.code);
              const title = language === "ar" ? r.nameAr || r.nameEn : r.nameEn;
              return (
                <article key={r.code} className="editorial-row">
                  <SafeImage src={resolveCatalogImage(r.code)} alt={title} fallbackLabel={title} />
                  <div>
                    <p className="kicker">{regionLabel(r.code, language)}</p>
                    <h2>
                      <Link to={`/destinations/${r.code}`}>{title}</Link>
                    </h2>
                    <p>{r.descriptionEn}</p>
                    <p className="small muted">
                      {regionSites.length} curated sites ·{" "}
                      {regionSites
                        .slice(0, 3)
                        .map((s) => s.name)
                        .join(" · ") || r.code}
                    </p>
                  </div>
                </article>
              );
            })
          )}
        </div>
      </div>
    </div>
  );
}
