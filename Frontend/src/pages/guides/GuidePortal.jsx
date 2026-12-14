import { useCallback, useEffect, useState } from "react";
import { Link } from "react-router";
import { Badge, ErrorBanner, LoadingState, VerifyBadge } from "../../components/ui.jsx";
import { useApp } from "../../context/AppContext.jsx";
import { useToast } from "../../context/ToastContext.jsx";
import { useI18n } from "../../i18n/index.js";
import {
  guidesRepository,
  providerRepository,
  subscriptionRepository,
} from "../../services/repositories/index.js";
import { formatDate } from "../../utils/format.js";

export default function GuidePortal() {
  const { user } = useApp();
  const { push } = useToast();
  const { language, t } = useI18n();

  const [inquiries, setInquiries] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);
  const [responseNotes, setResponseNotes] = useState({});
  const [busyInquiryId, setBusyInquiryId] = useState(null);
  const [application, setApplication] = useState(null);
  const [subscriptions, setSubscriptions] = useState([]);
  const [plans, setPlans] = useState([]);
  const [activities, setActivities] = useState([]);
  const [shops, setShops] = useState([]);
  const [busyAction, setBusyAction] = useState("");
  const [activityDraft, setActivityDraft] = useState({
    nameEn: "",
    nameAr: "",
    descriptionEn: "",
    descriptionAr: "",
    category: "",
    locationName: "",
    durationMinutes: "",
    indicativeMinPrice: "",
    currency: "EGP",
  });
  const [shopDraft, setShopDraft] = useState({
    nameEn: "",
    nameAr: "",
    descriptionEn: "",
    descriptionAr: "",
    addressOrArea: "",
  });

  const [profileForm, setProfileForm] = useState({
    displayName: user?.fullName || "",
    bio: "",
    serviceRegionId: "1",
    languages: "English, Arabic",
    specialties: "Ancient Egypt",
    priceBasis: "PerDay",
    indicativeMinPrice: "",
    indicativeMaxPrice: "",
    currency: "EGP",
    inquiryAvailable: true,
    availabilityNotes: "",
  });
  const [savingProfile, setSavingProfile] = useState(false);
  const [profileError, setProfileError] = useState("");
  const [updatedProfileId, setUpdatedProfileId] = useState(null);

  const load = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      let providerApplication;
      try {
        providerApplication = await guidesRepository.fetchOwnApplication();
      } catch (applicationError) {
        if (applicationError?.status === 404) {
          setApplication(null);
          setInquiries([]);
          setSubscriptions([]);
          setActivities([]);
          setShops([]);
          return;
        }
        throw applicationError;
      }

      setApplication(providerApplication);
      setProfileForm((previous) => ({
        ...previous,
        displayName: providerApplication.displayName || previous.displayName,
        bio: providerApplication.bio || "",
        serviceRegionId: String(providerApplication.serviceRegionId || 1),
        languages: (providerApplication.languages || []).join(", "),
        specialties: (providerApplication.specialties || []).join(", "),
      }));

      const [subscriptionResponse, availablePlans] = await Promise.all([
        subscriptionRepository.fetchMine(1, 20),
        subscriptionRepository.fetchPlans(),
      ]);
      const mySubscriptions = subscriptionResponse?.items || [];
      setSubscriptions(mySubscriptions);
      setPlans(availablePlans || []);

      if (providerApplication.providerType === "TourGuide") {
        const active = mySubscriptions.some((item) =>
          item.status === "Active" && item.renewalAt && new Date(item.renewalAt) > new Date());
        const res = active ? await guidesRepository.fetchReceivedInquiries(1, 30) : null;
        setInquiries(res?.items || []);
        setActivities([]);
        setShops([]);
      } else if (providerApplication.providerType === "ActivityProvider") {
        const result = await providerRepository.fetchActivities(1, 30, "en");
        setActivities(result?.items || []);
        setInquiries([]);
        setShops([]);
      } else {
        const result = await providerRepository.fetchShops(1, 30, "en");
        setShops(result?.items || []);
        setActivities([]);
        setInquiries([]);
      }
    } catch (err) {
      setError(err);
    } finally {
      setLoading(false);
    }
  }, [language]);

  useEffect(() => {
    load();
  }, [load]);

  const updateInquiry = async (inquiryId, status) => {
    setBusyInquiryId(inquiryId);
    try {
      const updated = await guidesRepository.updateInquiryStatus(inquiryId, {
        status,
        providerResponseNotes: responseNotes[inquiryId]?.trim() || null,
      });
      setInquiries((prev) => prev.map((x) => (x.id === inquiryId ? updated : x)));
      push(`Inquiry marked ${status}`);
    } catch (err) {
      push(err?.message || "Could not update inquiry.", "warn");
    } finally {
      setBusyInquiryId(null);
    }
  };

  const saveProfile = async (e) => {
    e.preventDefault();
    setProfileError("");
    if (profileForm.displayName.trim().length < 2 || profileForm.bio.trim().length < 10) {
      setProfileError("Display name and biography (min 10 chars) are required.");
      return;
    }
    const minP = profileForm.indicativeMinPrice !== "" ? Number(profileForm.indicativeMinPrice) : null;
    const maxP = profileForm.indicativeMaxPrice !== "" ? Number(profileForm.indicativeMaxPrice) : null;

    setSavingProfile(true);
    try {
      const updated = await guidesRepository.updateOwnProfile({
        displayName: profileForm.displayName.trim(),
        bio: profileForm.bio.trim(),
        serviceRegionId: Number(profileForm.serviceRegionId),
        languages: profileForm.languages.split(",").map((x) => x.trim()).filter(Boolean),
        specialties: profileForm.specialties.split(",").map((x) => x.trim()).filter(Boolean),
        priceBasis: minP != null || maxP != null ? profileForm.priceBasis : null,
        indicativeMinPrice: minP,
        indicativeMaxPrice: maxP,
        currency: minP != null || maxP != null ? profileForm.currency : null,
        inquiryAvailable: Boolean(profileForm.inquiryAvailable),
        availabilityNotes: profileForm.availabilityNotes.trim() || null,
      });
      setUpdatedProfileId(updated.id);
      push("Provider profile updated");
    } catch (err) {
      setProfileError(
        err?.status === 404
          ? "No provider profile found yet. Submit onboarding first."
          : err?.message || "Could not update provider profile.",
      );
    } finally {
      setSavingProfile(false);
    }
  };

  const saveSubscription = async () => {
    setBusyAction("subscription");
    try {
      await subscriptionRepository.startOrRenew();
      push(t("guidePortal.subscriptionTitle"));
      await load();
    } catch (err) {
      push(err?.message || "Could not start subscription checkout.", "warn");
    } finally {
      setBusyAction("");
    }
  };

  const simulatePayment = async (subscriptionId) => {
    setBusyAction("subscription");
    try {
      await subscriptionRepository.simulateDevelopmentPayment(subscriptionId);
      push(t("guidePortal.subscriptionTitle"));
      await load();
    } catch (err) {
      push(err?.message || "Development payment simulation failed.", "warn");
    } finally {
      setBusyAction("");
    }
  };

  const cancelSubscription = async (subscriptionId) => {
    if (!window.confirm(t("guidePortal.cancelSubscription"))) return;
    setBusyAction("subscription");
    try {
      await subscriptionRepository.cancel(subscriptionId);
      await load();
      push(t("guidePortal.cancelSubscription"));
    } catch (err) {
      push(err?.message || "Could not cancel subscription.", "warn");
    } finally {
      setBusyAction("");
    }
  };

  const submitActivity = async (event, existing = null) => {
    event.preventDefault();
    const formElement = event.currentTarget;
    const formData = new FormData(formElement);
    const nameEn = String(formData.get("nameEn") || "").trim();
    const descriptionEn = String(formData.get("descriptionEn") || "").trim();
    const nameAr = String(formData.get("nameAr") || "").trim();
    const descriptionAr = String(formData.get("descriptionAr") || "").trim();
    const priceValue = String(formData.get("indicativeMinPrice") || "").trim();
    const payload = {
      regionId: application.serviceRegionId,
      destinationId: existing?.destinationId || null,
      providerId: existing?.providerId || null,
      category: String(formData.get("category") || "").trim(),
      locationName: String(formData.get("locationName") || "").trim(),
      latitude: existing?.latitude || null,
      longitude: existing?.longitude || null,
      durationMinutes: Number(formData.get("durationMinutes")) || null,
      indicativeMinPrice: priceValue === "" ? null : Number(priceValue),
      indicativeMaxPrice: priceValue === "" ? null : Number(priceValue),
      currency: priceValue === "" ? null : String(formData.get("currency") || "EGP"),
      priceBasis: priceValue === "" ? null : "PerPerson",
      translations: [
        { locale: "en", name: nameEn, description: descriptionEn, practicalNotes: null },
        ...(nameAr ? [{
          locale: "ar",
          name: nameAr,
          description: descriptionAr || descriptionEn,
          practicalNotes: null,
        }] : []),
      ],
      ...(existing ? { status: "Published" } : { sourceUrl: null, sourceType: null }),
    };

    setBusyAction(existing ? `activity-${existing.id}` : "activity-create");
    try {
      if (existing) await providerRepository.updateActivity(existing.id, payload);
      else await providerRepository.createActivity(payload);
      formElement.reset();
      setActivityDraft({
        nameEn: "", nameAr: "", descriptionEn: "", descriptionAr: "",
        category: "", locationName: "", durationMinutes: "", indicativeMinPrice: "", currency: "EGP",
      });
      await load();
      push(t("guidePortal.createListing"));
    } catch (err) {
      push(err?.message || "Could not save activity.", "warn");
    } finally {
      setBusyAction("");
    }
  };

  const archiveActivity = async (id) => {
    setBusyAction(`activity-${id}`);
    try {
      await providerRepository.archiveActivity(id);
      await load();
    } catch (err) {
      push(err?.message || "Could not archive activity.", "warn");
    } finally {
      setBusyAction("");
    }
  };

  const submitShop = async (event, existing = null) => {
    event.preventDefault();
    const formElement = event.currentTarget;
    const formData = new FormData(formElement);
    const nameEn = String(formData.get("nameEn") || "").trim();
    const descriptionEn = String(formData.get("descriptionEn") || "").trim();
    const nameAr = String(formData.get("nameAr") || "").trim();
    const descriptionAr = String(formData.get("descriptionAr") || "").trim();
    const payload = {
      ...(existing ? {} : { providerId: null }),
      regionId: application.serviceRegionId,
      destinationId: existing?.destinationId || null,
      addressOrArea: String(formData.get("addressOrArea") || "").trim(),
      latitude: existing?.latitude || null,
      longitude: existing?.longitude || null,
      contactOrSellerUrl: existing?.contactOrSellerUrl || null,
      commercialStatus: existing?.commercialStatus || "Editorial",
      disclosureLabel: existing?.commercialDisclosureLabel || null,
      ...(existing ? { status: "Published" } : { sourceUrl: null, sourceType: null }),
      translations: [
        { locale: "en", name: nameEn, description: descriptionEn, shopDetails: null },
        ...(nameAr ? [{
          locale: "ar",
          name: nameAr,
          description: descriptionAr || descriptionEn,
          shopDetails: null,
        }] : []),
      ],
    };

    setBusyAction(existing ? `shop-${existing.id}` : "shop-create");
    try {
      if (existing) await providerRepository.updateShop(existing.id, payload);
      else await providerRepository.createShop(payload);
      formElement.reset();
      setShopDraft({ nameEn: "", nameAr: "", descriptionEn: "", descriptionAr: "", addressOrArea: "" });
      await load();
      push(t("guidePortal.createListing"));
    } catch (err) {
      push(err?.message || "Could not save shop.", "warn");
    } finally {
      setBusyAction("");
    }
  };

  const archiveShop = async (id) => {
    setBusyAction(`shop-${id}`);
    try {
      await providerRepository.archiveShop(id);
      await load();
    } catch (err) {
      push(err?.message || "Could not archive shop.", "warn");
    } finally {
      setBusyAction("");
    }
  };

  const addShopProduct = async (event, shopId, existing = null) => {
    event.preventDefault();
    const formElement = event.currentTarget;
    const formData = new FormData(formElement);
    setBusyAction(`product-${existing?.id || shopId}`);
    try {
      const minPriceText = String(formData.get("minPrice") || "").trim();
      const maxPriceText = String(formData.get("maxPrice") || "").trim();
      const payload = {
        nameEn: String(formData.get("nameEn") || "").trim(),
        descriptionEn: String(formData.get("descriptionEn") || "").trim(),
        nameAr: String(formData.get("nameAr") || "").trim() || null,
        descriptionAr: String(formData.get("descriptionAr") || "").trim() || null,
        minPrice: minPriceText === "" ? null : Number(minPriceText),
        maxPrice: maxPriceText === "" ? null : Number(maxPriceText),
        currency: minPriceText || maxPriceText ? String(formData.get("currency") || "EGP") : null,
        sellerUrl: null,
      };
      if (existing) await providerRepository.updateProduct(shopId, existing.id, payload);
      else await providerRepository.addProduct(shopId, payload);
      formElement.reset();
      await load();
      push(t("guidePortal.createListing"));
    } catch (err) {
      push(err?.message || "Could not save product.", "warn");
    } finally {
      setBusyAction("");
    }
  };

  const archiveShopProduct = async (shopId, productId) => {
    setBusyAction(`product-${productId}`);
    try {
      await providerRepository.archiveProduct(shopId, productId);
      await load();
    } catch (err) {
      push(err?.message || "Could not archive product.", "warn");
    } finally {
      setBusyAction("");
    }
  };

  if (loading) return <LoadingState />;

  if (!application) {
    return (
      <div className="wrap" style={{ padding: "48px 0" }}>
        <h1>{t("guidePortal.title")}</h1>
        <p className="lede">{t("guidePortal.noApplicationMessage")}</p>
        <Link className="btn btn-primary" to="/guide-application">
          {t("providerLanding.startApplication")}
        </Link>
        {error ? <ErrorBanner error={error} onRetry={load} /> : null}
      </div>
    );
  }

  const providerType = application.providerType;
  const applicationStatusLabel = {
    Pending: t("guideApplication.statusPending"),
    Approved: t("guideApplication.statusApproved"),
    Rejected: t("guideApplication.statusRejected"),
    Suspended: t("guideApplication.statusSuspended"),
  }[application.applicationStatus] || application.applicationStatus;
  const plan = plans.find((item) => item.providerType === providerType);
  const latestSubscription = subscriptions[0] || null;
  const isApproved = application.applicationStatus === "Approved" && application.verificationStatus === "Verified";
  const hasActiveSubscription = subscriptions.some((item) =>
    item.status === "Active" && item.renewalAt && new Date(item.renewalAt) > new Date());
  const pendingSubscription = subscriptions.find((item) =>
    item.status === "PendingPayment" ||
    (item.status === "Active" && item.paymentStatus === "Pending"));
  const canManageListings = isApproved && hasActiveSubscription;
  const dashboardTitle = providerType === "TourGuide"
    ? t("guidePortal.guideDashboard")
    : providerType === "ActivityProvider"
      ? t("guidePortal.activityDashboard")
      : t("guidePortal.shopDashboard");
  const dashboardSections = providerType === "TourGuide"
    ? [
      { href: "#provider-profile", label: t("guidePortal.profileSection") },
      { href: "#provider-inquiries", label: t("guidePortal.inquiriesSection") },
    ]
    : [{ href: "#provider-listings", label: t("guidePortal.listingsSection") }];

  return (
    <div className="wrap" style={{ paddingBottom: 72 }}>
      <h1>{dashboardTitle}</h1>
      <p className="lede">{t("guidePortal.lede")}</p>
      <ErrorBanner error={error} onRetry={load} />
      <nav className="chip-row" aria-label={t("guidePortal.sectionNavigation")}>
        {dashboardSections.map((section) => (
          <a className="chip" href={section.href} key={section.href}>{section.label}</a>
        ))}
      </nav>

      <section className="success-box" style={{ marginTop: 24 }}>
        <h2>{application.displayName} · {providerType}</h2>
        <p>
          {t("guidePortal.applicationStatus")}: <Badge>{applicationStatusLabel}</Badge>
          {" · "}
          <VerifyBadge status={application.verificationStatus} />
        </p>
        {!canManageListings ? <p className="small muted">{t("guidePortal.providerInactive")}</p> : null}
      </section>

      <section style={{ marginTop: 28 }}>
        <h2>{t("guidePortal.subscriptionTitle")}</h2>
        {plan?.monthlyPrice != null ? (
          <p>
            {plan.monthlyPrice} {plan.currency} / month · {plan.isEnabled && plan.isCommerciallyApproved
              ? t("admin.enabled")
              : t("guidePortal.plansNotConfigured")}
          </p>
        ) : (
          <p className="muted">{t("guidePortal.plansNotConfigured")}</p>
        )}
        {latestSubscription ? (
          <p>
            <Badge>{latestSubscription.status}</Badge>
            {" · "}
            <Badge>{latestSubscription.paymentStatus}</Badge>
            {latestSubscription.renewalAt ? ` · ${t("guidePortal.activeUntil", { date: formatDate(latestSubscription.renewalAt, language) })}` : ""}
          </p>
        ) : null}
        <div className="cta-row">
          {isApproved && plan?.isEnabled && plan?.isCommerciallyApproved ? (
            <button
              type="button"
              className="btn btn-primary"
              disabled={busyAction === "subscription"}
              onClick={saveSubscription}
            >
              {t("guidePortal.renew")}
            </button>
          ) : null}
          {import.meta.env.DEV && pendingSubscription ? (
            <button
              type="button"
              className="btn btn-ghost"
              disabled={busyAction === "subscription"}
              onClick={() => simulatePayment(pendingSubscription.id)}
            >
              {t("guidePortal.simulatedPayment")}
            </button>
          ) : null}
          {latestSubscription && ["Active", "PendingPayment"].includes(latestSubscription.status) ? (
            <button
              type="button"
              className="btn btn-ghost"
              disabled={busyAction === "subscription"}
              onClick={() => cancelSubscription(latestSubscription.id)}
            >
              {t("guidePortal.cancelSubscription")}
            </button>
          ) : null}
        </div>
      </section>

      <div className="metrics">
        <div className="metric">
          <span className="small muted">{t("guidePortal.metricInquiries")}</span>
          <strong>{inquiries.length}</strong>
        </div>
        <div className="metric">
          <span className="small muted">Submitted / Open</span>
          <strong>{inquiries.filter((i) => i.status === "Submitted" || i.status === "Viewed").length}</strong>
        </div>
        <div className="metric">
          <span className="small muted">Responded / Closed</span>
          <strong>{inquiries.filter((i) => i.status === "Responded" || i.status === "Closed").length}</strong>
        </div>
      </div>

      {providerType === "TourGuide" ? <section id="provider-inquiries" style={{ marginTop: 36 }}>
        <h2>{t("guidePortal.inquiriesTitle")}</h2>
        {inquiries.length === 0 ? (
          <p className="muted">{t("guidePortal.inquiriesEmpty")}</p>
        ) : (
          <table className="table">
            <thead>
              <tr>
                <th>Traveler Inquiry</th>
                <th>Dates & Party</th>
                <th>{t("guidePortal.colStatus")}</th>
                <th>{t("guidePortal.colReceived")}</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {inquiries.map((i) => (
                <tr key={i.id}>
                  <td>
                    <strong>{i.providerName}</strong>
                    <div className="small">{i.message}</div>
                    {i.providerResponseNotes ? (
                      <div className="small muted">Response: {i.providerResponseNotes}</div>
                    ) : null}
                  </td>
                  <td className="small">
                    {i.preferredDates} · {i.partySize} pax
                  </td>
                  <td>
                    <Badge>{i.status}</Badge>
                  </td>
                  <td>{formatDate(i.createdAt, language)}</td>
                  <td>
                    <div className="field" style={{ marginBottom: 6 }}>
                      <input
                        placeholder="Response note..."
                        value={responseNotes[i.id] ?? ""}
                        onChange={(e) => setResponseNotes({ ...responseNotes, [i.id]: e.target.value })}
                        disabled={busyInquiryId === i.id}
                      />
                    </div>
                    <div className="chip-row">
                      <button
                        type="button"
                        className="btn btn-ghost"
                        disabled={busyInquiryId === i.id}
                        onClick={() => updateInquiry(i.id, "Viewed")}
                      >
                        Viewed
                      </button>
                      <button
                        type="button"
                        className="btn btn-primary"
                        disabled={busyInquiryId === i.id}
                        onClick={() => updateInquiry(i.id, "Responded")}
                      >
                        Responded
                      </button>
                      <button
                        type="button"
                        className="btn btn-ghost"
                        disabled={busyInquiryId === i.id}
                        onClick={() => updateInquiry(i.id, "Closed")}
                      >
                        Close
                      </button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section> : null}

      {providerType === "TourGuide" ? <section id="provider-profile" style={{ marginTop: 44 }}>
        <h2>{t("guidePortal.profileTitle")}</h2>
        <form className="form-card" onSubmit={saveProfile}>
          {profileError ? <div className="warn-banner">{profileError}</div> : null}
          {updatedProfileId ? (
            <div className="success-box">
              Profile saved. <Link to={`/guides/${updatedProfileId}`}>View public profile</Link>
            </div>
          ) : null}
          <div className="field">
            <label htmlFor="gp-name">Display name</label>
            <input
              id="gp-name"
              value={profileForm.displayName}
              onChange={(e) => setProfileForm({ ...profileForm, displayName: e.target.value })}
              disabled={savingProfile}
            />
          </div>
          <div className="field">
            <label htmlFor="gp-bio">Bio</label>
            <textarea
              id="gp-bio"
              value={profileForm.bio}
              onChange={(e) => setProfileForm({ ...profileForm, bio: e.target.value })}
              disabled={savingProfile}
            />
          </div>
          <div className="field">
            <label htmlFor="gp-reg">{t("destinations.regionLabel")}</label>
            <select
              id="gp-reg"
              value={profileForm.serviceRegionId}
              onChange={(e) => setProfileForm({ ...profileForm, serviceRegionId: e.target.value })}
              disabled={savingProfile}
            >
              <option value="1">{t("regions.cairoGiza")}</option>
              <option value="2">{t("regions.luxor")}</option>
              <option value="3">{t("regions.aswan")}</option>
            </select>
          </div>
          <div className="field">
            <label htmlFor="gp-langs">Languages (comma-separated)</label>
            <input
              id="gp-langs"
              value={profileForm.languages}
              onChange={(e) => setProfileForm({ ...profileForm, languages: e.target.value })}
              disabled={savingProfile}
            />
          </div>
          <div className="field">
            <label htmlFor="gp-specs">Specialties (comma-separated)</label>
            <input
              id="gp-specs"
              value={profileForm.specialties}
              onChange={(e) => setProfileForm({ ...profileForm, specialties: e.target.value })}
              disabled={savingProfile}
            />
          </div>
          <label className="check-row">
            <input
              type="checkbox"
              checked={profileForm.inquiryAvailable}
              onChange={(e) => setProfileForm({ ...profileForm, inquiryAvailable: e.target.checked })}
            />
            <span>Accepting traveler inquiries</span>
          </label>
          <div className="field">
            <label htmlFor="gp-av">Availability notes</label>
            <input
              id="gp-av"
              value={profileForm.availabilityNotes}
              onChange={(e) => setProfileForm({ ...profileForm, availabilityNotes: e.target.value })}
              disabled={savingProfile}
            />
          </div>
          <div className="cta-row">
            <button type="submit" className="btn btn-primary" disabled={savingProfile}>
              {savingProfile ? "Saving..." : "Update profile"}
            </button>
            <Link className="btn btn-ghost" to="/guide-application">
              {t("guidePortal.editApplication")}
            </Link>
          </div>
        </form>
      </section> : null}

      {providerType === "ActivityProvider" ? (
        <section id="provider-listings" style={{ marginTop: 44 }}>
          <h2>{t("guidePortal.offeringsTitle")}</h2>
          {activities.length === 0 ? <p className="muted">{t("guidePortal.noListings")}</p> : (
            <div className="card-grid">
              {activities.map((activity) => (
                <article className="card" key={activity.id}>
                  <h3>{activity.name}</h3>
                  <p>{activity.description}</p>
                  <p className="small muted">{activity.category} · {activity.locationName} · {activity.status}</p>
                  <details>
                    <summary>{t("common.edit")}</summary>
                    <form className="form-card" onSubmit={(event) => submitActivity(event, activity)}>
                      <div className="field"><label htmlFor={`activity-${activity.id}-name-en`}>{t("guidePortal.activityName")} (English)</label><input id={`activity-${activity.id}-name-en`} name="nameEn" required defaultValue={activity.name} /></div>
                      <div className="field"><label htmlFor={`activity-${activity.id}-name-ar`}>{t("guidePortal.activityName")} (العربية)</label><input id={`activity-${activity.id}-name-ar`} name="nameAr" /></div>
                      <div className="field"><label htmlFor={`activity-${activity.id}-description-en`}>{t("guidePortal.activityDescription")} (English)</label><textarea id={`activity-${activity.id}-description-en`} name="descriptionEn" required defaultValue={activity.description} /></div>
                      <div className="field"><label htmlFor={`activity-${activity.id}-description-ar`}>{t("guidePortal.activityDescription")} (العربية)</label><textarea id={`activity-${activity.id}-description-ar`} name="descriptionAr" /></div>
                      <div className="field"><label htmlFor={`activity-${activity.id}-category`}>{t("guidePortal.activityCategory")}</label><input id={`activity-${activity.id}-category`} name="category" required defaultValue={activity.category} /></div>
                      <div className="field"><label htmlFor={`activity-${activity.id}-location`}>{t("guidePortal.activityLocation")}</label><input id={`activity-${activity.id}-location`} name="locationName" required defaultValue={activity.locationName} /></div>
                      <div className="field"><label htmlFor={`activity-${activity.id}-duration`}>Duration (minutes)</label><input id={`activity-${activity.id}-duration`} name="durationMinutes" type="number" min="1" defaultValue={activity.durationMinutes || ""} /></div>
                      <div className="field"><label htmlFor={`activity-${activity.id}-price`}>{t("guidePortal.price")}</label><input id={`activity-${activity.id}-price`} name="indicativeMinPrice" type="number" min="0" defaultValue={activity.indicativeMinPrice || ""} /></div>
                      <div className="field"><label htmlFor={`activity-${activity.id}-currency`}>{t("admin.currency")}</label><input id={`activity-${activity.id}-currency`} name="currency" maxLength={3} defaultValue={activity.currency || "EGP"} /></div>
                      <button className="btn btn-primary" type="submit" disabled={busyAction === `activity-${activity.id}`}>{t("common.save")}</button>
                    </form>
                  </details>
                  <button className="btn btn-ghost" type="button" disabled={busyAction === `activity-${activity.id}`} onClick={() => archiveActivity(activity.id)}>
                    {t("guidePortal.archiveListing")}
                  </button>
                </article>
              ))}
            </div>
          )}
          {canManageListings ? (
            <form className="form-card" onSubmit={(event) => submitActivity(event)}>
              <h3>{t("guidePortal.createListing")}</h3>
              <div className="field"><label htmlFor="activity-create-name-en">{t("guidePortal.activityName")} (English)</label><input id="activity-create-name-en" name="nameEn" required value={activityDraft.nameEn} onChange={(event) => setActivityDraft({ ...activityDraft, nameEn: event.target.value })} /></div>
              <div className="field"><label htmlFor="activity-create-name-ar">{t("guidePortal.activityName")} (العربية)</label><input id="activity-create-name-ar" name="nameAr" value={activityDraft.nameAr} onChange={(event) => setActivityDraft({ ...activityDraft, nameAr: event.target.value })} /></div>
              <div className="field"><label htmlFor="activity-create-description-en">{t("guidePortal.activityDescription")} (English)</label><textarea id="activity-create-description-en" name="descriptionEn" required value={activityDraft.descriptionEn} onChange={(event) => setActivityDraft({ ...activityDraft, descriptionEn: event.target.value })} /></div>
              <div className="field"><label htmlFor="activity-create-description-ar">{t("guidePortal.activityDescription")} (العربية)</label><textarea id="activity-create-description-ar" name="descriptionAr" value={activityDraft.descriptionAr} onChange={(event) => setActivityDraft({ ...activityDraft, descriptionAr: event.target.value })} /></div>
              <div className="field"><label htmlFor="activity-create-category">{t("guidePortal.activityCategory")}</label><input id="activity-create-category" name="category" required value={activityDraft.category} onChange={(event) => setActivityDraft({ ...activityDraft, category: event.target.value })} /></div>
              <div className="field"><label htmlFor="activity-create-location">{t("guidePortal.activityLocation")}</label><input id="activity-create-location" name="locationName" required value={activityDraft.locationName} onChange={(event) => setActivityDraft({ ...activityDraft, locationName: event.target.value })} /></div>
              <div className="field"><label htmlFor="activity-create-duration">Duration (minutes)</label><input id="activity-create-duration" name="durationMinutes" type="number" min="1" value={activityDraft.durationMinutes} onChange={(event) => setActivityDraft({ ...activityDraft, durationMinutes: event.target.value })} /></div>
              <div className="field"><label htmlFor="activity-create-price">{t("guidePortal.price")}</label><input id="activity-create-price" name="indicativeMinPrice" type="number" min="0" value={activityDraft.indicativeMinPrice} onChange={(event) => setActivityDraft({ ...activityDraft, indicativeMinPrice: event.target.value })} /></div>
              <div className="field"><label htmlFor="activity-create-currency">{t("admin.currency")}</label><input id="activity-create-currency" name="currency" maxLength={3} value={activityDraft.currency} onChange={(event) => setActivityDraft({ ...activityDraft, currency: event.target.value })} /></div>
              <button className="btn btn-primary" type="submit" disabled={busyAction === "activity-create"}>{t("guidePortal.createListing")}</button>
            </form>
          ) : null}
        </section>
      ) : null}

      {providerType === "SouvenirShopOwner" ? (
        <section id="provider-listings" style={{ marginTop: 44 }}>
          <h2>{t("guidePortal.offeringsTitle")}</h2>
          {shops.length === 0 ? <p className="muted">{t("guidePortal.noListings")}</p> : (
            <div className="card-grid">
              {shops.map((shop) => (
                <article className="card" key={shop.id}>
                  <h3>{shop.name}</h3>
                  <p>{shop.description}</p>
                  <p className="small muted">{shop.addressOrArea} · {shop.status}</p>
                  <details>
                    <summary>{t("common.edit")}</summary>
                    <form className="form-card" onSubmit={(event) => submitShop(event, shop)}>
                      <div className="field"><label htmlFor={`shop-${shop.id}-name-en`}>{t("guidePortal.shopName")} (English)</label><input id={`shop-${shop.id}-name-en`} name="nameEn" required defaultValue={shop.name} /></div>
                      <div className="field"><label htmlFor={`shop-${shop.id}-name-ar`}>{t("guidePortal.shopName")} (العربية)</label><input id={`shop-${shop.id}-name-ar`} name="nameAr" /></div>
                      <div className="field"><label htmlFor={`shop-${shop.id}-description-en`}>{t("guidePortal.shopDescription")} (English)</label><textarea id={`shop-${shop.id}-description-en`} name="descriptionEn" required defaultValue={shop.description} /></div>
                      <div className="field"><label htmlFor={`shop-${shop.id}-description-ar`}>{t("guidePortal.shopDescription")} (العربية)</label><textarea id={`shop-${shop.id}-description-ar`} name="descriptionAr" /></div>
                      <div className="field"><label htmlFor={`shop-${shop.id}-address`}>{t("guidePortal.shopAddress")}</label><input id={`shop-${shop.id}-address`} name="addressOrArea" required defaultValue={shop.addressOrArea} /></div>
                      <button className="btn btn-primary" type="submit" disabled={busyAction === `shop-${shop.id}`}>{t("common.save")}</button>
                    </form>
                  </details>
                  <button className="btn btn-ghost" type="button" disabled={busyAction === `shop-${shop.id}`} onClick={() => archiveShop(shop.id)}>
                    {t("guidePortal.archiveListing")}
                  </button>
                  {(shop.products || []).map((product) => (
                    <div className="card" key={product.id}>
                      <p><strong>{product.name}</strong> · {product.isActive ? "Active" : "Archived"}</p>
                      <p className="small">{product.description}</p>
                      <details>
                        <summary>{t("common.edit")}</summary>
                        <form className="form-card" onSubmit={(event) => addShopProduct(event, shop.id, product)}>
                          <div className="field"><label htmlFor={`product-${product.id}-name-en`}>{t("guidePortal.shopProductName")} (English)</label><input id={`product-${product.id}-name-en`} name="nameEn" required defaultValue={product.name} /></div>
                          <div className="field"><label htmlFor={`product-${product.id}-name-ar`}>{t("guidePortal.shopProductName")} (العربية, optional)</label><input id={`product-${product.id}-name-ar`} name="nameAr" /></div>
                          <div className="field"><label htmlFor={`product-${product.id}-description-en`}>{t("guidePortal.shopProductDescription")} (English)</label><textarea id={`product-${product.id}-description-en`} name="descriptionEn" required defaultValue={product.description} /></div>
                          <div className="field"><label htmlFor={`product-${product.id}-description-ar`}>{t("guidePortal.shopProductDescription")} (العربية, optional)</label><textarea id={`product-${product.id}-description-ar`} name="descriptionAr" /></div>
                          <div className="field"><label htmlFor={`product-${product.id}-min-price`}>{t("guidePortal.price")} · min</label><input id={`product-${product.id}-min-price`} name="minPrice" type="number" min="0" step="0.01" defaultValue={product.minPrice ?? ""} /></div>
                          <div className="field"><label htmlFor={`product-${product.id}-max-price`}>{t("guidePortal.price")} · max</label><input id={`product-${product.id}-max-price`} name="maxPrice" type="number" min="0" step="0.01" defaultValue={product.maxPrice ?? ""} /></div>
                          <div className="field"><label htmlFor={`product-${product.id}-currency`}>{t("admin.currency")}</label><input id={`product-${product.id}-currency`} name="currency" maxLength={3} defaultValue={product.currency || "EGP"} /></div>
                          <button className="btn btn-primary" type="submit" disabled={busyAction === `product-${product.id}`}>{t("common.save")}</button>
                        </form>
                      </details>
                      {product.isActive ? (
                        <button
                          className="btn btn-ghost"
                          type="button"
                          disabled={busyAction === `product-${product.id}`}
                          onClick={() => archiveShopProduct(shop.id, product.id)}
                        >
                          {t("guidePortal.archiveListing")}
                        </button>
                      ) : null}
                    </div>
                  ))}
                  <details>
                    <summary>{t("guidePortal.createListing")} · product</summary>
                    <form className="form-card" onSubmit={(event) => addShopProduct(event, shop.id)}>
                      <div className="field"><label htmlFor={`shop-${shop.id}-product-create-name-en`}>{t("guidePortal.shopProductName")} (English)</label><input id={`shop-${shop.id}-product-create-name-en`} name="nameEn" required /></div>
                      <div className="field"><label htmlFor={`shop-${shop.id}-product-create-name-ar`}>{t("guidePortal.shopProductName")} (العربية)</label><input id={`shop-${shop.id}-product-create-name-ar`} name="nameAr" /></div>
                      <div className="field"><label htmlFor={`shop-${shop.id}-product-create-description-en`}>{t("guidePortal.shopProductDescription")} (English)</label><textarea id={`shop-${shop.id}-product-create-description-en`} name="descriptionEn" required /></div>
                      <div className="field"><label htmlFor={`shop-${shop.id}-product-create-description-ar`}>{t("guidePortal.shopProductDescription")} (العربية)</label><textarea id={`shop-${shop.id}-product-create-description-ar`} name="descriptionAr" /></div>
                      <div className="field"><label htmlFor={`shop-${shop.id}-product-create-min-price`}>{t("guidePortal.price")} · min</label><input id={`shop-${shop.id}-product-create-min-price`} name="minPrice" type="number" min="0" step="0.01" /></div>
                      <div className="field"><label htmlFor={`shop-${shop.id}-product-create-max-price`}>{t("guidePortal.price")} · max</label><input id={`shop-${shop.id}-product-create-max-price`} name="maxPrice" type="number" min="0" step="0.01" /></div>
                      <div className="field"><label htmlFor={`shop-${shop.id}-product-create-currency`}>{t("admin.currency")}</label><input id={`shop-${shop.id}-product-create-currency`} name="currency" maxLength={3} defaultValue="EGP" /></div>
                      <button className="btn btn-primary" type="submit" disabled={busyAction === `product-${shop.id}`}>{t("guidePortal.createListing")}</button>
                    </form>
                  </details>
                </article>
              ))}
            </div>
          )}
          {canManageListings ? (
            <form className="form-card" onSubmit={(event) => submitShop(event)}>
              <h3>{t("guidePortal.createListing")}</h3>
              <div className="field"><label htmlFor="shop-create-name-en">{t("guidePortal.shopName")} (English)</label><input id="shop-create-name-en" name="nameEn" required value={shopDraft.nameEn} onChange={(event) => setShopDraft({ ...shopDraft, nameEn: event.target.value })} /></div>
              <div className="field"><label htmlFor="shop-create-name-ar">{t("guidePortal.shopName")} (العربية)</label><input id="shop-create-name-ar" name="nameAr" value={shopDraft.nameAr} onChange={(event) => setShopDraft({ ...shopDraft, nameAr: event.target.value })} /></div>
              <div className="field"><label htmlFor="shop-create-description-en">{t("guidePortal.shopDescription")} (English)</label><textarea id="shop-create-description-en" name="descriptionEn" required value={shopDraft.descriptionEn} onChange={(event) => setShopDraft({ ...shopDraft, descriptionEn: event.target.value })} /></div>
              <div className="field"><label htmlFor="shop-create-description-ar">{t("guidePortal.shopDescription")} (العربية)</label><textarea id="shop-create-description-ar" name="descriptionAr" value={shopDraft.descriptionAr} onChange={(event) => setShopDraft({ ...shopDraft, descriptionAr: event.target.value })} /></div>
              <div className="field"><label htmlFor="shop-create-address">{t("guidePortal.shopAddress")}</label><input id="shop-create-address" name="addressOrArea" required value={shopDraft.addressOrArea} onChange={(event) => setShopDraft({ ...shopDraft, addressOrArea: event.target.value })} /></div>
              <button className="btn btn-primary" type="submit" disabled={busyAction === "shop-create"}>{t("guidePortal.createListing")}</button>
            </form>
          ) : null}
        </section>
      ) : null}
    </div>
  );
}
