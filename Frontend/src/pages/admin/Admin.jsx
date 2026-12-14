import { useCallback, useEffect, useState } from "react";
import { Badge, Chip, ErrorBanner, LoadingState, VerifyBadge } from "../../components/ui.jsx";
import { useApp } from "../../context/AppContext.jsx";
import { useToast } from "../../context/ToastContext.jsx";
import { useI18n } from "../../i18n/index.js";
import { adminRepository, catalogRepository } from "../../services/repositories/index.js";
import { formatDate } from "../../utils/format.js";

export default function Admin() {
  const { hasRole } = useApp();
  const { push } = useToast();
  const { language, t } = useI18n();

  const isAdmin = hasRole("Admin");
  const isModerator = hasRole("Moderator", "Admin");
  const isEditor = hasRole("Editor", "Admin");

  const [tab, setTab] = useState(isAdmin ? "overview" : isModerator ? "moderation" : "content");
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);

  const [summary, setSummary] = useState(null);
  const [providers, setProviders] = useState([]);
  const [providerApplications, setProviderApplications] = useState([]);
  const [subscriptionPlans, setSubscriptionPlans] = useState([]);
  const [subscriptionPlanForms, setSubscriptionPlanForms] = useState({});
  const [reports, setReports] = useState([]);
  const [disputes, setDisputes] = useState([]);
  const [stale, setStale] = useState(null);
  const [attractions, setAttractions] = useState([]);
  const [users, setUsers] = useState([]);
  const [auditLogs, setAuditLogs] = useState([]);

  const [reviewMod, setReviewMod] = useState({ reviewId: "", status: "Approved", notes: "", confirmService: true });
  const [newRoleByUser, setNewRoleByUser] = useState({});
  const [newAttraction, setNewAttraction] = useState({
    regionId: "1",
    slug: "",
    category: "monument",
    interests: "history,architecture",
    areaName: "",
    latitude: "30.0444",
    longitude: "31.2357",
    estimatedVisitMinutes: "90",
    nameEn: "",
    summaryEn: "",
    descriptionEn: "",
    practicalTipsEn: "Confirm opening hours before arrival.",
    admissionMinCost: "",
    sourceUrl: "https://egymonuments.gov.eg/",
  });
  const [busyKey, setBusyKey] = useState("");

  const load = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const tasks = [];
      if (isAdmin) {
        tasks.push(
          adminRepository.fetchAnalyticsSummary().then(setSummary),
          adminRepository.fetchProviderQueue("", 1, 20).then((r) => setProviders(r?.items || [])),
          adminRepository.fetchProviderApplications("Pending", 1, 20).then((r) => setProviderApplications(r?.items || [])),
          adminRepository.fetchSubscriptionPlans().then((items) => {
            const plans = items || [];
            setSubscriptionPlans(plans);
            setSubscriptionPlanForms(Object.fromEntries(plans.map((plan) => [plan.providerType, {
              monthlyPrice: plan.monthlyPrice ?? "",
              currency: plan.currency || "EGP",
              isCommerciallyApproved: Boolean(plan.isCommerciallyApproved),
              isEnabled: Boolean(plan.isEnabled),
            }])));
          }),
          adminRepository.fetchUsers(1, 20).then((r) => setUsers(r?.items || [])),
          adminRepository.fetchAuditLogs("", 1, 20).then((r) => setAuditLogs(r?.items || [])),
        );
      }
      if (isModerator) {
        tasks.push(
          adminRepository.fetchReportsQueue("", 1, 20).then((r) => setReports(r?.items || [])),
          adminRepository.fetchDisputesQueue("", 1, 20).then((r) => setDisputes(r?.items || [])),
        );
      }
      if (isEditor) {
        tasks.push(
          adminRepository.fetchStaleSources().then(setStale),
          catalogRepository.fetchAttractions({ locale: language, pageSize: 20 }).then((r) => setAttractions(r?.items || [])),
        );
      }
      await Promise.all(tasks);
    } catch (err) {
      setError(err);
    } finally {
      setLoading(false);
    }
  }, [isAdmin, isEditor, isModerator, language]);

  useEffect(() => {
    load();
  }, [load]);

  const handleDownloadEvidence = async (providerId, fileName) => {
    setBusyKey(`ev-${providerId}`);
    try {
      const { blob, fileName: serverName } = await adminRepository.downloadProviderEvidence(
        providerId,
        fileName || "evidence.bin",
      );
      const url = URL.createObjectURL(blob);
      const a = document.createElement("a");
      a.href = url;
      a.download = serverName;
      a.click();
      URL.revokeObjectURL(url);
    } catch (err) {
      push(err?.message || "Could not download evidence.", "warn");
    } finally {
      setBusyKey("");
    }
  };

  const handleProviderDecision = async (providerId, decision) => {
    setBusyKey(`dec-${providerId}`);
    try {
      await adminRepository.decideProviderVerification(providerId, decision, `Admin marked ${decision}`);
      push(`Provider marked ${decision}`);
      await load();
    } catch (err) {
      push(err?.message || "Decision failed.", "warn");
    } finally {
      setBusyKey("");
    }
  };

  const handleApplicationDecision = async (providerId, decision) => {
    setBusyKey(`application-${providerId}`);
    try {
      await adminRepository.decideProviderApplication(
        providerId,
        decision,
        `Admin decision: ${decision}`,
      );
      push(t("admin.applicationSaved"));
      await load();
    } catch (err) {
      push(err?.message || "Provider application decision failed.", "warn");
    } finally {
      setBusyKey("");
    }
  };

  const handlePlanSave = async (providerType) => {
    const form = subscriptionPlanForms[providerType];
    if (!form) return;
    setBusyKey(`plan-${providerType}`);
    try {
      await adminRepository.updateSubscriptionPlan(providerType, {
        monthlyPrice: form.monthlyPrice === "" ? null : Number(form.monthlyPrice),
        currency: form.currency.trim().toUpperCase(),
        isCommerciallyApproved: form.isCommerciallyApproved,
        isEnabled: form.isEnabled,
      });
      push(t("admin.planSaved"));
      await load();
    } catch (err) {
      push(err?.message || "Subscription plan could not be saved.", "warn");
    } finally {
      setBusyKey("");
    }
  };

  const handleReportUpdate = async (reportId, status, restrictTargetListing = false) => {
    setBusyKey(`rep-${reportId}`);
    try {
      const updated = await adminRepository.updateReportCase(reportId, {
        status,
        evidenceNotes: null,
        markProviderContacted: status === "ContactedProvider",
        restrictTargetListing,
        resolutionNotes: `Updated to ${status}`,
      });
      setReports((prev) => prev.map((r) => (r.id === reportId ? updated : r)));
      push(`Report updated to ${status}`);
    } catch (err) {
      push(err?.message || "Could not update report.", "warn");
    } finally {
      setBusyKey("");
    }
  };

  const handleDisputeUpdate = async (disputeId, status) => {
    setBusyKey(`disp-${disputeId}`);
    try {
      const updated = await adminRepository.updateDispute(disputeId, {
        status,
        resolutionNotes: `Marked ${status}`,
      });
      setDisputes((prev) => prev.map((d) => (d.id === disputeId ? updated : d)));
      push(`Dispute ${status}`);
    } catch (err) {
      push(err?.message || "Could not update dispute.", "warn");
    } finally {
      setBusyKey("");
    }
  };

  const handleModerateReview = async (e) => {
    e.preventDefault();
    if (!reviewMod.reviewId.trim()) return;
    setBusyKey("rev-mod");
    try {
      await adminRepository.moderateReview(reviewMod.reviewId.trim(), {
        moderationStatus: reviewMod.status,
        moderationNotes: reviewMod.notes.trim() || null,
        confirmServiceByAdmin: Boolean(reviewMod.confirmService),
      });
      push("Review moderation saved");
      setReviewMod({ reviewId: "", status: "Approved", notes: "", confirmService: true });
    } catch (err) {
      push(err?.message || "Could not moderate review.", "warn");
    } finally {
      setBusyKey("");
    }
  };

  const handleAssignRole = async (userId) => {
    const role = newRoleByUser[userId] || "Traveler";
    setBusyKey(`role-${userId}`);
    try {
      const updated = await adminRepository.assignUserRole(userId, role);
      setUsers((prev) => prev.map((u) => (u.userId === userId ? updated : u)));
      push(`Assigned role ${role}`);
    } catch (err) {
      push(err?.message || "Role assignment failed.", "warn");
    } finally {
      setBusyKey("");
    }
  };

  const handleCreateAttraction = async (e) => {
    e.preventDefault();
    setBusyKey("create-att");
    try {
      const minCost = newAttraction.admissionMinCost !== "" ? Number(newAttraction.admissionMinCost) : null;
      await adminRepository.createAttraction({
        regionId: Number(newAttraction.regionId),
        slug: newAttraction.slug.trim(),
        category: newAttraction.category.trim(),
        interests: newAttraction.interests.split(",").map((x) => x.trim()).filter(Boolean),
        areaName: newAttraction.areaName.trim(),
        latitude: Number(newAttraction.latitude),
        longitude: Number(newAttraction.longitude),
        estimatedVisitMinutes: Number(newAttraction.estimatedVisitMinutes) || 90,
        openingHoursSummary: null,
        seasonalClosureNotes: null,
        accessibilityKnown: false,
        wheelchairAccessible: null,
        officialTicketUrl: newAttraction.sourceUrl.trim() || null,
        reviewDueAt: null,
        translations: [
          {
            locale: "en",
            name: newAttraction.nameEn.trim(),
            summary: newAttraction.summaryEn.trim(),
            description: newAttraction.descriptionEn.trim(),
            highlights: [newAttraction.summaryEn.trim()],
            practicalTips: newAttraction.practicalTipsEn.trim(),
            accessibilityNotes: null,
          },
        ],
        admissionMinCost: minCost,
        admissionMaxCost: minCost,
        admissionCurrency: minCost != null ? "EGP" : null,
        admissionPriceBasis: minCost != null ? "PerPerson" : null,
        admissionInclusions: minCost != null ? "Standard entry" : null,
        sourceUrl: newAttraction.sourceUrl.trim(),
        sourceType: "OfficialVenue",
      });
      push("Attraction created");
      setNewAttraction((prev) => ({ ...prev, slug: "", areaName: "", nameEn: "", summaryEn: "", descriptionEn: "" }));
      await load();
    } catch (err) {
      push(err?.message || "Could not create attraction.", "warn");
    } finally {
      setBusyKey("");
    }
  };

  const handleArchiveAttraction = async (id) => {
    setBusyKey(`arch-${id}`);
    try {
      await adminRepository.archiveAttraction(id);
      setAttractions((prev) => prev.filter((a) => a.id !== id));
      push("Attraction archived");
    } catch (err) {
      push(err?.message || "Could not archive attraction.", "warn");
    } finally {
      setBusyKey("");
    }
  };

  if (loading) return <LoadingState />;

  return (
    <div className="wrap-wide" style={{ paddingBottom: 72 }}>
      <h1>{t("admin.title")}</h1>
      <p className="lede">Live administrative, moderation, and editorial governance workspace.</p>
      <ErrorBanner error={error} onRetry={load} />

      <div className="chip-row" style={{ marginBottom: 24 }}>
        {isAdmin ? <Chip active={tab === "overview"} onClick={() => setTab("overview")}>Overview & Providers</Chip> : null}
        {isModerator ? <Chip active={tab === "moderation"} onClick={() => setTab("moderation")}>Moderation</Chip> : null}
        {isEditor ? <Chip active={tab === "content"} onClick={() => setTab("content")}>Content & Stale Sources</Chip> : null}
        {isAdmin ? <Chip active={tab === "users"} onClick={() => setTab("users")}>Users & Audit</Chip> : null}
      </div>

      {tab === "overview" && isAdmin ? (
        <>
          {summary ? (
            <div className="metrics">
              <div className="metric"><span className="small muted">Destinations</span><strong>{summary.publishedDestinations}</strong></div>
              <div className="metric"><span className="small muted">Verified Guides</span><strong>{summary.verifiedGuides}</strong></div>
              <div className="metric"><span className="small muted">Pending Providers</span><strong>{summary.pendingProviders}</strong></div>
              <div className="metric"><span className="small muted">Open Reports</span><strong>{summary.openReports}</strong></div>
              <div className="metric"><span className="small muted">Itineraries</span><strong>{summary.generatedItineraries}</strong></div>
              <div className="metric"><span className="small muted">Inquiries</span><strong>{summary.totalInquiries}</strong></div>
            </div>
          ) : null}

          <section style={{ marginTop: 36 }}>
            <h2>{t("admin.queueTitle")}</h2>
            {providers.length === 0 ? <p className="muted">No provider verification records.</p> : (
              <table className="table">
                <thead>
                  <tr>
                    <th>Provider</th>
                    <th>Type & Method</th>
                    <th>Status</th>
                    <th>Evidence</th>
                    <th>{t("admin.colActions")}</th>
                  </tr>
                </thead>
                <tbody>
                  {providers.map((p) => (
                    <tr key={p.recordId}>
                      <td>
                        <strong>{p.providerName}</strong>
                        <div className="small muted">{formatDate(p.submittedAt, language)}</div>
                      </td>
                      <td className="small">{p.providerType} · {p.method}</td>
                      <td><VerifyBadge status={p.resultingStatus} /></td>
                      <td>
                        {p.originalFileName ? (
                          <button
                            type="button"
                            className="btn btn-ghost"
                            disabled={busyKey === `ev-${p.providerId}`}
                            onClick={() => handleDownloadEvidence(p.providerId, p.originalFileName)}
                          >
                            Download ({p.originalFileName})
                          </button>
                        ) : "—"}
                      </td>
                      <td className="chip-row">
                        <button type="button" className="btn btn-primary" disabled={busyKey === `dec-${p.providerId}`} onClick={() => handleProviderDecision(p.providerId, "Verified")}>{t("admin.verify")}</button>
                        <button type="button" className="btn btn-ghost" disabled={busyKey === `dec-${p.providerId}`} onClick={() => handleProviderDecision(p.providerId, "Pending")}>{t("admin.setPending")}</button>
                        <button type="button" className="btn btn-ghost" disabled={busyKey === `dec-${p.providerId}`} onClick={() => handleProviderDecision(p.providerId, "Suspended")}>{t("admin.suspend")}</button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </section>

          <section style={{ marginTop: 36 }}>
            <h2>{t("admin.providerApplications")}</h2>
            {providerApplications.length === 0 ? (
              <p className="muted">{t("admin.noApplications")}</p>
            ) : (
              <table className="table">
                <thead>
                  <tr>
                    <th>{t("admin.colApplicant")}</th>
                    <th>Type & contact</th>
                    <th>Business details</th>
                    <th>Evidence</th>
                    <th>{t("admin.colActions")}</th>
                  </tr>
                </thead>
                <tbody>
                  {providerApplications.map((application) => (
                    <tr key={application.providerId}>
                      <td>
                        <strong>{application.displayName}</strong>
                        <div className="small muted">{application.applicationStatus} · {formatDate(application.createdAt, language)}</div>
                      </td>
                      <td className="small">
                        {application.providerType}
                        <div>{application.contactEmail}</div>
                        <div>{application.contactPhone}</div>
                        <div>{application.businessAddress}</div>
                      </td>
                      <td className="small">
                        {application.businessDetails || application.bio}
                        {(application.images || []).map((image) => (
                          <div key={image.url}>
                            <a href={image.url} target="_blank" rel="noreferrer noopener">
                              {image.altTextEn}
                            </a>
                            {image.attribution ? <span> · {image.attribution}</span> : null}
                          </div>
                        ))}
                      </td>
                      <td>
                        <button
                          type="button"
                          className="btn btn-ghost"
                          disabled={busyKey === `ev-${application.providerId}`}
                          onClick={() => handleDownloadEvidence(application.providerId, "provider-evidence")}
                        >
                          Download private evidence
                        </button>
                      </td>
                      <td className="chip-row">
                        <button
                          type="button"
                          className="btn btn-primary"
                          disabled={busyKey === `application-${application.providerId}`}
                          onClick={() => handleApplicationDecision(application.providerId, "Approved")}
                        >
                          {t("admin.approveApplication")}
                        </button>
                        <button
                          type="button"
                          className="btn btn-ghost"
                          disabled={busyKey === `application-${application.providerId}`}
                          onClick={() => handleApplicationDecision(application.providerId, "Rejected")}
                        >
                          {t("admin.rejectApplication")}
                        </button>
                        <button
                          type="button"
                          className="btn btn-clay"
                          disabled={busyKey === `application-${application.providerId}`}
                          onClick={() => handleApplicationDecision(application.providerId, "Suspended")}
                        >
                          {t("admin.suspendApplication")}
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </section>

          <section style={{ marginTop: 36 }}>
            <h2>{t("admin.plansTitle")}</h2>
            <p className="small muted">{t("admin.noCommercialApproval")}</p>
            <div className="metrics">
              {subscriptionPlans.map((plan) => {
                const form = subscriptionPlanForms[plan.providerType] || {};
                return (
                  <form
                    className="metric"
                    key={plan.providerType}
                    onSubmit={(event) => {
                      event.preventDefault();
                      handlePlanSave(plan.providerType);
                    }}
                  >
                    <strong>{plan.providerType}</strong>
                    <p className="small muted">
                      {plan.monthlyPrice == null
                        ? t("admin.unconfiguredPlan")
                        : `${plan.monthlyPrice} ${plan.currency} / month`}
                    </p>
                    <div className="field">
                      <label htmlFor={`plan-price-${plan.providerType}`}>{t("admin.monthlyPrice")}</label>
                      <input
                        id={`plan-price-${plan.providerType}`}
                        type="number"
                        min="0.01"
                        step="0.01"
                        value={form.monthlyPrice ?? ""}
                        onChange={(event) => setSubscriptionPlanForms({
                          ...subscriptionPlanForms,
                          [plan.providerType]: { ...form, monthlyPrice: event.target.value },
                        })}
                        disabled={busyKey === `plan-${plan.providerType}`}
                      />
                    </div>
                    <div className="field">
                      <label htmlFor={`plan-currency-${plan.providerType}`}>{t("admin.currency")}</label>
                      <input
                        id={`plan-currency-${plan.providerType}`}
                        maxLength={3}
                        value={form.currency || ""}
                        onChange={(event) => setSubscriptionPlanForms({
                          ...subscriptionPlanForms,
                          [plan.providerType]: { ...form, currency: event.target.value },
                        })}
                        disabled={busyKey === `plan-${plan.providerType}`}
                      />
                    </div>
                    <label className="check-row">
                      <input
                        type="checkbox"
                        checked={Boolean(form.isCommerciallyApproved)}
                        onChange={(event) => setSubscriptionPlanForms({
                          ...subscriptionPlanForms,
                          [plan.providerType]: { ...form, isCommerciallyApproved: event.target.checked },
                        })}
                        disabled={busyKey === `plan-${plan.providerType}`}
                      />
                      <span>{t("admin.commercialApproval")}</span>
                    </label>
                    <label className="check-row">
                      <input
                        type="checkbox"
                        checked={Boolean(form.isEnabled)}
                        onChange={(event) => setSubscriptionPlanForms({
                          ...subscriptionPlanForms,
                          [plan.providerType]: { ...form, isEnabled: event.target.checked },
                        })}
                        disabled={busyKey === `plan-${plan.providerType}`}
                      />
                      <span>{t("admin.enabled")}</span>
                    </label>
                    <button className="btn btn-primary" type="submit" disabled={busyKey === `plan-${plan.providerType}`}>
                      {t("admin.savePlan")}
                    </button>
                  </form>
                );
              })}
            </div>
          </section>
        </>
      ) : null}

      {tab === "moderation" && isModerator ? (
        <>
          <section style={{ marginTop: 24 }}>
            <h2>{t("admin.reportsTitle")}</h2>
            <table className="table">
              <thead>
                <tr>
                  <th>Case</th>
                  <th>Target</th>
                  <th>Reason</th>
                  <th>Status</th>
                  <th>{t("admin.colActions")}</th>
                </tr>
              </thead>
              <tbody>
                {reports.map((r) => (
                  <tr key={r.id}>
                    <td className="small">{r.caseNumber}</td>
                    <td>
                      {r.targetType}: <code>{r.targetId}</code>
                      <div className="small muted">{r.description}</div>
                    </td>
                    <td>{r.reasonCategory}</td>
                    <td><Badge>{r.status}</Badge></td>
                    <td className="chip-row">
                      <button type="button" className="btn btn-ghost" disabled={busyKey === `rep-${r.id}`} onClick={() => handleReportUpdate(r.id, "UnderReview")}>Review</button>
                      <button type="button" className="btn btn-ghost" disabled={busyKey === `rep-${r.id}`} onClick={() => handleReportUpdate(r.id, "Resolved")}>{t("admin.resolve")}</button>
                      <button type="button" className="btn btn-ghost" disabled={busyKey === `rep-${r.id}`} onClick={() => handleReportUpdate(r.id, "Dismissed")}>{t("admin.dismiss")}</button>
                      <button type="button" className="btn btn-clay" disabled={busyKey === `rep-${r.id}`} onClick={() => handleReportUpdate(r.id, "Restricted", true)}>Restrict</button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </section>

          <section style={{ marginTop: 36 }}>
            <h2>Disputes</h2>
            <table className="table">
              <thead>
                <tr>
                  <th>Target</th>
                  <th>Details</th>
                  <th>Status</th>
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {disputes.map((d) => (
                  <tr key={d.id}>
                    <td className="small">{d.targetType} · <code>{d.targetId}</code></td>
                    <td>{d.details}</td>
                    <td><Badge>{d.status}</Badge></td>
                    <td className="chip-row">
                      <button type="button" className="btn btn-ghost" disabled={busyKey === `disp-${d.id}`} onClick={() => handleDisputeUpdate(d.id, "Accepted")}>Accept</button>
                      <button type="button" className="btn btn-ghost" disabled={busyKey === `disp-${d.id}`} onClick={() => handleDisputeUpdate(d.id, "Rejected")}>Reject</button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </section>

          <section style={{ marginTop: 36 }}>
            <h2>Moderate Review</h2>
            <form className="form-card" onSubmit={handleModerateReview}>
              <div className="field">
                <label htmlFor="mr-id">Review ID (GUID)</label>
                <input id="mr-id" value={reviewMod.reviewId} onChange={(e) => setReviewMod({ ...reviewMod, reviewId: e.target.value })} />
              </div>
              <div className="field">
                <label htmlFor="mr-st">Status</label>
                <select id="mr-st" value={reviewMod.status} onChange={(e) => setReviewMod({ ...reviewMod, status: e.target.value })}>
                  <option value="Approved">Approved</option>
                  <option value="Hidden">Hidden</option>
                  <option value="Flagged">Flagged</option>
                </select>
              </div>
              <div className="field">
                <label htmlFor="mr-no">Notes</label>
                <input id="mr-no" value={reviewMod.notes} onChange={(e) => setReviewMod({ ...reviewMod, notes: e.target.value })} />
              </div>
              <label className="check-row">
                <input type="checkbox" checked={reviewMod.confirmService} onChange={(e) => setReviewMod({ ...reviewMod, confirmService: e.target.checked })} />
                <span>Confirm service (Admin)</span>
              </label>
              <button type="submit" className="btn btn-primary" disabled={busyKey === "rev-mod"}>Apply</button>
            </form>
          </section>
        </>
      ) : null}

      {tab === "content" && isEditor ? (
        <>
          <section style={{ marginTop: 24 }}>
            <h2>{t("admin.staleTitle")}</h2>
            <p className="small muted">
              Stale sources: {stale?.staleFactSources?.length || 0} · Missing sources: {stale?.destinationsMissingSources?.length || 0} · Past review due: {stale?.destinationsPastReviewDue?.length || 0}
            </p>
            {(stale?.staleFactSources || []).length > 0 ? (
              <table className="table">
                <thead>
                  <tr><th>Category</th><th>Fact</th><th>Due</th></tr>
                </thead>
                <tbody>
                  {stale.staleFactSources.map((s) => (
                    <tr key={s.id}>
                      <td>{s.factCategory}</td>
                      <td>{s.factValue}</td>
                      <td>{formatDate(s.reviewDueAt, language)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            ) : null}
          </section>

          <section style={{ marginTop: 36 }}>
            <h2>Published Attractions ({attractions.length})</h2>
            <table className="table">
              <thead><tr><th>Name</th><th>Slug</th><th>Region</th><th /></tr></thead>
              <tbody>
                {attractions.map((a) => (
                  <tr key={a.id}>
                    <td>{a.name}</td>
                    <td className="small">{a.slug}</td>
                    <td>{a.regionCode}</td>
                    <td>
                      <button type="button" className="btn btn-ghost" disabled={busyKey === `arch-${a.id}`} onClick={() => handleArchiveAttraction(a.id)}>
                        Archive
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>

            <h3 style={{ marginTop: 28 }}>Create Attraction</h3>
            <form className="form-card" onSubmit={handleCreateAttraction}>
              <div className="field"><label htmlFor="ca-reg">Region</label><select id="ca-reg" value={newAttraction.regionId} onChange={(e) => setNewAttraction({ ...newAttraction, regionId: e.target.value })}><option value="1">Cairo & Giza</option><option value="2">Luxor</option><option value="3">Aswan</option></select></div>
              <div className="field"><label htmlFor="ca-slug">Slug</label><input id="ca-slug" required value={newAttraction.slug} onChange={(e) => setNewAttraction({ ...newAttraction, slug: e.target.value })} /></div>
              <div className="field"><label htmlFor="ca-name">English Name</label><input id="ca-name" required value={newAttraction.nameEn} onChange={(e) => setNewAttraction({ ...newAttraction, nameEn: e.target.value })} /></div>
              <div className="field"><label htmlFor="ca-sum">Summary</label><input id="ca-sum" required value={newAttraction.summaryEn} onChange={(e) => setNewAttraction({ ...newAttraction, summaryEn: e.target.value })} /></div>
              <div className="field"><label htmlFor="ca-desc">Description</label><textarea id="ca-desc" required value={newAttraction.descriptionEn} onChange={(e) => setNewAttraction({ ...newAttraction, descriptionEn: e.target.value })} /></div>
              <div className="field"><label htmlFor="ca-area">Area name</label><input id="ca-area" required value={newAttraction.areaName} onChange={(e) => setNewAttraction({ ...newAttraction, areaName: e.target.value })} /></div>
              <div className="field"><label htmlFor="ca-cost">Admission Min EGP (optional)</label><input id="ca-cost" type="number" min="0" value={newAttraction.admissionMinCost} onChange={(e) => setNewAttraction({ ...newAttraction, admissionMinCost: e.target.value })} /></div>
              <div className="field"><label htmlFor="ca-src">Source URL</label><input id="ca-src" required value={newAttraction.sourceUrl} onChange={(e) => setNewAttraction({ ...newAttraction, sourceUrl: e.target.value })} /></div>
              <button type="submit" className="btn btn-primary" disabled={busyKey === "create-att"}>Create Attraction</button>
            </form>
          </section>
        </>
      ) : null}

      {tab === "users" && isAdmin ? (
        <>
          <section style={{ marginTop: 24 }}>
            <h2>Users & Role Assignment</h2>
            <table className="table">
              <thead><tr><th>User</th><th>Roles</th><th>Assign Role</th></tr></thead>
              <tbody>
                {users.map((u) => (
                  <tr key={u.userId}>
                    <td><strong>{u.fullName}</strong><div className="small muted">{u.email}</div></td>
                    <td className="chip-row">{(u.roles || []).map((r) => <Badge key={r}>{r}</Badge>)}</td>
                    <td className="chip-row">
                      <select
                        value={newRoleByUser[u.userId] || "Traveler"}
                        onChange={(e) => setNewRoleByUser({ ...newRoleByUser, [u.userId]: e.target.value })}
                      >
                        <option value="Traveler">Traveler</option>
                        <option value="Provider">Provider</option>
                        <option value="Editor">Editor</option>
                        <option value="Moderator">Moderator</option>
                        <option value="Admin">Admin</option>
                      </select>
                      <button type="button" className="btn btn-ghost" disabled={busyKey === `role-${u.userId}`} onClick={() => handleAssignRole(u.userId)}>
                        Assign
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </section>

          <section style={{ marginTop: 36 }}>
            <h2>{t("admin.auditTitle")}</h2>
            <ul>
              {auditLogs.map((a) => (
                <li key={a.id}>
                  <strong>{formatDate(a.occurredAt, language)}</strong> — [{a.actorRole}] {a.action} ({a.entityType}:{a.entityId})
                </li>
              ))}
            </ul>
          </section>
        </>
      ) : null}
    </div>
  );
}
