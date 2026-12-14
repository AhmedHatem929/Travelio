import { useCallback, useEffect, useState } from "react";
import { Link, useSearchParams } from "react-router";
import {
  Chip,
  EmptyState,
  EnglishContentNotice,
  ErrorBanner,
  LoadingState,
  PaginationBar,
  SafeImage,
} from "../../components/ui.jsx";
import { useI18n } from "../../i18n/index.js";
import { catalogRepository } from "../../services/repositories/index.js";
import { resolveCatalogImage } from "../../services/repositories/catalogRepository.js";
import {
  formatMoney,
  normalizeRegionCode,
  regionLabel,
} from "../../utils/format.js";

export default function Attractions() {
  const { language, t } = useI18n();
  const [params, setParams] = useSearchParams();
  const [result, setResult] = useState({
    items: [],
    totalCount: 0,
    page: 1,
    pageSize: 12,
  });
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);

  const q = params.get("q") || "";
  const region = normalizeRegionCode(params.get("region") || "");
  const category = params.get("category") || "";
  const interest = params.get("interest") || "";
  const maxVisitMinutes = params.get("maxVisitMinutes") || "";
  const wheelchairOnly = params.get("wheelchairOnly") === "true";
  const page = Math.max(1, Number(params.get("page") || 1));

  const updateParam = (key, val) => {
    const next = new URLSearchParams(params);
    if (!val) next.delete(key);
    else next.set(key, String(val));
    if (key !== "page") next.delete("page");
    setParams(next);
  };

  const load = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const data = await catalogRepository.fetchAttractions({
        search: q,
        regionCode: region,
        category,
        interest,
        maxVisitMinutes: maxVisitMinutes ? Number(maxVisitMinutes) : undefined,
        wheelchairAccessibleOnly: wheelchairOnly ? true : undefined,
        locale: language,
        page,
        pageSize: 12,
      });
      setResult(data || { items: [], totalCount: 0, page: 1, pageSize: 12 });
    } catch (err) {
      setError(err);
    } finally {
      setLoading(false);
    }
  }, [
    category,
    interest,
    language,
    maxVisitMinutes,
    page,
    q,
    region,
    wheelchairOnly,
  ]);

  useEffect(() => {
    load();
  }, [load]);

  const items = result.items || [];
  const totalPages = result.pageSize
    ? Math.ceil((result.totalCount || 0) / result.pageSize)
    : 1;

  const formatAdmission = (est) => {
    if (!est || est.isUnknown || est.minAmount == null)
      return t("common.unknown");
    if (est.maxAmount && est.maxAmount !== est.minAmount) {
      return `${formatMoney(est.minAmount, est.currency, language)}–${formatMoney(est.maxAmount, est.currency, language)}`;
    }
    return formatMoney(est.minAmount, est.currency, language);
  };

  return (
    <div className="wrap-wide" style={{ paddingBottom: 64 }}>
      <p className="kicker" style={{ marginTop: 28 }}>
        {t("attractions.kicker")}
      </p>
      <h1>{t("attractions.title")}</h1>
      <p className="lede">{t("attractions.lede")}</p>
      <EnglishContentNotice />
      <ErrorBanner error={error} onRetry={load} />

      <div className="catalog-layout" style={{ marginTop: 24 }}>
        <aside className="filters">
          <div className="field">
            <label htmlFor="aq">{t("attractions.searchLabel")}</label>
            <input
              id="aq"
              value={q}
              onChange={(e) => updateParam("q", e.target.value)}
            />
          </div>
          <div className="chip-row">
            {["", "cairo-giza", "luxor", "aswan"].map((r) => (
              <Chip
                key={r || "all"}
                active={region === r}
                onClick={() => updateParam("region", r)}
              >
                {r ? regionLabel(r, language) : t("common.allRegions")}
              </Chip>
            ))}
          </div>
          <div className="field">
            <label htmlFor="ac">{t("attractions.categoryLabel")}</label>
            <input
              id="ac"
              value={category}
              onChange={(e) => updateParam("category", e.target.value)}
              placeholder="monument, museum, market..."
            />
          </div>
          <div className="field">
            <label htmlFor="ai">{t("attractions.interestLabel")}</label>
            <input
              id="ai"
              value={interest}
              onChange={(e) => updateParam("interest", e.target.value)}
              placeholder="history, architecture..."
            />
          </div>
          <div className="field">
            <label htmlFor="ad">{t("attractions.durationLabel")}</label>
            <select
              id="ad"
              value={maxVisitMinutes}
              onChange={(e) => updateParam("maxVisitMinutes", e.target.value)}
            >
              <option value="">{t("common.any")}</option>
              <option value="120">{t("attractions.durationShort")}</option>
              <option value="240">{t("attractions.durationHalf")}</option>
              <option value="480">{t("attractions.durationLong")}</option>
            </select>
          </div>
          <label className="check-row">
            <input
              type="checkbox"
              checked={wheelchairOnly}
              onChange={(e) =>
                updateParam("wheelchairOnly", e.target.checked ? "true" : "")
              }
            />
            <span>{t("destinations.accessibilityLabel")}</span>
          </label>
          <button
            type="button"
            className="btn btn-ghost"
            onClick={() => setParams({})}
          >
            {t("common.reset")}
          </button>
        </aside>

        <div>
          {loading ? (
            <LoadingState />
          ) : items.length === 0 ? (
            <EmptyState
              title={t("attractions.emptyTitle")}
              text={t("attractions.emptyText")}
              action={
                <button
                  type="button"
                  className="btn btn-ghost"
                  onClick={() => setParams({})}
                >
                  {t("common.reset")}
                </button>
              }
            />
          ) : (
            <>
              {items.map((a) => (
                <article key={a.id} className="editorial-row">
                  <SafeImage
                    src={resolveCatalogImage(a.slug)}
                    alt={a.name}
                    fallbackLabel={a.name}
                  />
                  <div>
                    <p className="kicker">
                      {regionLabel(a.regionCode, language)} · {a.category}
                    </p>
                    <h2>
                      <Link to={`/attractions/${a.slug}`}>{a.name}</Link>
                    </h2>
                    <p>{a.summary}</p>
                    <p className="small muted">
                      {a.areaName}
                      {a.estimatedVisitMinutes
                        ? ` · ${a.estimatedVisitMinutes} min`
                        : ""}
                      {` · ${formatAdmission(a.admissionEstimate)}`}
                    </p>
                  </div>
                </article>
              ))}
              <PaginationBar
                page={page}
                totalPages={totalPages}
                onPageChange={(nextPage) => updateParam("page", nextPage)}
              />
            </>
          )}
        </div>
      </div>
    </div>
  );
}
