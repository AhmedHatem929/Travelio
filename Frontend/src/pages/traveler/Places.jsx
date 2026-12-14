import { useCallback, useEffect, useState } from "react";
import { Link, useSearchParams } from "react-router";
import {
  Badge,
  Chip,
  EmptyState,
  EnglishContentNotice,
  ErrorBanner,
  LoadingState,
  SafeImage,
} from "../../components/ui.jsx";
import { useI18n } from "../../i18n/index.js";
import { placesRepository } from "../../services/repositories/index.js";
import { resolveCatalogImage } from "../../services/repositories/catalogRepository.js";
import { formatMoney, normalizeRegionCode, priceBasisLabel, regionLabel } from "../../utils/format.js";

export default function Places() {
  const { language, t } = useI18n();
  const [params, setParams] = useSearchParams();
  const [activities, setActivities] = useState([]);
  const [shops, setShops] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);

  const kind = params.get("type") || "";
  const region = normalizeRegionCode(params.get("region") || "");
  const commercialStatus = params.get("commercialStatus") || "";
  const q = params.get("q") || "";

  const updateParam = (key, val) => {
    const next = new URLSearchParams(params);
    if (!val) next.delete(key);
    else next.set(key, val);
    setParams(next);
  };

  const load = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const fetchAct = !kind || kind === "experience";
      const fetchShop = !kind || kind === "souvenir";
      const [actRes, shopRes] = await Promise.all([
        fetchAct
          ? placesRepository.fetchActivities({ search: q, regionCode: region, locale: language, pageSize: 24 })
          : Promise.resolve({ items: [] }),
        fetchShop
          ? placesRepository.fetchSouvenirShops({
              search: q,
              regionCode: region,
              commercialStatus: commercialStatus || undefined,
              locale: language,
              pageSize: 24,
            })
          : Promise.resolve({ items: [] }),
      ]);
      setActivities(actRes?.items || []);
      setShops(shopRes?.items || []);
    } catch (err) {
      setError(err);
    } finally {
      setLoading(false);
    }
  }, [commercialStatus, kind, language, q, region]);

  useEffect(() => {
    load();
  }, [load]);

  const combined = [
    ...(kind === "souvenir" ? [] : activities).map((a) => ({
      id: a.id,
      kind: "experience",
      name: a.name,
      regionCode: a.regionCode,
      subtitle:
        a.isPriceUnknown || a.indicativeMinPrice == null
          ? t("common.unknown")
          : `${formatMoney(a.indicativeMinPrice, a.currency || "EGP", language)}${
              a.priceBasis ? ` / ${priceBasisLabel(a.priceBasis, language)}` : ""
            }`,
      commercialStatus: "Editorial",
      imageKey: `${a.regionCode}-${a.name}`,
    })),
    ...(kind === "experience" || commercialStatus === "Editorial" && kind === "experience"
      ? []
      : shops
    ).map((s) => ({
      id: s.id,
      kind: "souvenir",
      name: s.name,
      regionCode: s.regionCode,
      subtitle: s.commercialDisclosureLabel || s.addressOrArea,
      commercialStatus: s.commercialStatus,
      imageKey: `${s.regionCode}-craft`,
    })),
  ].filter((item) => {
    if (!commercialStatus) return true;
    return String(item.commercialStatus).toLowerCase() === commercialStatus.toLowerCase();
  });

  return (
    <div className="wrap-wide" style={{ paddingBottom: 64 }}>
      <p className="kicker" style={{ marginTop: 28 }}>
        {t("places.kicker")}
      </p>
      <h1>{t("places.title")}</h1>
      <p className="lede">
        {language === "ar"
          ? "الأنشطة والتجارب السياحية ومتاجر الهدايا التذكارية المعتمدة في القاهرة والجيزة والأقصر وأسوان."
          : "Curated experiences and labeled souvenir shops across Cairo & Giza, Luxor, and Aswan. Partner and sponsored placements are explicitly marked; no booking or payment is collected."}
      </p>
      <EnglishContentNotice />
      <ErrorBanner error={error} onRetry={load} />

      <div className="chip-row" style={{ margin: "18px 0 28px" }}>
        {[
          { key: "", label: t("common.allTypes") },
          { key: "experience", label: t("places.types.experience") },
          { key: "souvenir", label: t("places.types.souvenir") },
        ].map((tp) => (
          <Chip key={tp.key || "all"} active={kind === tp.key} onClick={() => updateParam("type", tp.key)}>
            {tp.label}
          </Chip>
        ))}
      </div>

      <div className="catalog-layout">
        <aside className="filters">
          <div className="field">
            <label htmlFor="pq">{t("attractions.searchLabel")}</label>
            <input id="pq" value={q} onChange={(e) => updateParam("q", e.target.value)} />
          </div>
          <div className="field">
            <label htmlFor="pr">{t("places.regionLabel")}</label>
            <select id="pr" value={region} onChange={(e) => updateParam("region", e.target.value)}>
              <option value="">{t("common.any")}</option>
              <option value="cairo-giza">{t("regions.cairoGiza")}</option>
              <option value="luxor">{t("regions.luxor")}</option>
              <option value="aswan">{t("regions.aswan")}</option>
            </select>
          </div>
          <div className="field">
            <label htmlFor="pa">{t("places.partnerLabel")}</label>
            <select
              id="pa"
              value={commercialStatus}
              onChange={(e) => updateParam("commercialStatus", e.target.value)}
            >
              <option value="">{t("common.any")}</option>
              <option value="Partner">{t("places.partner")}</option>
              <option value="Sponsored">{t("places.sponsored")}</option>
              <option value="Editorial">{t("places.partnerNo")}</option>
            </select>
          </div>
        </aside>

        <div>
          {loading ? (
            <LoadingState />
          ) : combined.length === 0 ? (
            <EmptyState
              title={t("places.emptyTitle")}
              text={t("places.emptyText")}
              action={
                <button type="button" className="btn btn-ghost" onClick={() => setParams({})}>
                  {t("common.reset")}
                </button>
              }
            />
          ) : (
            <div className="place-mosaic">
              {combined.map((p) => (
                <Link key={`${p.kind}-${p.id}`} to={`/places/${p.kind}/${p.id}`} className="place-tile">
                  <SafeImage src={resolveCatalogImage(p.imageKey)} alt={p.name} fallbackLabel={p.name} />
                  <span>
                    <strong>{p.name}</strong>
                    <div className="small">
                      {t(`places.types.${p.kind}`)} · {regionLabel(p.regionCode, language)}
                      {p.commercialStatus === "Sponsored" ? ` · ${t("places.sponsored")}` : ""}
                      {p.commercialStatus === "Partner" ? ` · ${t("places.partner")}` : ""}
                    </div>
                    <div className="small muted">{p.subtitle}</div>
                  </span>
                </Link>
              ))}
            </div>
          )}
          <div style={{ marginTop: 24 }} className="chip-row">
            <Badge tone="clay">{t("places.sponsored")}</Badge>
            <span className="small muted">{t("places.sponsoredLegend")}</span>
          </div>
        </div>
      </div>
    </div>
  );
}
