import { Clock, ExternalLink, MapPin } from "lucide-react";
import { useCallback, useEffect, useState } from "react";
import { Link, useParams } from "react-router";
import {
  Breadcrumbs,
  EnglishContentNotice,
  ErrorBanner,
  EstimateNote,
  FavoriteButton,
  LoadingState,
  Modal,
  SafeImage,
  SourceLine,
  VerifyBadge,
} from "../../components/ui.jsx";
import { useApp } from "../../context/AppContext.jsx";
import { useToast } from "../../context/ToastContext.jsx";
import { useI18n } from "../../i18n/index.js";
import { catalogRepository, guidesRepository, moderationRepository } from "../../services/repositories/index.js";
import { resolveCatalogImage } from "../../services/repositories/catalogRepository.js";
import { formatDate, formatMoney, regionLabel } from "../../utils/format.js";
import NotFound from "../general/NotFound.jsx";

export default function AttractionDetail() {
  const { slug } = useParams();
  const { isFavorite, toggleFavorite } = useApp();
  const { push } = useToast();
  const { language, t } = useI18n();

  const [item, setItem] = useState(null);
  const [related, setRelated] = useState([]);
  const [guides, setGuides] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);
  const [notFound, setNotFound] = useState(false);

  const [reportOpen, setReportOpen] = useState(false);
  const reasons = t("places.reportReasons");
  const [reportReason, setReportReason] = useState(reasons[0]);
  const [reportDetail, setReportDetail] = useState("");
  const [reporting, setReporting] = useState(false);
  const [reportError, setReportError] = useState("");

  const load = useCallback(async () => {
    setLoading(true);
    setError(null);
    setNotFound(false);
    try {
      const detail = await catalogRepository.fetchAttraction(slug, language);
      setItem(detail);
      const [relRes, guidesRes] = await Promise.all([
        catalogRepository.fetchAttractions({ regionCode: detail.regionCode, locale: language, pageSize: 4 }),
        guidesRepository.fetchGuides({ regionCode: detail.regionCode, pageSize: 4 }),
      ]);
      setRelated((relRes?.items || []).filter((x) => x.id !== detail.id).slice(0, 3));
      setGuides(guidesRes?.items || []);
    } catch (err) {
      if (err?.status === 404) setNotFound(true);
      else setError(err);
    } finally {
      setLoading(false);
    }
  }, [language, slug]);

  useEffect(() => {
    load();
  }, [load]);

  if (loading) return <LoadingState />;
  if (notFound) return <NotFound />;
  if (error || !item) return <div className="wrap" style={{ padding: "40px 0" }}><ErrorBanner error={error} onRetry={load} /></div>;

  const saved = isFavorite("attractions", item.slug);
  const primaryCost = item.costEstimates?.[0];
  const primarySource = item.factSources?.[0];

  const submitReport = async (e) => {
    e.preventDefault();
    setReportError("");
    if (reportDetail.trim().length < 8) {
      setReportError(t("trust.errDetail"));
      return;
    }
    setReporting(true);
    try {
      await moderationRepository.submitReport({
        targetType: "Destination",
        targetId: item.id,
        reasonCategory: reportReason,
        description: reportDetail.trim(),
      });
      setReportOpen(false);
      setReportDetail("");
      push(t("places.toastReport"));
    } catch (err) {
      setReportError(err?.message || "Could not submit report.");
    } finally {
      setReporting(false);
    }
  };

  return (
    <>
      <Breadcrumbs
        items={[
          { href: "/", label: t("common.home") },
          { href: "/attractions", label: t("nav.attractions") },
          { label: item.name },
        ]}
      />
      <div className="wrap">
        <section className="detail-hero">
          <SafeImage
            src={resolveCatalogImage(item.slug, item.media)}
            alt={item.media?.[0]?.altText || item.name}
            fallbackLabel={item.name}
          />
          <div className="detail-hero-copy">
            <p className="kicker">
              {regionLabel(item.regionCode, language)} · {item.category}
            </p>
            <h1>{item.name}</h1>
            <p className="lede">{item.summary}</p>
            <div className="cta-row">
              <FavoriteButton
                active={saved}
                label={t("attractions.saveAttraction")}
                onClick={() => {
                  toggleFavorite("attractions", { id: item.id, slug: item.slug, name: item.name });
                  push(saved ? t("favorites.toastRemovedGeneric") : t("favorites.toastAdded"));
                }}
              />
              <button type="button" className="btn btn-ghost" onClick={() => setReportOpen(true)}>
                {t("places.reportListing")}
              </button>
            </div>
          </div>
        </section>
        <EnglishContentNotice />
      </div>

      <div className="wrap detail-grid">
        <article className="detail-main">
          <section className="detail-section">
            <h2>{t("attractions.visitGuidance")}</h2>
            <p>{item.description}</p>
            {item.practicalTips ? <p className="small muted">{item.practicalTips}</p> : null}
            {item.openingHoursSummary ? (
              <p className="small">
                <strong>Hours:</strong> {item.openingHoursSummary}
              </p>
            ) : null}
            {item.accessibilityNotes ? (
              <p className="small muted">{item.accessibilityNotes}</p>
            ) : null}

            <div className="detail-facts" style={{ gridTemplateColumns: "repeat(2, minmax(0, 1fr))" }}>
              <div className="detail-fact">
                <MapPin size={18} aria-hidden="true" />
                <div>
                  <strong>{t("attractions.location").replace(/:$/, "")}</strong>
                  <span>{item.areaName}</span>
                </div>
              </div>
              <div className="detail-fact">
                <Clock size={18} aria-hidden="true" />
                <div>
                  <strong>{t("attractions.estimatedTime").replace(/:$/, "")}</strong>
                  <span>{item.estimatedVisitMinutes ? `${item.estimatedVisitMinutes} min` : t("common.unknown")}</span>
                </div>
              </div>
            </div>

            <EstimateNote>
              {primaryCost && !primaryCost.isUnknown
                ? `${formatMoney(primaryCost.minAmount, primaryCost.currency, language)}${
                    primaryCost.maxAmount && primaryCost.maxAmount !== primaryCost.minAmount
                      ? `–${formatMoney(primaryCost.maxAmount, primaryCost.currency, language)}`
                      : ""
                  }${primaryCost.inclusionsNote ? ` (${primaryCost.inclusionsNote})` : ""}`
                : t("itinerary.costUnknown")}
              . {item.externalTicketDisclosure || t("attractions.estimateSuffix")}
            </EstimateNote>

            {item.officialTicketUrl ? (
              <p>
                <a className="btn btn-ghost" href={item.officialTicketUrl} target="_blank" rel="noreferrer">
                  {t("attractions.officialTicketInfo")} <ExternalLink size={16} />
                </a>
              </p>
            ) : (
              <p className="muted">{t("attractions.noOfficialTicket")}</p>
            )}

            {primarySource ? (
              <SourceLine
                source={{ label: primarySource.factValue || primarySource.sourceType, url: primarySource.sourceUrl }}
                lastReviewed={formatDate(item.lastReviewedAt || primarySource.verifiedAt, language)}
              />
            ) : null}
          </section>

          {item.highlights?.length ? (
            <section className="detail-section">
              <h3>{t("attractions.highlights")}</h3>
              <ul className="detail-highlights">
                {item.highlights.map((h) => (
                  <li key={h}>{h}</li>
                ))}
              </ul>
            </section>
          ) : null}

          {related.length ? (
            <section className="detail-section">
              <h3>{t("attractions.relatedAttractions")}</h3>
              <div className="nearby-grid">
                {related.map((a) => (
                  <Link key={a.id} to={`/attractions/${a.slug}`} className="nearby-card">
                    <strong>{a.name}</strong>
                    <span className="small muted">{a.areaName}</span>
                  </Link>
                ))}
              </div>
            </section>
          ) : null}
        </article>

        <aside className="side-panel">
          <p className="kicker" style={{ margin: 0 }}>
            {t("attractions.nearbyGuides")}
          </p>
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

      {reportOpen ? (
        <Modal title={t("places.reportModalTitle")} onClose={() => setReportOpen(false)}>
          <form onSubmit={submitReport} className="filters" style={{ position: "static" }}>
            {reportError ? <div className="warn-banner">{reportError}</div> : null}
            <div className="field">
              <label htmlFor="att-rr">{t("places.reportReason")}</label>
              <select id="att-rr" value={reportReason} onChange={(e) => setReportReason(e.target.value)}>
                {reasons.map((r) => (
                  <option key={r} value={r}>
                    {r}
                  </option>
                ))}
              </select>
            </div>
            <div className="field">
              <label htmlFor="att-rd">{t("places.reportDetails")}</label>
              <textarea
                id="att-rd"
                value={reportDetail}
                onChange={(e) => setReportDetail(e.target.value)}
                disabled={reporting}
              />
            </div>
            <button type="submit" className="btn btn-primary" disabled={reporting}>
              {reporting ? "Submitting..." : t("places.reportSubmit")}
            </button>
          </form>
        </Modal>
      ) : null}
    </>
  );
}
