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
  VerifyBadge,
} from "../../components/ui.jsx";
import { useI18n } from "../../i18n/index.js";
import { guidesRepository } from "../../services/repositories/index.js";
import { formatMoney, normalizeRegionCode, priceBasisLabel, regionLabel } from "../../utils/format.js";

export default function Guides() {
  const { language: appLanguage, t } = useI18n();
  const [params, setParams] = useSearchParams();
  const [result, setResult] = useState({ items: [], totalCount: 0, page: 1, pageSize: 12 });
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);

  const q = params.get("q") || "";
  const guideLang = params.get("language") || "";
  const specialty = params.get("specialty") || "";
  const region = normalizeRegionCode(params.get("region") || "");
  const rating = params.get("minRating") || "";
  const basis = params.get("priceBasis") || "";
  const verifiedOnly = params.get("verifiedOnly") === "true";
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
      const data = await guidesRepository.fetchGuides({
        search: q,
        regionCode: region,
        language: guideLang,
        specialty,
        priceBasis: basis,
        minRating: rating ? Number(rating) : undefined,
        verifiedOnly: verifiedOnly ? true : undefined,
        page,
        pageSize: 12,
      });
      setResult(data || { items: [], totalCount: 0, page: 1, pageSize: 12 });
    } catch (err) {
      setError(err);
    } finally {
      setLoading(false);
    }
  }, [basis, guideLang, page, q, rating, region, specialty, verifiedOnly]);

  useEffect(() => {
    load();
  }, [load]);

  const items = result.items || [];
  const totalPages = result.pageSize ? Math.ceil((result.totalCount || 0) / result.pageSize) : 1;

  return (
    <div className="wrap-wide" style={{ paddingBottom: 64 }}>
      <p className="kicker" style={{ marginTop: 28 }}>
        {t("guides.kicker")}
      </p>
      <h1>{t("guides.title")}</h1>
      <p className="lede">{t("guides.lede")}</p>
      <EnglishContentNotice />
      <ErrorBanner error={error} onRetry={load} />

      <div className="chip-row" style={{ margin: "18px 0" }}>
        {guideLang ? <Chip active onClick={() => updateParam("language", "")}>{guideLang}</Chip> : null}
        {specialty ? <Chip active onClick={() => updateParam("specialty", "")}>{specialty}</Chip> : null}
        {region ? <Chip active onClick={() => updateParam("region", "")}>{regionLabel(region, appLanguage)}</Chip> : null}
        {verifiedOnly ? <Chip active onClick={() => updateParam("verifiedOnly", "")}>{t("guides.statusVerified")}</Chip> : null}
        {(q || guideLang || specialty || region || rating || basis || verifiedOnly) ? (
          <button type="button" className="btn btn-text" onClick={() => setParams({})}>
            {t("common.clearChips")}
          </button>
        ) : null}
      </div>

      <div className="catalog-layout">
        <aside className="filters">
          <div className="field">
            <label htmlFor="gq">{t("guides.searchLabel")}</label>
            <input id="gq" value={q} onChange={(e) => updateParam("q", e.target.value)} />
          </div>
          <div className="field">
            <label htmlFor="gl">{t("guides.languageLabel")}</label>
            <input
              id="gl"
              value={guideLang}
              onChange={(e) => updateParam("language", e.target.value)}
              placeholder="English, Arabic, French..."
            />
          </div>
          <div className="field">
            <label htmlFor="gs">{t("guides.specialtyLabel")}</label>
            <input
              id="gs"
              value={specialty}
              onChange={(e) => updateParam("specialty", e.target.value)}
              placeholder="Pyramids, Museums..."
            />
          </div>
          <div className="field">
            <label htmlFor="gr">{t("guides.regionLabel")}</label>
            <select id="gr" value={region} onChange={(e) => updateParam("region", e.target.value)}>
              <option value="">{t("common.any")}</option>
              <option value="cairo-giza">{t("regions.cairoGiza")}</option>
              <option value="luxor">{t("regions.luxor")}</option>
              <option value="aswan">{t("regions.aswan")}</option>
            </select>
          </div>
          <div className="field">
            <label htmlFor="gt">{t("guides.minRatingLabel")}</label>
            <select id="gt" value={rating} onChange={(e) => updateParam("minRating", e.target.value)}>
              <option value="">{t("common.any")}</option>
              <option value="4">4.0+</option>
              <option value="4.5">4.5+</option>
              <option value="4.7">4.7+</option>
            </select>
          </div>
          <div className="field">
            <label htmlFor="gb">{t("guides.priceBasisLabel")}</label>
            <select id="gb" value={basis} onChange={(e) => updateParam("priceBasis", e.target.value)}>
              <option value="">{t("common.any")}</option>
              <option value="PerDay">{priceBasisLabel("PerDay", appLanguage)}</option>
              <option value="PerHour">{priceBasisLabel("PerHour", appLanguage)}</option>
              <option value="PerGroup">{priceBasisLabel("PerGroup", appLanguage)}</option>
              <option value="Fixed">{priceBasisLabel("Fixed", appLanguage)}</option>
            </select>
          </div>
          <label className="check-row">
            <input
              type="checkbox"
              checked={verifiedOnly}
              onChange={(e) => updateParam("verifiedOnly", e.target.checked ? "true" : "")}
            />
            <span>{t("guides.statusVerified")}</span>
          </label>
        </aside>

        <div>
          {loading ? (
            <LoadingState />
          ) : items.length === 0 ? (
            <EmptyState
              title={t("guides.emptyTitle")}
              text={t("guides.emptyText")}
              action={
                <button className="btn btn-ghost" type="button" onClick={() => setParams({})}>
                  {t("common.reset")}
                </button>
              }
            />
          ) : (
            <>
              {items.map((g) => (
                <article key={g.id} className="editorial-row">
                  <SafeImage src={null} alt={g.displayName} fallbackLabel={g.displayName} />
                  <div>
                    <VerifyBadge status={g.verificationStatus} />
                    <h2>
                      <Link to={`/guides/${g.id}`}>{g.displayName}</Link>
                    </h2>
                    <p>{g.bio}</p>
                    <p className="small muted">
                      {g.languages?.join(" · ")} · {regionLabel(g.serviceRegionCode, appLanguage)} ·{" "}
                      {g.isPriceUnknown || g.indicativeMinPrice == null
                        ? t("common.unknown")
                        : `${formatMoney(g.indicativeMinPrice, g.currency || "EGP", appLanguage)}${
                            g.priceBasis ? ` / ${priceBasisLabel(g.priceBasis, appLanguage)}` : ""
                          }`}{" "}
                      · {g.ratingAverage ?? 0} ({g.reviewCount ?? 0})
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
