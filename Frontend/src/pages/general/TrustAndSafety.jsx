import { useEffect, useState } from "react";
import { Chip } from "../../components/ui.jsx";
import { useToast } from "../../context/ToastContext.jsx";
import { useI18n } from "../../i18n/index.js";
import {
  catalogRepository,
  guidesRepository,
  moderationRepository,
  placesRepository,
} from "../../services/repositories/index.js";

const GUID_REGEX = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export default function TrustAndSafety() {
  const { push } = useToast();
  const { language, t } = useI18n();
  const [mode, setMode] = useState("report");
  const [targetType, setTargetType] = useState("Provider");
  const [targetId, setTargetId] = useState("");
  const [reason, setReason] = useState("");
  const [detail, setDetail] = useState("");
  const [reportCaseId, setReportCaseId] = useState("");
  const [candidates, setCandidates] = useState([]);
  const [errors, setErrors] = useState({});
  const [submitting, setSubmitting] = useState(false);
  const [submittedResult, setSubmittedResult] = useState(null);

  const sections = t("trust.sections");
  const reasons = t("trust.reasons");

  useEffect(() => {
    let active = true;
    const loadTargets = async () => {
      try {
        if (targetType === "Provider") {
          const res = await guidesRepository.fetchGuides({ pageSize: 25 });
          if (active) setCandidates((res?.items || []).map((x) => ({ id: x.id, label: x.displayName })));
        } else if (targetType === "Destination") {
          const res = await catalogRepository.fetchAttractions({ locale: language, pageSize: 25 });
          if (active) setCandidates((res?.items || []).map((x) => ({ id: x.id, label: x.name })));
        } else if (targetType === "ActivityExperience") {
          const res = await placesRepository.fetchActivities({ locale: language, pageSize: 25 });
          if (active) setCandidates((res?.items || []).map((x) => ({ id: x.id, label: x.name })));
        } else if (targetType === "SouvenirShop") {
          const res = await placesRepository.fetchSouvenirShops({ locale: language, pageSize: 25 });
          if (active) setCandidates((res?.items || []).map((x) => ({ id: x.id, label: x.name })));
        } else {
          if (active) setCandidates([]);
        }
      } catch {
        if (active) setCandidates([]);
      }
    };
    loadTargets();
    return () => {
      active = false;
    };
  }, [language, targetType]);

  const submit = async (e) => {
    e.preventDefault();
    const next = {};
    if (!GUID_REGEX.test(targetId.trim())) next.targetId = "Select a listing or enter a valid entity GUID.";
    if (mode === "report" && !reason.trim()) next.reason = t("trust.errReason");
    if (detail.trim().length < 10) next.detail = t("trust.errDetail");
    setErrors(next);
    if (Object.keys(next).length) return;

    setSubmitting(true);
    try {
      if (mode === "report") {
        const created = await moderationRepository.submitReport({
          targetType,
          targetId: targetId.trim(),
          reasonCategory: reason.trim(),
          description: detail.trim(),
        });
        setSubmittedResult(`Report ${created.caseNumber} submitted (${created.status}).`);
        push(t("trust.toastReport"));
      } else {
        const created = await moderationRepository.submitDispute({
          targetType,
          targetId: targetId.trim(),
          reportCaseId: reportCaseId.trim() || null,
          details: detail.trim(),
        });
        setSubmittedResult(`Dispute ${created.id} submitted (${created.status}).`);
        push("Dispute submitted");
      }
      setDetail("");
    } catch (err) {
      setErrors({ form: err?.message || "Submission failed." });
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="wrap" style={{ paddingBottom: 72 }}>
      <p className="kicker" style={{ marginTop: 28 }}>
        {t("trust.kicker")}
      </p>
      <h1>{t("trust.title")}</h1>
      <div className="reading">
        {sections.map((s) => (
          <section key={s.title}>
            <h2>{s.title}</h2>
            <p>{s.body}</p>
          </section>
        ))}
      </div>

      <div className="chip-row" style={{ marginTop: 28 }}>
        <Chip
          active={mode === "report"}
          onClick={() => {
            setMode("report");
            setSubmittedResult(null);
            setErrors({});
          }}
        >
          {t("trust.submitReport")}
        </Chip>
        <Chip
          active={mode === "dispute"}
          onClick={() => {
            setMode("dispute");
            setSubmittedResult(null);
            setErrors({});
          }}
        >
          Submit correction / dispute
        </Chip>
      </div>

      {submittedResult ? (
        <div className="success-box" style={{ marginTop: 18 }}>
          {submittedResult}
        </div>
      ) : (
        <form className="form-card" style={{ marginTop: 18 }} onSubmit={submit}>
          {errors.form ? <div className="warn-banner">{errors.form}</div> : null}
          <div className="field">
            <label htmlFor="tt">{t("trust.whatReporting")}</label>
            <select
              id="tt"
              value={targetType}
              onChange={(e) => {
                setTargetType(e.target.value);
                setTargetId("");
              }}
            >
              <option value="Provider">{t("trust.targetTypes.guide")}</option>
              <option value="Destination">{t("trust.targetTypes.attraction")}</option>
              <option value="ActivityExperience">{t("places.types.experience")}</option>
              <option value="SouvenirShop">{t("places.types.souvenir")}</option>
              <option value="Review">Review</option>
            </select>
          </div>
          {candidates.length > 0 ? (
            <div className="field">
              <label htmlFor="ts">Listing</label>
              <select id="ts" value={targetId} onChange={(e) => setTargetId(e.target.value)}>
                <option value="">{t("trust.select")}</option>
                {candidates.map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.label}
                  </option>
                ))}
              </select>
            </div>
          ) : null}
          <div className="field">
            <label htmlFor="tn">Entity ID (GUID)</label>
            <input
              id="tn"
              value={targetId}
              onChange={(e) => setTargetId(e.target.value)}
              placeholder="xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx"
              disabled={submitting}
            />
            {errors.targetId ? <span className="field-error">{errors.targetId}</span> : null}
          </div>
          {mode === "report" ? (
            <div className="field">
              <label htmlFor="tr">{t("trust.reason")}</label>
              <select id="tr" value={reason} onChange={(e) => setReason(e.target.value)} disabled={submitting}>
                <option value="">{t("trust.select")}</option>
                {reasons.map((r) => (
                  <option key={r} value={r}>
                    {r}
                  </option>
                ))}
              </select>
              {errors.reason ? <span className="field-error">{errors.reason}</span> : null}
            </div>
          ) : (
            <div className="field">
              <label htmlFor="trc">Related Report Case ID (optional GUID)</label>
              <input
                id="trc"
                value={reportCaseId}
                onChange={(e) => setReportCaseId(e.target.value)}
                disabled={submitting}
              />
            </div>
          )}
          <div className="field">
            <label htmlFor="td">{t("trust.whatHappened")}</label>
            <textarea id="td" value={detail} onChange={(e) => setDetail(e.target.value)} disabled={submitting} />
            {errors.detail ? <span className="field-error">{errors.detail}</span> : null}
          </div>
          <button className="btn btn-primary" type="submit" disabled={submitting}>
            {submitting ? "Submitting..." : mode === "report" ? t("trust.submitReport") : "Submit dispute"}
          </button>
        </form>
      )}
    </div>
  );
}
