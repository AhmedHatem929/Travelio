import { useEffect, useState } from "react";
import { useNavigate, useSearchParams } from "react-router";
import { Chip } from "../../components/ui.jsx";
import { useApp } from "../../context/AppContext.jsx";
import { useToast } from "../../context/ToastContext.jsx";
import { useI18n } from "../../i18n/index.js";
import { planningRepository } from "../../services/repositories/index.js";
import { normalizeRegionCode } from "../../utils/format.js";

const INTERESTS = [
  "history",
  "architecture",
  "museums",
  "markets",
  "nile",
  "culture",
  "photography",
  "slow-travel",
  "walking",
  "family",
];

const DEFAULT_AREAS = {
  "cairo-giza": "Downtown Cairo",
  luxor: "Luxor East Bank",
  aswan: "Aswan Corniche",
};

const empty = {
  mode: "duration",
  startDate: "",
  endDate: "",
  durationDays: "3",
  regionCode: "cairo-giza",
  startArea: "Downtown Cairo",
  partySize: "2",
  budgetAmount: "15000",
  budgetCurrency: "EGP",
  interests: ["history", "architecture"],
  pace: "Moderate",
  accessibilityRequired: false,
  includeTourGuide: true,
  preferredGuideLanguage: "English",
  includeOptionalSouvenirs: false,
  useAiWhenAvailable: true,
  title: "",
};

function normalizePace(pace) {
  const lower = String(pace || "moderate").toLowerCase();
  if (lower === "slow" || lower === "relaxed") return "Relaxed";
  if (lower === "full" || lower === "packed") return "Packed";
  return "Moderate";
}

