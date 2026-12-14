import { useState } from "react";
import { Link, useNavigate } from "react-router";
import { SafeImage } from "../../components/ui.jsx";
import { useApp } from "../../context/AppContext.jsx";
import { useToast } from "../../context/ToastContext.jsx";
import { useI18n } from "../../i18n/index.js";
import { catalogRepository } from "../../services/repositories/index.js";

function isStrongPassword(password) {
  return password.length >= 8 && /[A-Z]/.test(password) && /[a-z]/.test(password) && /\d/.test(password);
}

export default function CreateAccount() {
  const { register, language } = useApp();
  const { push } = useToast();
  const { t } = useI18n();
  const navigate = useNavigate();
  const images = catalogRepository.getImages();
  const [form, setForm] = useState({
    name: "",
    email: "",
    password: "",
    preferredLanguage: language === "ar" ? "ar" : "en",
    consent: false,
  });
  const [errors, setErrors] = useState({});
  const [submitting, setSubmitting] = useState(false);

  const submit = async (e) => {
    e.preventDefault();
    const next = {};
    if (form.name.trim().length < 2) next.name = t("auth.errName");
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(form.email.trim())) next.email = t("auth.errEmail");
    if (!isStrongPassword(form.password)) {
      next.password =
        t("auth.errPasswordStrong") ||
        "Use at least 8 characters with uppercase, lowercase, and a number.";
    }
    if (!form.consent) next.consent = t("auth.errConsent");
    setErrors(next);
    if (Object.keys(next).length) return;

    setSubmitting(true);
    try {
      const registration = await register({
        name: form.name,
        email: form.email.trim(),
        password: form.password,
        preferredLanguage: form.preferredLanguage,
        consent: form.consent,
      });
      push(t("auth.toastVerificationRequired"));
      const params = new URLSearchParams({
        userId: registration.userId,
        email: registration.email,
        deliveryStatus: registration.emailVerificationStatus,
      });
      navigate(`/verify-email?${params}`, { replace: true });
    } catch (err) {
      setErrors({
        ...(err?.validationErrors || {}),
        form: err?.message || "Could not create account.",
      });
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="auth-page">
      <div className="auth-layout">
        <aside className="auth-visual">
          <SafeImage src={images.luxorTemple} alt={t("regions.luxor")} fallbackLabel={t("regions.luxor")} />
          <div className="auth-visual-shade">
            <p className="auth-eyebrow">{t("auth.eyebrow")}</p>
            <h2>{t("auth.signUpVisualTitle")}</h2>
            <p>{t("auth.signUpVisualText")}</p>
          </div>
        </aside>
        <section className="auth-panel">
          <header className="auth-heading">
            <p className="kicker">{t("auth.signUpKicker")}</p>
            <h1>{t("auth.signUpTitle")}</h1>
            <p>{t("auth.signUpSubtitle")}</p>
          </header>
          <form className="form-card auth-card" onSubmit={submit}>
            {errors.form ? <div className="warn-banner">{errors.form}</div> : null}
            <div className="field">
              <label htmlFor="cn">{t("auth.fieldName")}</label>
              <input
                id="cn"
                value={form.name}
                onChange={(e) => setForm({ ...form, name: e.target.value })}
                autoComplete="name"
                disabled={submitting}
              />
              {errors.name || errors.fullName ? <span className="field-error">{errors.name || errors.fullName}</span> : null}
            </div>
            <div className="field">
              <label htmlFor="ce">{t("auth.fieldEmail")}</label>
              <input
                id="ce"
                type="email"
                value={form.email}
                onChange={(e) => setForm({ ...form, email: e.target.value })}
                autoComplete="email"
                disabled={submitting}
              />
              {errors.email ? <span className="field-error">{errors.email}</span> : null}
            </div>
            <div className="field">
              <label htmlFor="cp">{t("auth.fieldPassword")}</label>
              <input
                id="cp"
                type="password"
                value={form.password}
                onChange={(e) => setForm({ ...form, password: e.target.value })}
                autoComplete="new-password"
                disabled={submitting}
              />
              {errors.password ? <span className="field-error">{errors.password}</span> : null}
            </div>
            <div className="field">
              <label htmlFor="cl">{t("auth.fieldLanguage") || "Preferred language"}</label>
              <select
                id="cl"
                value={form.preferredLanguage}
                onChange={(e) => setForm({ ...form, preferredLanguage: e.target.value })}
                disabled={submitting}
              >
                <option value="en">English (en)</option>
                <option value="ar">العربية (ar)</option>
              </select>
            </div>
            <label className="check-row auth-consent">
              <input
                type="checkbox"
                checked={form.consent}
                onChange={(e) => setForm({ ...form, consent: e.target.checked })}
                disabled={submitting}
              />
              <span>{t("auth.consentText")}</span>
            </label>
            {errors.consent || errors.consentAccepted ? (
              <span className="field-error">{errors.consent || errors.consentAccepted}</span>
            ) : null}
            <button className="btn btn-primary auth-submit" type="submit" disabled={submitting}>
              {submitting ? t("auth.creatingAccount") || "Creating account..." : t("auth.signUpButton")}
            </button>
            <p className="small auth-switch">
              {t("auth.alreadyRegistered")} <Link to="/sign-in">{t("auth.signInButton")}</Link>
            </p>
            <div className="success-box auth-provider-cta">
              <p>{t("auth.providerCta")}</p>
              <Link className="btn btn-ghost" to="/become-a-provider">
                {t("nav.becomeProvider")}
              </Link>
            </div>
          </form>
        </section>
      </div>
    </div>
  );
}
