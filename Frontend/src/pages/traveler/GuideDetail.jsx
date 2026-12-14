import { useCallback, useEffect, useState } from "react";
import { Link, useParams } from "react-router";
import {
  Badge,
  Breadcrumbs,
  EnglishContentNotice,
  ErrorBanner,
  FavoriteButton,
  LoadingState,
  Modal,
  SafeImage,
  VerifyBadge,
} from "../../components/ui.jsx";
import { useApp } from "../../context/AppContext.jsx";
import { useToast } from "../../context/ToastContext.jsx";
import { useI18n } from "../../i18n/index.js";
import { guidesRepository, moderationRepository } from "../../services/repositories/index.js";
import { formatDate, formatMoney, priceBasisLabel, regionLabel } from "../../utils/format.js";
import NotFound from "../general/NotFound.jsx";

export default function GuideDetail() {
  const { slug: guideId } = useParams();
  const { isFavorite, toggleFavorite, user, hasRole } = useApp();
  const { push } = useToast();
  const { language, t } = useI18n();

  const [guide, setGuide] = useState(null);
  const [reviews, setReviews] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);
  const [notFound, setNotFound] = useState(false);

  const [inquiryForm, setInquiryForm] = useState({ preferredDates: "", partySize: "2", message: "" });
  const [inquiryErr, setInquiryErr] = useState("");
  const [inquirySending, setInquirySending] = useState(false);
  const [sentInquiry, setSentInquiry] = useState(null);

  const [reviewForm, setReviewForm] = useState({ rating: "5", comment: "", inquiryId: "" });
  const [reviewSending, setReviewSending] = useState(false);
  const [reviewMsg, setReviewMsg] = useState("");
  const [reviewErr, setReviewErr] = useState("");

  const [reportOpen, setReportOpen] = useState(false);
  const reasons = t("trust.reasons");
  const [reportReason, setReportReason] = useState(reasons[0]);
  const [reportDetail, setReportDetail] = useState("");
  const [reportErr, setReportErr] = useState("");
  const [reporting, setReporting] = useState(false);

  const load = useCallback(async () => {
    setLoading(true);
    setError(null);
    setNotFound(false);
    try {
      const [detail, revRes] = await Promise.all([
        guidesRepository.fetchGuide(guideId),
        moderationRepository.fetchReviews("Provider", guideId, 1, 20),
      ]);
      setGuide(detail);
      setReviews(revRes?.items || []);
    } catch (err) {
      if (err?.status === 404 || err?.status === 400) setNotFound(true);
      else setError(err);
    } finally {
      setLoading(false);
    }
  }, [guideId]);

  useEffect(() => {
    load();
  }, [load]);

  if (loading) return <LoadingState />;
  if (notFound) return <NotFound />;
  if (error || !guide) return <div className="wrap" style={{ padding: "40px 0" }}><ErrorBanner error={error} onRetry={load} /></div>;

  const saved = isFavorite("guides", guide.id);
  const canInquire = hasRole("Traveler", "Admin");

  const submitInquiry = async (e) => {
    e.preventDefault();
    setInquiryErr("");
    if (inquiryForm.preferredDates.trim().length < 3) {
      setInquiryErr("Enter preferred dates.");
      return;
    }
    if (inquiryForm.message.trim().length < 10) {
      setInquiryErr(t("guides.errMessage"));
      return;
    }
    setInquirySending(true);
    try {
      const created = await guidesRepository.createInquiry({
        providerId: guide.id,
        itineraryId: null,
        preferredDates: inquiryForm.preferredDates.trim(),
        partySize: Math.max(1, Number(inquiryForm.partySize) || 1),
        message: inquiryForm.message.trim(),
      });
      setSentInquiry(created);
      push(t("guides.toastInquiry"));
    } catch (err) {
      setInquiryErr(err?.message || "Could not send inquiry.");
    } finally {
      setInquirySending(false);
    }
  };

  const submitReview = async (e) => {
    e.preventDefault();
    setReviewErr("");
    setReviewMsg("");
    if (!reviewForm.comment.trim()) {
      setReviewErr("Please enter a review comment.");
      return;
    }
    setReviewSending(true);
    try {
      const created = await moderationRepository.submitReview({
        targetType: "Provider",
        targetId: guide.id,
        inquiryId: reviewForm.inquiryId.trim() || null,
        rating: Number(reviewForm.rating) || 5,
        comment: reviewForm.comment.trim(),
      });
      setReviewForm({ rating: "5", comment: "", inquiryId: "" });
      setReviewMsg(
        created.moderationStatus === "Approved"
          ? "Review published."
          : "Review submitted for moderator/admin confirmation.",
      );
      await load();
    } catch (err) {
      setReviewErr(err?.message || "Could not submit review.");
    } finally {
      setReviewSending(false);
    }
  };

  const submitReport = async (e) => {
    e.preventDefault();
    setReportErr("");
    if (reportDetail.trim().length < 8) {
      setReportErr(t("trust.errDetail"));
      return;
    }
    setReporting(true);
    try {
      await moderationRepository.submitReport({
        targetType: "Provider",
        targetId: guide.id,
        reasonCategory: reportReason,
        description: reportDetail.trim(),
      });
      setReportOpen(false);
      setReportDetail("");
      push(t("trust.toastReport"));
    } catch (err) {
      setReportErr(err?.message || "Could not submit report.");
    } finally {
      setReporting(false);
    }
  };

  return (
    <>
      <Breadcrumbs
        items={[
          { href: "/", label: t("common.home") },
          { href: "/guides", label: t("nav.guides") },
          { label: guide.displayName },
        ]}
      />
      <div className="wrap">
        <EnglishContentNotice />
      </div>
      <div className="wrap profile-head">
        <SafeImage src={null} alt={guide.displayName} fallbackLabel={guide.displayName} />
        <div>
          <VerifyBadge status={guide.verificationStatus} />
          <h1>{guide.displayName}</h1>
          <p className="lede">{guide.bio}</p>
          <p>
            <strong>{t("guides.languages")}</strong> {guide.languages?.join(", ")}
          </p>
          <p>
            <strong>{t("guides.specialties")}</strong> {guide.specialties?.join(", ")}
          </p>
          <p>
            <strong>{t("guides.serviceArea")}</strong> {regionLabel(guide.serviceRegionCode, language)}
          </p>
          <p>
            <strong>{t("guides.priceBasis")}</strong>{" "}
            {guide.isPriceUnknown || guide.indicativeMinPrice == null
              ? t("common.unknown")
              : `${formatMoney(guide.indicativeMinPrice, guide.currency || "EGP", language)}${
                  guide.indicativeMaxPrice && guide.indicativeMaxPrice !== guide.indicativeMinPrice
                    ? `–${formatMoney(guide.indicativeMaxPrice, guide.currency || "EGP", language)}`
                    : ""
                } (${priceBasisLabel(guide.priceBasis, language)})`}
          </p>
          <p>
            <strong>{t("guides.rating")}</strong> {guide.ratingAverage ?? 0} ({guide.reviewCount ?? 0})
            {guide.availabilityNotes ? ` · ${guide.availabilityNotes}` : ""}
          </p>
          {guide.verificationMethod ? <p className="small muted">{guide.verificationMethod}</p> : null}
          <div className="cta-row">
            <FavoriteButton
              active={saved}
              label={t("guides.saveGuide")}
              onClick={() => {
                toggleFavorite("guides", { id: guide.id, slug: guide.id, name: guide.displayName });
                push(saved ? t("favorites.toastRemovedGeneric") : t("favorites.toastAdded"));
              }}
            />
            <button type="button" className="btn btn-ghost" onClick={() => setReportOpen(true)}>
              {t("places.reportListing")}
            </button>
          </div>
        </div>
      </div>

      <div className="wrap detail-grid">
        <section>
          <h2>{t("guides.reviews")}</h2>
          {reviews.length === 0 ? <p className="muted">No published reviews yet.</p> : null}
          {reviews.map((r) => (
            <article key={r.id} style={{ padding: "16px 0", borderBottom: "1px solid var(--line)" }}>
              <div className="chip-row">
                <strong>{r.rating}/5</strong>
                <span className="small muted">{formatDate(r.createdAt, language)}</span>
                {r.isServiceConfirmed ? <Badge tone="ok">Service confirmed</Badge> : null}
              </div>
              <p>{r.comment}</p>
            </article>
          ))}

          {user ? (
            <form onSubmit={submitReview} className="form-card" style={{ marginTop: 24 }}>
              <h3>Leave a review</h3>
              {reviewErr ? <div className="warn-banner">{reviewErr}</div> : null}
              {reviewMsg ? <div className="success-box">{reviewMsg}</div> : null}
              <div className="field">
                <label htmlFor="rv-rating">Rating</label>
                <select
                  id="rv-rating"
                  value={reviewForm.rating}
                  onChange={(e) => setReviewForm({ ...reviewForm, rating: e.target.value })}
                >
                  {[5, 4, 3, 2, 1].map((n) => (
                    <option key={n} value={n}>
                      {n} / 5
                    </option>
                  ))}
                </select>
              </div>
              <div className="field">
                <label htmlFor="rv-inq">Completed inquiry ID (optional)</label>
                <input
                  id="rv-inq"
                  value={reviewForm.inquiryId}
                  onChange={(e) => setReviewForm({ ...reviewForm, inquiryId: e.target.value })}
                  placeholder="Optional inquiry GUID for auto-approval"
                />
              </div>
              <div className="field">
                <label htmlFor="rv-comment">Comment</label>
                <textarea
                  id="rv-comment"
                  value={reviewForm.comment}
                  onChange={(e) => setReviewForm({ ...reviewForm, comment: e.target.value })}
                  disabled={reviewSending}
                />
              </div>
              <button type="submit" className="btn btn-ghost" disabled={reviewSending}>
                {reviewSending ? "Submitting..." : "Submit review"}
              </button>
            </form>
          ) : null}
        </section>

        <section className="side-panel">
          <h2>{t("guides.inquire")}</h2>
          <p className="small">{t("guides.inquireNote")}</p>
          {!guide.inquiryAvailable ? (
            <p className="muted">This guide is currently not accepting new inquiries.</p>
          ) : !canInquire ? (
            <div>
              <p className="small muted">Sign in with a Traveler account to send an inquiry.</p>
              <Link className="btn btn-primary" to="/sign-in" state={{ from: `/guides/${guide.id}` }}>
                {t("nav.signIn")}
              </Link>
            </div>
          ) : sentInquiry ? (
            <div className="success-box">
              {t("guides.inquiryRecorded")}
              <div className="small muted" style={{ marginTop: 8 }}>
                ID: <code>{sentInquiry.id}</code> · {sentInquiry.responseExpectationNote}
              </div>
            </div>
          ) : (
            <form onSubmit={submitInquiry} className="filters" style={{ position: "static" }}>
              {inquiryErr ? <div className="warn-banner">{inquiryErr}</div> : null}
              <div className="field">
                <label htmlFor="id">{t("guides.fieldDates")}</label>
                <input
                  id="id"
                  value={inquiryForm.preferredDates}
                  onChange={(e) => setInquiryForm({ ...inquiryForm, preferredDates: e.target.value })}
                  placeholder="e.g. 2026-12-20 to 2026-12-21"
                  disabled={inquirySending}
                />
              </div>
              <div className="field">
                <label htmlFor="ip">{t("planner.partySizeLabel")}</label>
                <input
                  id="ip"
                  type="number"
                  min="1"
                  max="30"
                  value={inquiryForm.partySize}
                  onChange={(e) => setInquiryForm({ ...inquiryForm, partySize: e.target.value })}
                  disabled={inquirySending}
                />
              </div>
              <div className="field">
                <label htmlFor="im">{t("guides.fieldMessage")}</label>
                <textarea
                  id="im"
                  value={inquiryForm.message}
                  onChange={(e) => setInquiryForm({ ...inquiryForm, message: e.target.value })}
                  disabled={inquirySending}
                />
              </div>
              <button type="submit" className="btn btn-primary" disabled={inquirySending}>
                {inquirySending ? "Sending..." : t("guides.sendInquiry")}
              </button>
            </form>
          )}
        </section>
      </div>

      {reportOpen ? (
        <Modal title={t("places.reportModalTitle")} onClose={() => setReportOpen(false)}>
          <form onSubmit={submitReport} className="filters" style={{ position: "static" }}>
            {reportErr ? <div className="warn-banner">{reportErr}</div> : null}
            <div className="field">
              <label htmlFor="g-rr">{t("places.reportReason")}</label>
              <select id="g-rr" value={reportReason} onChange={(e) => setReportReason(e.target.value)}>
                {reasons.map((r) => (
                  <option key={r} value={r}>
                    {r}
                  </option>
                ))}
              </select>
            </div>
            <div className="field">
              <label htmlFor="g-rd">{t("places.reportDetails")}</label>
              <textarea
                id="g-rd"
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