export default function Plan() {
  const { planner, setPlanner, setItinerary, setActiveItineraryId } = useApp();
  const { push } = useToast();
  const { t } = useI18n();
  const [searchParams] = useSearchParams();
  const navigate = useNavigate();

  const initialRegion = normalizeRegionCode(searchParams.get("region") || planner?.regionCode || "cairo-giza");
  const [step, setStep] = useState(planner?.step || 1);
  const [form, setForm] = useState({
    ...empty,
    ...(planner || {}),
    regionCode: initialRegion || "cairo-giza",
    startArea: planner?.startArea || DEFAULT_AREAS[initialRegion] || "Downtown Cairo",
    pace: normalizePace(planner?.pace),
  });
  const [errors, setErrors] = useState({});
  const [submitting, setSubmitting] = useState(false);

  useEffect(() => {
    const paramRegion = normalizeRegionCode(searchParams.get("region") || "");
    if (paramRegion && DEFAULT_AREAS[paramRegion]) {
      setForm((prev) => ({
        ...prev,
        regionCode: paramRegion,
        startArea: DEFAULT_AREAS[paramRegion],
      }));
    }
  }, [searchParams]);

  const steps = t("planner.steps");

  const save = (nextForm, nextStep) => {
    const payload = { ...nextForm, step: nextStep };
    setForm(payload);
    setPlanner(payload);
    setStep(nextStep);
  };

  const validate = (n) => {
    const e = {};
    if (n === 1) {
      if (form.mode === "dates") {
        if (!form.startDate) e.startDate = t("planner.errors.startDate");
        if (!form.endDate) e.endDate = t("planner.errors.endDate");
        if (form.startDate && form.endDate && form.endDate < form.startDate) {
          e.endDate = t("planner.errors.endAfterStart");
        }
      } else {
        const d = Number(form.durationDays);
        if (!d || d < 1 || d > 14) e.durationDays = "Enter between 1 and 14 days.";
      }
      if (!form.startArea.trim()) e.startArea = "Enter a starting area.";
    }
    if (n === 2) {
      const p = Number(form.partySize);
      const b = Number(form.budgetAmount);
      if (!p || p < 1 || p > 30) e.partySize = "Party size must be between 1 and 30.";
      if (!b || b <= 0) e.budgetAmount = t("planner.errors.budget");
    }
    if (n === 3 && (!form.interests || form.interests.length === 0)) {
      e.interests = t("planner.errors.interests");
    }
    setErrors(e);
    return Object.keys(e).length === 0;
  };

  const submitPlan = async () => {
    const days =
      form.mode === "dates" && form.startDate && form.endDate
        ? Math.min(14, Math.max(1, Math.round((new Date(form.endDate) - new Date(form.startDate)) / 86400000) + 1))
        : Math.min(14, Math.max(1, Number(form.durationDays) || 3));

    const snapshot = { ...form, durationDays: String(days), step: 4 };
    setPlanner(snapshot);

    setSubmitting(true);
    setErrors({});
    try {
      const created = await planningRepository.generatePlan({
        regionCode: form.regionCode,
        startArea: form.startArea.trim(),
        startDate: form.mode === "dates" && form.startDate ? form.startDate : null,
        durationDays: days,
        partySize: Number(form.partySize) || 2,
        budgetAmount: Number(form.budgetAmount) || 10000,
        budgetCurrency: form.budgetCurrency || "EGP",
        interests: form.interests,
        pace: normalizePace(form.pace),
        accessibilityRequired: Boolean(form.accessibilityRequired),
        includeTourGuide: Boolean(form.includeTourGuide),
        preferredGuideLanguage: form.includeTourGuide ? form.preferredGuideLanguage || null : null,
        includeOptionalSouvenirs: Boolean(form.includeOptionalSouvenirs),
        useAiWhenAvailable: Boolean(form.useAiWhenAvailable),
        title: form.title.trim() || null,
      });

      setItinerary(created);
      setActiveItineraryId(created.id);
      push("Itinerary generated");
      navigate(`/itinerary/${created.id}`);
    } catch (err) {
      setErrors({
        ...(err?.validationErrors || {}),
        form: err?.message || "Could not generate itinerary.",
      });
    } finally {
      setSubmitting(false);
    }
  };

  const next = () => {
    if (!validate(step)) return;
    if (step < 4) save(form, step + 1);
    else submitPlan();
  };

  return (
    <div className="wrap planner-shell">
      <div className="planner-head">
        <p className="kicker">{t("planner.kicker")}</p>
        <h1>{t("planner.title")}</h1>
        <p className="lede">{t("planner.lede")}</p>
      </div>
      <div className="steps" aria-label="Progress">
        {steps.map((label, i) => (
          <button
            key={label}
            type="button"
            className={`step-dot ${step === i + 1 ? "current" : ""} ${step > i + 1 ? "done" : ""}`}
            onClick={() => step > i + 1 && save(form, i + 1)}
            disabled={submitting}
          >
            {i + 1}. {label}
          </button>
        ))}
      </div>

      {errors.form ? <div className="warn-banner">{errors.form}</div> : null}

      {step === 1 && (
        <div className="form-card planner-card">
          <div className="chip-row">
            <Chip active={form.mode === "duration"} onClick={() => setForm({ ...form, mode: "duration" })}>
              {t("planner.durationChip")}
            </Chip>
            <Chip active={form.mode === "dates"} onClick={() => setForm({ ...form, mode: "dates" })}>
              {t("planner.datesChip")}
            </Chip>
          </div>
          {form.mode === "duration" ? (
            <div className="field">
              <label htmlFor="dd">{t("planner.daysLabel")} (1–14)</label>
              <input
                id="dd"
                type="number"
                min="1"
                max="14"
                value={form.durationDays}
                onChange={(e) => setForm({ ...form, durationDays: e.target.value })}
              />
              {errors.durationDays ? <span className="field-error">{errors.durationDays}</span> : null}
            </div>
          ) : (
            <>
              <div className="field">
                <label htmlFor="sd">{t("planner.startDateLabel")}</label>
                <input
                  id="sd"
                  type="date"
                  value={form.startDate}
                  onChange={(e) => setForm({ ...form, startDate: e.target.value })}
                />
                {errors.startDate ? <span className="field-error">{errors.startDate}</span> : null}
              </div>
              <div className="field">
                <label htmlFor="ed">{t("planner.endDateLabel")}</label>
                <input
                  id="ed"
                  type="date"
                  value={form.endDate}
                  onChange={(e) => setForm({ ...form, endDate: e.target.value })}
                />
                {errors.endDate ? <span className="field-error">{errors.endDate}</span> : null}
              </div>
            </>
          )}
          <div className="field">
            <label htmlFor="rg">{t("destinations.regionLabel")}</label>
            <select
              id="rg"
              value={form.regionCode}
              onChange={(e) => {
                const code = e.target.value;
                setForm({
                  ...form,
                  regionCode: code,
                  startArea: DEFAULT_AREAS[code] || form.startArea,
                });
              }}
            >
              <option value="cairo-giza">{t("regions.cairoGiza")}</option>
              <option value="luxor">{t("regions.luxor")}</option>
              <option value="aswan">{t("regions.aswan")}</option>
            </select>
          </div>
          <div className="field">
            <label htmlFor="sl">{t("planner.startLocationLabel")}</label>
            <input
              id="sl"
              value={form.startArea}
              onChange={(e) => setForm({ ...form, startArea: e.target.value })}
              placeholder="e.g. Downtown Cairo, Giza Plateau, Luxor East Bank"
            />
            {errors.startArea ? <span className="field-error">{errors.startArea}</span> : null}
          </div>
          <div className="field">
            <label htmlFor="pt">Trip title (optional)</label>
            <input
              id="pt"
              value={form.title}
              onChange={(e) => setForm({ ...form, title: e.target.value })}
              placeholder="e.g. Autumn Cairo & Giza Highlights"
            />
          </div>
        </div>
      )}

      {step === 2 && (
        <div className="form-card planner-card">
          <div className="field">
            <label htmlFor="ps">{t("planner.partySizeLabel")} (1–30)</label>
            <input
              id="ps"
              type="number"
              min="1"
              max="30"
              value={form.partySize}
              onChange={(e) => setForm({ ...form, partySize: e.target.value })}
            />
            {errors.partySize ? <span className="field-error">{errors.partySize}</span> : null}
          </div>
          <div className="field">
            <label htmlFor="bd">{t("planner.budgetLabel")}</label>
            <input
              id="bd"
              type="number"
              min="1"
              value={form.budgetAmount}
              onChange={(e) => setForm({ ...form, budgetAmount: e.target.value })}
            />
            {errors.budgetAmount ? <span className="field-error">{errors.budgetAmount}</span> : null}
          </div>
          <div className="field">
            <label htmlFor="cu">{t("planner.currencyLabel")}</label>
            <select
              id="cu"
              value={form.budgetCurrency}
              onChange={(e) => setForm({ ...form, budgetCurrency: e.target.value })}
            >
              <option value="EGP">EGP</option>
              <option value="USD">USD</option>
              <option value="EUR">EUR</option>
              <option value="GBP">GBP</option>
            </select>
          </div>
        </div>
      )}

      {step === 3 && (
        <div className="form-card planner-card">
          <p>{t("planner.interestsLabel")}</p>
          <div className="chip-row">
            {INTERESTS.map((i) => (
              <Chip
                key={i}
                active={form.interests.includes(i)}
                onClick={() =>
                  setForm({
                    ...form,
                    interests: form.interests.includes(i)
                      ? form.interests.filter((x) => x !== i)
                      : [...form.interests, i],
                  })
                }
              >
                {i}
              </Chip>
            ))}
          </div>
          {errors.interests ? <span className="field-error">{errors.interests}</span> : null}
          <div className="field">
            <label htmlFor="pace">{t("planner.paceLabel")}</label>
            <select id="pace" value={form.pace} onChange={(e) => setForm({ ...form, pace: e.target.value })}>
              <option value="Relaxed">{t("planner.paceSlow")}</option>
              <option value="Moderate">{t("planner.paceModerate")}</option>
              <option value="Packed">{t("planner.paceFull")}</option>
            </select>
          </div>
        </div>
      )}

      {step === 4 && (
        <div className="form-card planner-card">
          <label className="check-row">
            <input
              type="checkbox"
              checked={form.accessibilityRequired}
              onChange={(e) => setForm({ ...form, accessibilityRequired: e.target.checked })}
            />
            <span>{t("planner.accessMobility")}</span>
          </label>
          <label className="check-row">
            <input
              type="checkbox"
              checked={form.includeTourGuide}
              onChange={(e) => setForm({ ...form, includeTourGuide: e.target.checked })}
            />
            <span>Include verified tour guide suggestions</span>
          </label>
          {form.includeTourGuide ? (
            <div className="field">
              <label htmlFor="glang">Preferred guide language</label>
              <input
                id="glang"
                value={form.preferredGuideLanguage}
                onChange={(e) => setForm({ ...form, preferredGuideLanguage: e.target.value })}
                placeholder="English, Arabic, French..."
              />
            </div>
          ) : null}
          <label className="check-row">
            <input
              type="checkbox"
              checked={form.includeOptionalSouvenirs}
              onChange={(e) => setForm({ ...form, includeOptionalSouvenirs: e.target.checked })}
            />
            <span>Include optional labeled souvenir shops</span>
          </label>
          <label className="check-row">
            <input
              type="checkbox"
              checked={form.useAiWhenAvailable}
              onChange={(e) => setForm({ ...form, useAiWhenAvailable: e.target.checked })}
            />
            <span>Use grounded AI ordering when available (falls back deterministically)</span>
          </label>
        </div>
      )}

      <div className="planner-actions">
        <button
          type="button"
          className="btn btn-ghost"
          disabled={step === 1 || submitting}
          onClick={() => save(form, step - 1)}
        >
          {t("common.back")}
        </button>
        <button type="button" className="btn btn-primary" onClick={next} disabled={submitting}>
          {submitting ? "Generating..." : step === 4 ? t("planner.generate") : t("common.next")}
        </button>
      </div>
    </div>
  );
}
