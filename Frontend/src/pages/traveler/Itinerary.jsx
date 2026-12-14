import { useCallback, useEffect, useMemo, useState } from "react";
import { Link, useParams } from "react-router";
import { Badge, EmptyState, EnglishContentNotice, ErrorBanner, LoadingState } from "../../components/ui.jsx";
import { useApp } from "../../context/AppContext.jsx";
import { useToast } from "../../context/ToastContext.jsx";
import { useI18n } from "../../i18n/index.js";
import { catalogRepository, planningRepository } from "../../services/repositories/index.js";
import { formatMoney, regionLabel } from "../../utils/format.js";

function toStopEditInputs(stops) {
  const byDay = new Map();
  for (const s of stops) {
    if (!byDay.has(s.dayNumber)) byDay.set(s.dayNumber, []);
    byDay.get(s.dayNumber).push(s);
  }
  const normalized = [];
  for (const [dayNumber, list] of [...byDay.entries()].sort((a, b) => a[0] - b[0])) {
    list.forEach((s, idx) => {
      normalized.push({
        stopType: s.stopType,
        entityId: s.entityId,
        dayNumber,
        orderIndex: idx,
        customDurationMinutes: s.estimatedDurationMinutes || null,
      });
    });
  }
  return normalized;
}

export default function Itinerary() {
  const { id: routeId, shareCode } = useParams();
  const { itinerary, setItinerary, activeItineraryId, setActiveItineraryId } = useApp();
  const { push } = useToast();
  const { language, t } = useI18n();

  const [loading, setLoading] = useState(Boolean(routeId || shareCode || activeItineraryId));
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState(null);
  const [replaceTarget, setReplaceTarget] = useState(null);
  const [candidates, setCandidates] = useState([]);

  const isSharedView = Boolean(shareCode);

  const loadItinerary = useCallback(async () => {
    const targetId = routeId || activeItineraryId;
    if (!shareCode && !targetId) {
      setLoading(false);
      return;
    }

    setLoading(true);
    setError(null);
    try {
      const data = shareCode
        ? await planningRepository.getSharedItinerary(shareCode)
        : await planningRepository.getItinerary(targetId);
      setItinerary(data);
      if (!shareCode && data?.id) {
        setActiveItineraryId(data.id);
      }
      if (data?.regionCode) {
        catalogRepository
          .fetchAttractions({ regionCode: data.regionCode, locale: language, pageSize: 20 })
          .then((res) => setCandidates(res?.items || []))
          .catch(() => {});
      }
    } catch (err) {
      setError(err);
      if (err?.status === 404) {
        setItinerary(null);
      }
    } finally {
      setLoading(false);
    }
  }, [activeItineraryId, language, routeId, setActiveItineraryId, setItinerary, shareCode]);

  useEffect(() => {
    loadItinerary();
  }, [loadItinerary]);

  const days = useMemo(() => {
    if (!itinerary) return [];
    const grouped = [];
    for (let d = 1; d <= itinerary.durationDays; d++) {
      const dayStops = (itinerary.stops || [])
        .filter((s) => s.dayNumber === d)
        .sort((a, b) => a.orderIndex - b.orderIndex);
      grouped.push({ day: d, stops: dayStops });
    }
    return grouped;
  }, [itinerary]);

  if (loading) return <LoadingState />;

  if (error && !itinerary) {
    return (
      <div className="wrap" style={{ padding: "48px 0" }}>
        <ErrorBanner error={error} onRetry={loadItinerary} />
        <EmptyState
          title={t("itinerary.emptyTitle")}
          text={error.status === 404 ? "This itinerary was not found or has expired." : t("itinerary.emptyText")}
          action={
            <Link className="btn btn-primary" to="/plan">
              {t("itinerary.emptyAction")}
            </Link>
          }
        />
      </div>
    );
  }

  if (!itinerary) {
    return (
      <div className="wrap" style={{ padding: "48px 0" }}>
        <EmptyState
          title={t("itinerary.emptyTitle")}
          text={t("itinerary.emptyText")}
          action={
            <Link className="btn btn-primary" to="/plan">
              {t("itinerary.emptyAction")}
            </Link>
          }
        />
      </div>
    );
  }

  const budget = itinerary.budgetBreakdown || {};
  const shareUrl = itinerary.shareCode
    ? `${window.location.origin}/itineraries/shared/${itinerary.shareCode}`
    : "";

  const persistStopEdits = async (nextStops, toastMessage) => {
    if (isSharedView) return;
    setSaving(true);
    try {
      const updated = await planningRepository.updateStops(itinerary.id, toStopEditInputs(nextStops));
      setItinerary(updated);
      if (toastMessage) push(toastMessage);
    } catch (err) {
      push(err?.message || "Could not update itinerary stops.", "warn");
    } finally {
      setSaving(false);
    }
  };

  const moveStop = (dayNumber, stopId, delta) => {
    const dayStops = days.find((d) => d.day === dayNumber)?.stops || [];
    const idx = dayStops.findIndex((s) => s.id === stopId);
    const swapIdx = idx + delta;
    if (idx < 0 || swapIdx < 0 || swapIdx >= dayStops.length) return;
    const reorderedDay = [...dayStops];
    [reorderedDay[idx], reorderedDay[swapIdx]] = [reorderedDay[swapIdx], reorderedDay[idx]];
    const otherStops = (itinerary.stops || []).filter((s) => s.dayNumber !== dayNumber);
    persistStopEdits([...otherStops, ...reorderedDay], "Stop order updated");
  };

  const removeStop = (stopId) => {
    const remaining = (itinerary.stops || []).filter((s) => s.id !== stopId);
    persistStopEdits(remaining, t("itinerary.toastStopRemoved"));
  };

  const replaceStop = (stopId, nextStopType, nextEntityId) => {
    const updatedStops = (itinerary.stops || []).map((s) =>
      s.id === stopId ? { ...s, stopType: nextStopType, entityId: nextEntityId } : s,
    );
    setReplaceTarget(null);
    persistStopEdits(updatedStops, t("itinerary.toastStopReplaced"));
  };

  const handleExport = async () => {
    try {
      const data = await planningRepository.exportItinerary(itinerary.id);
      const blob = new Blob([JSON.stringify(data, null, 2)], { type: "application/json" });
      const url = URL.createObjectURL(blob);
      const a = document.createElement("a");
      a.href = url;
      a.download = `travelio-itinerary-${itinerary.id}.json`;
      a.click();
      URL.revokeObjectURL(url);
      push("Offline summary downloaded");
    } catch (err) {
      push(err?.message || "Export failed.", "warn");
    }
  };

  const handleCopyShare = async () => {
    if (!shareUrl) return;
    try {
      await navigator.clipboard.writeText(shareUrl);
      push("Share link copied");
    } catch {
      push(t("itinerary.toastCopyFailed"), "warn");
    }
  };

  const stopHref = (stop) => {
    if (stop.stopType === "Destination") return `/attractions/${stop.entityId}`;
    if (stop.stopType === "TourGuide") return `/guides/${stop.entityId}`;
    if (stop.stopType === "ActivityExperience") return `/places/experience/${stop.entityId}`;
    if (stop.stopType === "SouvenirShop") return `/places/souvenir/${stop.entityId}`;
    return null;
  };

  return (
    <div className="wrap" style={{ paddingBottom: 72 }}>
      <p className="kicker" style={{ marginTop: 28 }}>
        {regionLabel(itinerary.regionCode, language)} · v{itinerary.version}
        {itinerary.isAiAssisted ? " · AI-grounded" : " · Deterministic"}
      </p>
      <div className="itinerary-header">
        <h1 dir="auto">{itinerary.title}</h1>
        <div className="cta-row no-print">
          <button type="button" className="btn btn-ghost" onClick={() => window.print()}>
            {t("itinerary.print")}
          </button>
          <button type="button" className="btn btn-ghost" onClick={handleExport}>
            Export offline JSON
          </button>
          {shareUrl ? (
            <button type="button" className="btn btn-ghost" onClick={handleCopyShare}>
              Copy share link
            </button>
          ) : null}
          <Link className="btn btn-primary" to="/plan">
            {t("itinerary.editAnswers")}
          </Link>
        </div>
      </div>

      <EnglishContentNotice />
      {itinerary.planningNotes ? <p className="lede" dir="auto">{itinerary.planningNotes}</p> : null}
      {budget.estimateDisclaimer ? <p className="small muted">{budget.estimateDisclaimer}</p> : null}

      <div className="itinerary-summary-grid">
        <div className="itinerary-summary-card">
          <span className="small muted">{t("itinerary.knownCosts")}</span>
          <strong>
            {formatMoney(budget.primaryCurrencyKnownMinTotal, budget.budgetCurrency, language)}
            {budget.primaryCurrencyKnownMaxTotal !== budget.primaryCurrencyKnownMinTotal
              ? ` – ${formatMoney(budget.primaryCurrencyKnownMaxTotal, budget.budgetCurrency, language)}`
              : ""}
          </strong>
        </div>
        <div className="itinerary-summary-card">
          <span className="small muted">{t("itinerary.unknownLines")}</span>
          <strong>{budget.unknownCostItemCount ?? 0}</strong>
        </div>
        <div className="itinerary-summary-card">
          <span className="small muted">{t("itinerary.yourBudget")}</span>
          <strong>{formatMoney(budget.declaredBudget, budget.budgetCurrency, language)}</strong>
        </div>
      </div>

      {budget.mixedCurrencyNotice ? <p className="small muted">{budget.mixedCurrencyNotice}</p> : null}

      {budget.categories?.length ? (
        <div className="ledger-table" style={{ marginBottom: 24 }}>
          {budget.categories.map((cat) => (
            <div className="ledger-row" key={cat.category}>
              <span>{cat.categoryLabel || cat.category}</span>
              <span>
                {formatMoney(cat.knownMinTotal, cat.currency, language)}
                {cat.knownMaxTotal !== cat.knownMinTotal
                  ? `–${formatMoney(cat.knownMaxTotal, cat.currency, language)}`
                  : ""}
                {cat.unknownItemCount ? ` · ${t("itinerary.unknownCountSuffix", { count: cat.unknownItemCount })}` : ""}
              </span>
            </div>
          ))}
        </div>
      ) : null}

      {budget.isOverBudget ? (
        <div className="warn-banner">
          <strong>Over declared budget</strong>
          {(budget.warnings || []).map((w) => (
            <p key={w}>{w}</p>
          ))}
          {!isSharedView && budget.cheaperAlternatives?.length && itinerary.stops?.length ? (
            <ul>
              {budget.cheaperAlternatives.map((alt) => (
                <li key={alt.entityId}>
                  <span>
                    <strong>{alt.name}</strong> — {alt.reason}
                  </span>
                </li>
              ))}
            </ul>
          ) : null}
        </div>
      ) : null}

      {days.map((day) => {
        const dayKnown = day.stops.reduce((sum, s) => (s.isCostUnknown || s.estimatedMinCost == null ? sum : sum + s.estimatedMinCost), 0);
        return (
          <section key={day.day} className="itinerary-day">
            <div className="itinerary-day-head">
              <h2>
                {t("itinerary.dayTitle", {
                  day: day.day,
                  title: regionLabel(itinerary.regionCode, language),
                })}
              </h2>
              <Badge tone="clay">{formatMoney(dayKnown, budget.budgetCurrency || "EGP", language)}</Badge>
            </div>

            {day.stops.length === 0 ? (
              <p className="muted small">No stops scheduled for this day.</p>
            ) : (
              <div className="itinerary-stops">
                {day.stops.map((stop, si) => {
                  const link = stopHref(stop);
                  return (
                    <div key={stop.id} className="stop">
                      <div className="stop-index">{si + 1}</div>
                      <div className="stop-body">
                        <h3 dir="auto">
                          {link ? <Link to={link}>{stop.displayName}</Link> : stop.displayName}
                        </h3>
                        <p className="small muted">
                          {stop.stopType} · {stop.estimatedDurationMinutes} min
                          {stop.isSponsoredDisclosure ? ` · ${t("places.sponsored")}` : ""}
                        </p>
                        {stop.rationale ? <p dir="auto">{stop.rationale}</p> : null}
                        <p className="small">
                          <strong>
                            {stop.isCostUnknown || stop.estimatedMinCost == null
                              ? t("itinerary.costUnknown")
                              : `${formatMoney(stop.estimatedMinCost, stop.currency || "EGP", language)}${
                                  stop.estimatedMaxCost && stop.estimatedMaxCost !== stop.estimatedMinCost
                                    ? `–${formatMoney(stop.estimatedMaxCost, stop.currency || "EGP", language)}`
                                    : ""
                                }`}
                          </strong>
                          {stop.sourceCitation ? (
                            <>
                              {" · "}
                              <a href={stop.sourceCitation} target="_blank" rel="noreferrer">
                                {t("common.source")}
                              </a>
                            </>
                          ) : null}
                        </p>
                      </div>

                      {!isSharedView ? (
                        <div className="stop-actions no-print">
                          <button
                            type="button"
                            className="btn btn-ghost"
                            disabled={si === 0 || saving}
                            onClick={() => moveStop(day.day, stop.id, -1)}
                          >
                            {t("itinerary.up")}
                          </button>
                          <button
                            type="button"
                            className="btn btn-ghost"
                            disabled={si === day.stops.length - 1 || saving}
                            onClick={() => moveStop(day.day, stop.id, 1)}
                          >
                            {t("itinerary.down")}
                          </button>
                          <button
                            type="button"
                            className="btn btn-ghost"
                            disabled={saving}
                            onClick={() => setReplaceTarget(replaceTarget === stop.id ? null : stop.id)}
                          >
                            {t("itinerary.replace")}
                          </button>
                          <button
                            type="button"
                            className="btn btn-ghost"
                            disabled={saving}
                            onClick={() => removeStop(stop.id)}
                          >
                            {t("common.remove")}
                          </button>
                        </div>
                      ) : null}

                      {replaceTarget === stop.id ? (
                        <div style={{ gridColumn: "1 / -1" }} className="chip-row">
                          {candidates
                            .filter((c) => c.id !== stop.entityId)
                            .slice(0, 6)
                            .map((c) => (
                              <button
                                key={c.id}
                                type="button"
                                className="chip"
                                disabled={saving}
                                onClick={() => replaceStop(stop.id, "Destination", c.id)}
                              >
                                {c.name}
                              </button>
                            ))}
                        </div>
                      ) : null}
                    </div>
                  );
                })}
              </div>
            )}
          </section>
        );
      })}

      {budget.assumptions?.length ? (
        <section className="itinerary-notes-card">
          <h2>{t("itinerary.assumptionsTitle")}</h2>
          <ul>
            {budget.assumptions.map((a) => (
              <li key={a} dir="auto">
                {a}
              </li>
            ))}
          </ul>
        </section>
      ) : null}
    </div>
  );
}
