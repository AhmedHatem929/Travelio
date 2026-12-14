import { useEffect, useRef, useState } from "react";
import { Link, useSearchParams } from "react-router";
import { Badge, ErrorBanner, LoadingState } from "../../components/ui.jsx";
import { useApp } from "../../context/AppContext.jsx";
import { useToast } from "../../context/ToastContext.jsx";
import { useI18n } from "../../i18n/index.js";
import { guidesRepository } from "../../services/repositories/index.js";

const ALLOWED_EXTS = [".pdf", ".png", ".jpg", ".jpeg"];

function getVerificationMethodKey(providerType) {
  if (providerType === "TourGuide") return "guideApplication.verificationMethodGuide";
  if (providerType === "ActivityProvider") return "guideApplication.verificationMethodActivity";
  return "guideApplication.verificationMethodShop";
}

export default function GuideApplication() {
  const { user, refreshProfile } = useApp();
  const { push } = useToast();
  const { t } = useI18n();
  const [searchParams] = useSearchParams();
  const requestedType = searchParams.get("type");
  const initialProviderType = ["TourGuide", "SouvenirShopOwner", "ActivityProvider"].includes(requestedType)
    ? requestedType
    : "TourGuide";

  const [form, setForm] = useState({
    providerType: initialProviderType,
    displayName: user?.fullName || "",
    bio: "",
    serviceRegionId: "1",
    languages: "English, Arabic",
    specialties: "Ancient Egypt, Museums",
    priceBasis: "PerDay",
    indicativeMinPrice: "",
    indicativeMaxPrice: "",
    currency: "EGP",
    verificationMethod: t("guideApplication.verificationMethodGuide"),
    availabilityNotes: "",
    contactEmail: user?.email || "",
    contactPhone: "",
    businessAddress: "",
    businessDetails: "",
    websiteUrl: "",
    images: [],
  });
  const verificationMethodDefault = t(getVerificationMethodKey(form.providerType));
  const previousVerificationMethodDefault = useRef(verificationMethodDefault);
  useEffect(() => {
    setForm((current) => current.verificationMethod === previousVerificationMethodDefault.current
      ? { ...current, verificationMethod: verificationMethodDefault }
      : current);
    previousVerificationMethodDefault.current = verificationMethodDefault;
  }, [verificationMethodDefault]);

  const [evidenceFile, setEvidenceFile] = useState(null);
  const [errors, setErrors] = useState({});
  const [submitting, setSubmitting] = useState(false);
  const [submittedProfile, setSubmittedProfile] = useState(null);
  const [existingApplication, setExistingApplication] = useState(null);
  const [applicationLoading, setApplicationLoading] = useState(true);
  const [applicationLoadError, setApplicationLoadError] = useState(null);
  const [applicationLoadRetry, setApplicationLoadRetry] = useState(0);

  useEffect(() => {
    let active = true;
    setApplicationLoading(true);
    setApplicationLoadError(null);
    guidesRepository.fetchOwnApplication()
      .then((application) => {
        if (!active) return;
        setExistingApplication(application);
        if (application.applicationStatus === "Rejected") {
          setForm((current) => ({
            ...current,
            providerType: application.providerType,
            displayName: application.displayName || current.displayName,
            bio: application.bio || "",
            serviceRegionId: String(application.serviceRegionId || 1),
            languages: (application.languages || []).join(", "),
            specialties: (application.specialties || []).join(", "),
            contactEmail: application.contactEmail || user?.email || "",
            contactPhone: application.contactPhone || "",
            businessAddress: application.businessAddress || "",
            businessDetails: application.businessDetails || "",
            websiteUrl: application.websiteUrl || "",
            verificationMethod: t(getVerificationMethodKey(application.providerType)),
          }));
        }
      })
      .catch((error) => {
        if (!active) return;
        if (error?.status !== 404) setApplicationLoadError(error);
      })
      .finally(() => {
        if (active) setApplicationLoading(false);
      });

    return () => {
      active = false;
    };
  }, [applicationLoadRetry, t, user?.email]);

  const submit = async (e) => {
    e.preventDefault();
    const next = {};
    if (form.displayName.trim().length < 2) next.displayName = t("guideApplication.errName");
    if (form.bio.trim().length < 15) next.bio = t("guideApplication.errBio");
    if (form.providerType === "TourGuide" && !form.languages.trim()) {
      next.languages = t("guideApplication.errLanguages");
    }
    if (!form.specialties.trim()) next.specialties = t("guideApplication.errSpecialties");
    if (form.providerType !== "TourGuide" && !form.businessDetails.trim()) {
      next.businessDetails = t("guideApplication.businessDetailsRequired");
    }
    if (!form.verificationMethod.trim()) next.verificationMethod = "Specify the verification method.";
    if (!form.contactEmail.trim()) next.contactEmail = t("guideApplication.errEmail");
    if (!form.contactPhone.trim()) next.contactPhone = t("guideApplication.contactPhone");
    if (!form.businessAddress.trim()) next.businessAddress = t("guideApplication.businessAddress");
    if (form.websiteUrl && !form.websiteUrl.trim().toLowerCase().startsWith("https://")) {
      next.websiteUrl = "Use an HTTPS website URL.";
    }
    const images = form.images.filter((image) => image.url.trim());
    images.forEach((image, index) => {
      if (!image.url.trim().toLowerCase().startsWith("https://")) {
        next[`image-${index}`] = "Use an HTTPS image URL.";
      } else if (!image.altTextEn.trim() || !image.rightsConfirmed) {
        next[`image-${index}`] = "Add an English description and confirm image usage rights.";
      }
    });
    if (images.length > 5) next.images = "You can submit up to five images.";
    if (!evidenceFile) {
      next.evidenceFile = "Upload a PDF, PNG, or JPG verification document (max 10 MB).";
    } else {
      const lower = evidenceFile.name.toLowerCase();
      if (!ALLOWED_EXTS.some((ext) => lower.endsWith(ext))) {
        next.evidenceFile = "Only .pdf, .png, .jpg, or .jpeg files are allowed.";
      } else if (evidenceFile.size > 10 * 1024 * 1024) {
        next.evidenceFile = "Evidence file must be 10 MB or smaller.";
      }
    }

    setErrors(next);
    if (Object.keys(next).length) return;

    const minPrice = form.indicativeMinPrice !== "" ? Number(form.indicativeMinPrice) : null;
    const maxPrice = form.indicativeMaxPrice !== "" ? Number(form.indicativeMaxPrice) : null;

    const metadata = {
      providerType: form.providerType,
      displayName: form.displayName.trim(),
      bio: form.bio.trim(),
      serviceRegionId: Number(form.serviceRegionId),
      languages: form.languages.split(",").map((x) => x.trim()).filter(Boolean),
      specialties: form.specialties.split(",").map((x) => x.trim()).filter(Boolean),
      priceBasis: minPrice != null || maxPrice != null ? form.priceBasis : null,
      indicativeMinPrice: minPrice,
      indicativeMaxPrice: maxPrice,
      currency: minPrice != null || maxPrice != null ? form.currency : null,
      verificationMethod: form.verificationMethod.trim(),
      availabilityNotes: form.availabilityNotes.trim() || null,
      contactEmail: form.contactEmail.trim(),
      contactPhone: form.contactPhone.trim(),
      businessAddress: form.businessAddress.trim(),
      businessDetails: form.businessDetails.trim() || null,
      websiteUrl: form.websiteUrl.trim() || null,
      latitude: null,
      longitude: null,
      images: images.map((image) => ({
        url: image.url.trim(),
        altTextEn: image.altTextEn.trim(),
        altTextAr: image.altTextAr.trim() || null,
        attribution: image.attribution.trim() || null,
        rightsConfirmed: image.rightsConfirmed,
      })),
    };

    setSubmitting(true);
    try {
      const result = await guidesRepository.submitOnboarding(metadata, evidenceFile);
      await refreshProfile().catch(() => null);
      const application = { ...result, applicationStatus: result.applicationStatus || "Pending" };
      setExistingApplication(application);
      setSubmittedProfile(application);
      push(t("guideApplication.toastSubmitted"));
    } catch (err) {
      setErrors({
        ...(err?.validationErrors || {}),
        form: err?.message || "Could not submit onboarding application.",
      });
    } finally {
      setSubmitting(false);
    }
  };

  if (applicationLoading) return <LoadingState />;

  if (applicationLoadError) {
    return (
      <div className="wrap" style={{ padding: "48px 0" }}>
        <ErrorBanner
          error={applicationLoadError}
          onRetry={() => setApplicationLoadRetry((attempt) => attempt + 1)}
        />
      </div>
    );
  }

  const displayedApplication = submittedProfile || existingApplication;
  const applicationStatus = displayedApplication?.applicationStatus;
  const statusLabels = {
    Pending: t("guideApplication.statusPending"),
    Approved: t("guideApplication.statusApproved"),
    Rejected: t("guideApplication.statusRejected"),
    Suspended: t("guideApplication.statusSuspended"),
  };

  if (displayedApplication && applicationStatus !== "Rejected") {
    return (
      <div className="wrap" style={{ padding: "48px 0" }}>
        <p className="kicker">{t("guideApplication.kicker")}</p>
        <h1>{applicationStatus === "Pending" ? t("guideApplication.pendingTitle") : statusLabels[applicationStatus]}</h1>
        <div className="success-box">
          <p>
            {displayedApplication.displayName} · {displayedApplication.providerType}
          </p>
          <p>
            {t("guideApplication.applicationStatusTitle")}:{" "}
            <Badge>{statusLabels[applicationStatus] || applicationStatus}</Badge>
          </p>
          <p className="small muted">
            {t(`guideApplication.statusMessage${applicationStatus}`)}
          </p>
          <div className="cta-row" style={{ marginTop: 14 }}>
            <Link className="btn btn-primary" to="/guide-portal">{t("guideApplication.dashboardLink")}</Link>
            <Link className="btn btn-ghost" to="/become-a-provider">{t("guideApplication.landingLink")}</Link>
          </div>
        </div>
      </div>
    );
  }

  const isTourGuide = form.providerType === "TourGuide";
  const specialtiesLabel = isTourGuide
    ? t("guideApplication.fieldGuideSpecialties")
    : form.providerType === "ActivityProvider"
      ? t("guideApplication.fieldActivityCategories")
      : t("guideApplication.fieldProductCategories");
  const providerTypeHelpKey = isTourGuide
    ? "providerTypeGuideHelp"
    : form.providerType === "ActivityProvider"
      ? "providerTypeActivityHelp"
      : "providerTypeShopHelp";

  return (
    <div className="wrap" style={{ paddingBottom: 72 }}>
      <p className="kicker" style={{ marginTop: 28 }}>
        {t("guideApplication.kicker")}
      </p>
      <h1>{t("guideApplication.title")}</h1>
      <p className="lede">
        {t("guideApplication.lede")}
      </p>
      {applicationStatus === "Rejected" ? (
        <div className="warn-banner" role="status">
          <strong>{statusLabels.Rejected}</strong>
          <p>{t("guideApplication.rejectedResubmit")}</p>
        </div>
      ) : null}
      <Link to="/become-a-provider">{t("guideApplication.landingLink")}</Link>

      <form className="form-card" onSubmit={submit}>
        {errors.form ? <div className="warn-banner">{errors.form}</div> : null}

        <div className="field">
          <label htmlFor="gpt">{t("guideApplication.providerType")}</label>
          <select
            id="gpt"
            value={form.providerType}
            onChange={(e) => {
              const providerType = e.target.value;
              setForm({
                ...form,
                providerType,
                verificationMethod: t(getVerificationMethodKey(providerType)),
              });
            }}
            disabled={submitting}
          >
            <option value="TourGuide">{t("guideApplication.tourGuide")}</option>
            <option value="ActivityProvider">{t("guideApplication.activityProvider")}</option>
            <option value="SouvenirShopOwner">{t("guideApplication.souvenirShop")}</option>
          </select>
          <p className="small muted">{t(`guideApplication.${providerTypeHelpKey}`)}</p>
        </div>

        <div className="field">
          <label htmlFor="gn">{t("guideApplication.fieldName")}</label>
          <input
            id="gn"
            value={form.displayName}
            onChange={(e) => setForm({ ...form, displayName: e.target.value })}
            disabled={submitting}
          />
          {errors.displayName ? <span className="field-error">{errors.displayName}</span> : null}
        </div>

        <div className="field">
          <label htmlFor="gbio">
            {isTourGuide
              ? t("guideApplication.guideDetails")
              : form.providerType === "ActivityProvider"
                ? t("guideApplication.activityDetails")
                : t("guideApplication.shopDetails")}
          </label>
          <textarea
            id="gbio"
            value={form.bio}
            onChange={(e) => setForm({ ...form, bio: e.target.value })}
            disabled={submitting}
          />
          {errors.bio ? <span className="field-error">{errors.bio}</span> : null}
        </div>

        <div className="field">
          <label htmlFor="greg">{t("destinations.regionLabel")}</label>
          <select
            id="greg"
            value={form.serviceRegionId}
            onChange={(e) => setForm({ ...form, serviceRegionId: e.target.value })}
            disabled={submitting}
          >
            <option value="1">{t("regions.cairoGiza")}</option>
            <option value="2">{t("regions.luxor")}</option>
            <option value="3">{t("regions.aswan")}</option>
          </select>
        </div>

        <div className="field">
          <label htmlFor="gla">
            {isTourGuide
              ? t("guideApplication.fieldLanguages")
              : t("guideApplication.fieldLanguagesOptional")}
          </label>
          <p className="small muted">{t("guideApplication.languageHelp")}</p>
          <input
            id="gla"
            value={form.languages}
            onChange={(e) => setForm({ ...form, languages: e.target.value })}
            disabled={submitting}
          />
          {errors.languages ? <span className="field-error">{errors.languages}</span> : null}
        </div>

        <div className="field">
          <label htmlFor="gsp">{specialtiesLabel}</label>
          <p className="small muted">{t("guideApplication.specialtiesHelp")}</p>
          <input
            id="gsp"
            value={form.specialties}
            onChange={(e) => setForm({ ...form, specialties: e.target.value })}
            disabled={submitting}
          />
          {errors.specialties ? <span className="field-error">{errors.specialties}</span> : null}
        </div>

        <div className="field">
          <label htmlFor="gp">{t("guideApplication.fieldPriceBasis")}</label>
          <select
            id="gp"
            value={form.priceBasis}
            onChange={(e) => setForm({ ...form, priceBasis: e.target.value })}
            disabled={submitting}
          >
            <option value="PerDay">Per day</option>
            <option value="PerHour">Per hour</option>
            <option value="PerGroup">Per group</option>
            <option value="PerPerson">Per person</option>
            <option value="PerService">Per service</option>
            <option value="Fixed">Fixed</option>
          </select>
        </div>

        <div className="chip-row" style={{ gap: 16 }}>
          <div className="field" style={{ flex: 1 }}>
            <label htmlFor="gmin">Indicative min price (optional)</label>
            <input
              id="gmin"
              type="number"
              min="0"
              value={form.indicativeMinPrice}
              onChange={(e) => setForm({ ...form, indicativeMinPrice: e.target.value })}
              disabled={submitting}
            />
          </div>
          <div className="field" style={{ flex: 1 }}>
            <label htmlFor="gmax">Indicative max price (optional)</label>
            <input
              id="gmax"
              type="number"
              min="0"
              value={form.indicativeMaxPrice}
              onChange={(e) => setForm({ ...form, indicativeMaxPrice: e.target.value })}
              disabled={submitting}
            />
          </div>
          <div className="field" style={{ width: 120 }}>
            <label htmlFor="gcur">Currency</label>
            <select
              id="gcur"
              value={form.currency}
              onChange={(e) => setForm({ ...form, currency: e.target.value })}
              disabled={submitting}
            >
              <option value="EGP">EGP</option>
              <option value="USD">USD</option>
              <option value="EUR">EUR</option>
            </select>
          </div>
        </div>

        <div className="field">
          <label htmlFor="gvm">Verification method</label>
          <input
            id="gvm"
            value={form.verificationMethod}
            onChange={(e) => setForm({ ...form, verificationMethod: e.target.value })}
            disabled={submitting}
          />
          {errors.verificationMethod ? <span className="field-error">{errors.verificationMethod}</span> : null}
        </div>

        <div className="field">
          <label htmlFor="gav">Availability notes (optional)</label>
          <input
            id="gav"
            value={form.availabilityNotes}
            onChange={(e) => setForm({ ...form, availabilityNotes: e.target.value })}
            disabled={submitting}
          />
        </div>

        <div className="field">
          <label htmlFor="g-contact-email">{t("guideApplication.contactEmail")}</label>
          <input
            id="g-contact-email"
            type="email"
            autoComplete="email"
            value={form.contactEmail}
            onChange={(e) => setForm({ ...form, contactEmail: e.target.value })}
            disabled={submitting}
          />
          {errors.contactEmail ? <span className="field-error">{errors.contactEmail}</span> : null}
        </div>

        <div className="field">
          <label htmlFor="g-contact-phone">{t("guideApplication.contactPhone")}</label>
          <input
            id="g-contact-phone"
            type="tel"
            autoComplete="tel"
            value={form.contactPhone}
            onChange={(e) => setForm({ ...form, contactPhone: e.target.value })}
            disabled={submitting}
          />
          {errors.contactPhone ? <span className="field-error">{errors.contactPhone}</span> : null}
        </div>

        <div className="field">
          <label htmlFor="g-business-address">{t("guideApplication.businessAddress")}</label>
          <input
            id="g-business-address"
            autoComplete="street-address"
            value={form.businessAddress}
            onChange={(e) => setForm({ ...form, businessAddress: e.target.value })}
            disabled={submitting}
          />
          {errors.businessAddress ? <span className="field-error">{errors.businessAddress}</span> : null}
        </div>

        <div className="field">
          <label htmlFor="g-business-details">{t("guideApplication.businessDetails")}</label>
          <textarea
            id="g-business-details"
            value={form.businessDetails}
            onChange={(e) => setForm({ ...form, businessDetails: e.target.value })}
            required={form.providerType !== "TourGuide"}
            disabled={submitting}
          />
          {errors.businessDetails ? <span className="field-error">{errors.businessDetails}</span> : null}
        </div>

        <div className="field">
          <label htmlFor="g-website">{t("guideApplication.websiteUrl")}</label>
          <input
            id="g-website"
            type="url"
            value={form.websiteUrl}
            onChange={(e) => setForm({ ...form, websiteUrl: e.target.value })}
            disabled={submitting}
          />
          {errors.websiteUrl ? <span className="field-error">{errors.websiteUrl}</span> : null}
        </div>

        <fieldset className="form-card">
          <legend>{t("guideApplication.imageUrl")}</legend>
          {form.images.map((image, index) => (
            <div className="field" key={`provider-image-${index}`}>
              <label htmlFor={`provider-image-url-${index}`}>{t("guideApplication.imageUrl")}</label>
              <input
                id={`provider-image-url-${index}`}
                type="url"
                value={image.url}
                onChange={(e) => setForm({
                  ...form,
                  images: form.images.map((item, itemIndex) =>
                    itemIndex === index ? { ...item, url: e.target.value } : item),
                })}
                disabled={submitting}
              />
              <label htmlFor={`provider-image-alt-${index}`}>{t("guideApplication.imageAlt")}</label>
              <input
                id={`provider-image-alt-${index}`}
                value={image.altTextEn}
                onChange={(e) => setForm({
                  ...form,
                  images: form.images.map((item, itemIndex) =>
                    itemIndex === index ? { ...item, altTextEn: e.target.value } : item),
                })}
                disabled={submitting}
              />
              <label htmlFor={`provider-image-alt-ar-${index}`}>{t("guideApplication.imageAlt")} (العربية, optional)</label>
              <input
                id={`provider-image-alt-ar-${index}`}
                value={image.altTextAr}
                onChange={(e) => setForm({
                  ...form,
                  images: form.images.map((item, itemIndex) =>
                    itemIndex === index ? { ...item, altTextAr: e.target.value } : item),
                })}
                disabled={submitting}
              />
              <label htmlFor={`provider-image-credit-${index}`}>{t("guideApplication.imageAttribution")}</label>
              <input
                id={`provider-image-credit-${index}`}
                value={image.attribution}
                onChange={(e) => setForm({
                  ...form,
                  images: form.images.map((item, itemIndex) =>
                    itemIndex === index ? { ...item, attribution: e.target.value } : item),
                })}
                disabled={submitting}
              />
              <label className="check-row" htmlFor={`provider-image-rights-${index}`}>
                <input
                  id={`provider-image-rights-${index}`}
                  type="checkbox"
                  checked={image.rightsConfirmed}
                  onChange={(e) => setForm({
                    ...form,
                    images: form.images.map((item, itemIndex) =>
                      itemIndex === index ? { ...item, rightsConfirmed: e.target.checked } : item),
                  })}
                  disabled={submitting}
                />
                <span>{t("guideApplication.imageRights")}</span>
              </label>
              {errors[`image-${index}`] ? <span className="field-error">{errors[`image-${index}`]}</span> : null}
              <button
                type="button"
                className="btn btn-ghost"
                onClick={() => setForm({ ...form, images: form.images.filter((_, itemIndex) => itemIndex !== index) })}
                disabled={submitting}
              >
                {t("guideApplication.removeImage")}
              </button>
            </div>
          ))}
          {errors.images ? <span className="field-error">{errors.images}</span> : null}
          <button
            type="button"
            className="btn btn-ghost"
            onClick={() => setForm({
              ...form,
              images: [...form.images, { url: "", altTextEn: "", altTextAr: "", attribution: "", rightsConfirmed: false }],
            })}
            disabled={submitting || form.images.length >= 5}
          >
            {t("guideApplication.addImage")}
          </button>
        </fieldset>

        <div className="field">
          <label htmlFor="gev">{t("guideApplication.fieldEvidence")}</label>
          <input
            id="gev"
            type="file"
            accept=".pdf,.png,.jpg,.jpeg"
            onChange={(e) => setEvidenceFile(e.target.files?.[0] || null)}
            disabled={submitting}
          />
          {errors.evidenceFile ? <span className="field-error">{errors.evidenceFile}</span> : null}
        </div>

        <button className="btn btn-primary" type="submit" disabled={submitting}>
          {submitting ? t("guideApplication.submitting") : t("guideApplication.submit")}
        </button>
      </form>
    </div>
  );
}
