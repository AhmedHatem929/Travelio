import { useEffect, useState } from "react";
import { Link, useLocation, useNavigate } from "react-router";
import { SafeImage } from "../../components/ui.jsx";
import { useApp } from "../../context/AppContext.jsx";
import { useToast } from "../../context/ToastContext.jsx";
import { useI18n } from "../../i18n/index.js";
import { hasAnyRole } from "../../services/repositories/authRepository.js";
import { catalogRepository } from "../../services/repositories/index.js";

function defaultRouteForUser(user, fallbackPath) {
  if (hasAnyRole(user, ["Admin", "Editor", "Moderator"])) return "/admin";
  if (hasAnyRole(user, ["Provider"])) return "/guide-portal";
  return fallbackPath || "/";
}

export default function SignIn() {
  const { login, user } = useApp();
  const { push } = useToast();
  const { t } = useI18n();
  const navigate = useNavigate();
  const location = useLocation();
  const images = catalogRepository.getImages();
  const [form, setForm] = useState({ email: "", password: "" });
  const [errors, setErrors] = useState({});
  const [submitting, setSubmitting] = useState(false);

  const from = location.state?.from;

  useEffect(() => {
    if (!user) return;
    navigate(defaultRouteForUser(user, from), { replace: true });
  }, [from, navigate, user]);

  const submit = async (e) => {
    e.preventDefault();
    const next = {};
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(form.email.trim())) next.email = t("auth.errEmail");
    if (!form.password) next.password = t("auth.errPasswordRequired") || t("auth.errPassword");
    setErrors(next);
    if (Object.keys(next).length) return;

    setSubmitting(true);
    try {
      const signedIn = await login({ email: form.email.trim(), password: form.password });
      push(t("auth.toastSignedIn"));
      navigate(defaultRouteForUser(signedIn, from), { replace: true });
    } catch (err) {
      setErrors({
        ...(err?.validationErrors || {}),
        form: err?.message || "Invalid email or password.",
      });
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="auth-page">
      <div className="auth-layout">
        <aside className="auth-visual">
          <SafeImage src={images.gizaPlateau} alt={t("regions.cairoGiza")} fallbackLabel={t("regions.cairoGiza")} />
          <div className="auth-visual-shade">
            <p className="auth-eyebrow">{t("auth.eyebrow")}</p>
            <h2>{t("auth.signInVisualTitle")}</h2>
            <p>{t("auth.signInVisualText")}</p>
          </div>
        </aside>
        <section className="auth-panel">
          <header className="auth-heading">
            <p className="kicker">{t("auth.signInKicker")}</p>
            <h1>{t("auth.signInTitle")}</h1>
            <p>{t("auth.signInSubtitle")}</p>
          </header>
          <form className="form-card auth-card" onSubmit={submit}>
            {errors.form ? <div className="warn-banner">{errors.form}</div> : null}
            <div className="field">
              <label htmlFor="se">{t("auth.fieldEmail")}</label>
              <input
                id="se"
                type="email"
                value={form.email}
                onChange={(e) => setForm({ ...form, email: e.target.value })}
                autoComplete="username"
                disabled={submitting}
              />
              {errors.email ? <span className="field-error">{errors.email}</span> : null}
            </div>
            <div className="field">
              <label htmlFor="sp">{t("auth.fieldPassword")}</label>
              <input
                id="sp"
                type="password"
                value={form.password}
                onChange={(e) => setForm({ ...form, password: e.target.value })}
                autoComplete="current-password"
                disabled={submitting}
              />
              {errors.password ? <span className="field-error">{errors.password}</span> : null}
            </div>
            <button className="btn btn-primary auth-submit" type="submit" disabled={submitting}>
              {submitting ? t("auth.signingIn") || "Signing in..." : t("auth.signInButton")}
            </button>
            <p className="small auth-switch">
              {t("auth.newHere")} <Link to="/create-account">{t("auth.registerLink")}</Link>
            </p>
            <p className="small muted">
              <Link to="/verify-email">{t("auth.verifyEmailLink") || "Verify email token"}</Link>
            </p>
          </form>
        </section>
      </div>
    </div>
  );
}
