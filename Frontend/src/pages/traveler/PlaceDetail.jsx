import { useCallback, useEffect, useState } from "react";
import { Link, useParams } from "react-router";
import {
  Badge,
  Breadcrumbs,
  EnglishContentNotice,
  ErrorBanner,
  EstimateNote,
  FavoriteButton,
  LoadingState,
  Modal,
  SafeImage,
  VerifyBadge,
} from "../../components/ui.jsx";
import { useApp } from "../../context/AppContext.jsx";
import { useToast } from "../../context/ToastContext.jsx";
import { useI18n } from "../../i18n/index.js";
import { moderationRepository, placesRepository } from "../../services/repositories/index.js";
import { resolveCatalogImage } from "../../services/repositories/catalogRepository.js";
import { formatDate, formatMoney, priceBasisLabel, regionLabel } from "../../utils/format.js";
import NotFound from "../general/NotFound.jsx";

export default function PlaceDetail() {
  const { kind: routeKind, slug: id } = useParams();
  const { isFavorite, toggleFavorite } = useApp();
  const { push } = useToast();
  const { language, t } = useI18n();
  const reasons = t("places.reportReasons");

  const [item, setItem] = useState(null);
  const [kind, setKind] = useState(routeKind || "");
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);
  const [notFound, setNotFound] = useState(false);

  const [open, setOpen] = useState(false);
  const [reason, setReason] = useState(reasons[0]);
  const [detail, setDetail] = useState("");
  const [reportError, setReportError] = useState("");
  const [reporting, setReporting] = useState(false);
  const [done, setDone] = useState(false);

  const load = useCallback(async () => {
    setLoading(true);
    setError(null);
    setNotFound(false);
    try {
      if (routeKind === "experience") {
        const act = await placesRepository.fetchActivity(id, language);
        setItem(act);
        setKind("experience");
      } else if (routeKind === "souvenir") {
        const shop = await placesRepository.fetchSouvenirShop(id, language);
        setItem(shop);
        setKind("souvenir");
      } else {
        try {
          const act = await placesRepository.fetchActivity(id, language);
          setItem(act);
          setKind("experience");
        } catch (err) {
          if (err?.status === 404) {
            const shop = await placesRepository.fetchSouvenirShop(id, language);
            setItem(shop);
            setKind("souvenir");
          } else {
            throw err;
          }
        }
      }
    } catch (err) {
      if (err?.status === 404 || err?.status === 400) setNotFound(true);
      else setError(err);
    } finally {
      setLoading(false);
    }
  }, [id, language, routeKind]);

  useEffect(() => {
    load();
  }, [load]);

  if (loading) return <LoadingState />;
  if (notFound) return <NotFound />;
  if (error || !item) return <div className="wrap" style={{ padding: "40px 0" }}><ErrorBanner error={error} onRetry={load} /></div>;

  const isShop = kind === "souvenir";
  const saved = isFavorite("places", item.id);

  const handleSellerLinkClick = () => {
    if (isShop && item.referralAttributionCode) {
      placesRepository.trackReferralClick(item.referralAttributionCode).catch(() => {});
    }
  };

  const report = async (e) => {
    e.preventDefault();
    setReportError("");
    if (detail.trim().length < 8) {
      setReportError(t("trust.errDetail"));
      return;
    }
    setReporting(true);
    try {
      await moderationRepository.submitReport({
        targetType: isShop ? "SouvenirShop" : "ActivityExperience",
        targetId: item.id,
        reasonCategory: reason,
        description: detail.trim(),
      });
      setDone(true);
      push(t("places.toastReport"));
    } catch (err) {
      setReportError(err?.message || "Could not submit report.");
    } finally {
      setReporting(false);
    }
  };

  const commercial = item.commercialStatus || "Editorial";
  const isPartner = commercial === "Partner";
  const isSponsored = commercial === "Sponsored" || Boolean(item.isSponsored);

  return (
    <>
      <Breadcrumbs
        items={[
          { href: "/", label: t("common.home") },
          { href: "/places", label: t("nav.places") },
          { label: item.name },
        ]}
      />
      <div className="wrap">
        <section className="detail-hero">
          <SafeImage
            src={resolveCatalogImage(`${item.regionCode}-${isShop ? "craft" : item.name}`)}
            alt={item.name}
            fallbackLabel={item.name}
          />
          <div className="detail-hero-copy">
            <div className="chip-row">
              <Badge>{t(`places.types.${kind}`)}</Badge>
              {isShop ? (
                <>
                  {isPartner ? (
                    <Badge tone="ok">{t("places.partnerListing")}</Badge>
                  ) : (
                    <Badge>{t("places.independentListing")}</Badge>
                  )}
                  {isSponsored ? <Badge tone="clay">{t("places.sponsoredPlacement")}</Badge> : null}
                </>
              ) : item.providerVerificationStatus ? (
                <VerifyBadge status={item.providerVerificationStatus} />
              ) : null}
            </div>
            <h1>{item.name}</h1>
            <p className="lede">{item.description}</p>
            <div className="cta-row">
              <FavoriteButton
                active={saved}
                onClick={() => {
                  toggleFavorite("places", { id: item.id, slug: item.id, name: item.name, kind });
                  push(saved ? t("favorites.toastRemovedGeneric") : t("favorites.toastAdded"));
                }}
              />
            </div>
          </div>
        </section>
        <EnglishContentNotice />
      </div>

      <div className="wrap detail-grid">
        <article>
          {item.practicalNotes ? <p>{item.practicalNotes}</p> : null}
          {item.shopDetails ? <p>{item.shopDetails}</p> : null}

          <p>
            <strong>{t("places.location")}</strong> {isShop ? item.addressOrArea : item.locationName}
          </p>
          <p>
            <strong>{t("places.region")}</strong> {regionLabel(item.regionCode, language)}
          </p>

          {!isShop ? (
            <>
              {item.durationMinutes ? (
                <p>
                  <strong>{t("attractions.estimatedTime")}</strong> {item.durationMinutes} min
                </p>
              ) : null}
              <EstimateNote>
                {item.isPriceUnknown || item.indicativeMinPrice == null
                  ? t("itinerary.costUnknown")
                  : `${formatMoney(item.indicativeMinPrice, item.currency || "EGP", language)}${
                      item.indicativeMaxPrice && item.indicativeMaxPrice !== item.indicativeMinPrice
                        ? `–${formatMoney(item.indicativeMaxPrice, item.currency || "EGP", language)}`
                        : ""
                    } (${priceBasisLabel(item.priceBasis, language)})`}{" "}
                · {t("places.defaultPriceNote")}
              </EstimateNote>
            </>
          ) : (
            <>
              <EstimateNote>{item.commercialDisclosureLabel || t("places.defaultPriceNote")}</EstimateNote>
              {item.products?.length ? (
                <section style={{ marginTop: 20 }}>
                  <h3>Souvenir Products</h3>
                  <div className="ledger-table">
                    {item.products.map((prod) => (
                      <div key={prod.id} className="ledger-row">
                        <span>
                          <strong>{prod.name}</strong>
                          <div className="small muted">{prod.description}</div>
                        </span>
                        <strong>
                          {prod.isPriceUnknown || prod.minPrice == null
                            ? t("common.unknown")
                            : `${formatMoney(prod.minPrice, prod.currency || "EGP", language)}${
                                prod.maxPrice && prod.maxPrice !== prod.minPrice
                                  ? `–${formatMoney(prod.maxPrice, prod.currency || "EGP", language)}`
                                  : ""
                              }`}
                        </strong>
                      </div>
                    ))}
                  </div>
                </section>
              ) : null}
              {item.contactOrSellerUrl ? (
                <p style={{ marginTop: 14 }}>
                  <a
                    href={item.contactOrSellerUrl}
                    target="_blank"
                    rel="noreferrer"
                    onClick={handleSellerLinkClick}
                  >
                    {t("places.externalContact")}
                  </a>
                </p>
              ) : null}
            </>
          )}

          {item.lastReviewedAt ? (
            <p className="small muted">{t("common.lastUpdated", { date: formatDate(item.lastReviewedAt, language) })}</p>
          ) : null}
          <button type="button" className="btn btn-ghost" onClick={() => setOpen(true)}>
            {t("places.reportListing")}
          </button>
        </article>

        <aside className="side-panel">
          <p className="kicker">{t("places.disclosureKicker")}</p>
          <p>
            {t("places.disclosureBase")}{" "}
            {isPartner ? t("places.disclosurePartner") : t("places.disclosureIndependent")}{" "}
            {isSponsored ? t("places.disclosureSponsored") : t("places.disclosureNotSponsored")}
          </p>
          <Link to="/trust-and-safety">{t("places.disclosureLink")}</Link>
        </aside>
      </div>

      {open ? (
        <Modal title={t("places.reportModalTitle")} onClose={() => setOpen(false)}>
          {done ? (
            <div className="success-box">{t("places.reportDone")}</div>
          ) : (
            <form onSubmit={report} className="filters" style={{ position: "static" }}>
              {reportError ? <div className="warn-banner">{reportError}</div> : null}
              <div className="field">
                <label htmlFor="rr">{t("places.reportReason")}</label>
                <select id="rr" value={reason} onChange={(e) => setReason(e.target.value)}>
                  {reasons.map((r) => (
                    <option key={r} value={r}>
                      {r}
                    </option>
                  ))}
                </select>
              </div>
              <div className="field">
                <label htmlFor="rd">{t("places.reportDetails")}</label>
                <textarea id="rd" value={detail} onChange={(e) => setDetail(e.target.value)} disabled={reporting} />
              </div>
              <button type="submit" className="btn btn-primary" disabled={reporting}>
                {reporting ? "Submitting..." : t("places.reportSubmit")}
              </button>
            </form>
          )}
        </Modal>
      ) : null}
    </>
  );
}
