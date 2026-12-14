import { useState } from "react";
import { Link, useSearchParams } from "react-router";
import { useApp } from "../../context/AppContext.jsx";
import { useToast } from "../../context/ToastContext.jsx";
import { useI18n } from "../../i18n/index.js";
import { authRepository } from "../../services/repositories/authRepository.js";

export default function VerifyEmail() {
  const [params] = useSearchParams();
  const { user, refreshProfile } = useApp();
  const { push } = useToast();
  const { t } = useI18n();
  const [userId, setUserId] = useState(params.get("userId") || user?.userId || "");
  const [email, setEmail] = useState(params.get("email") || "");
  const deliveryStatus = params.get("deliveryStatus") || "";
  const [token, setToken] = useState(params.get("token") || "");
  const [submitting, setSubmitting] = useState(false);
  const [resending, setResending] = useState(false);
  const [error, setError] = useState("");
  const [verified, setVerified] = useState(false);
  const [resendMessage, setResendMessage] = useState("");

  const submit = async (e) => {
    e.preventDefault();
    setError("");
    if (!userId.trim() || !token.trim()) {
      setError("Both User ID and verification token are required.");
      return;
    }
    setSubmitting(true);
    try {
      await authRepository.verifyEmail({ userId: userId.trim(), token: token.trim() });
      await refreshProfile().catch(() => null);
      setVerified(true);
      push("Email verified");
    } catch (err) {
      setError(err?.message || "Email verification failed.");
    } finally {
      setSubmitting(false);
    }
  };

  const resend = async (e) => {
    e.preventDefault();
    setError("");
    setResendMessage("");
    setResending(true);
    try {
      await authRepository.resendVerification(email.trim());
      setResendMessage(t("auth.verificationResent"));
    } catch (err) {
      setError(err?.message || "Could not request a verification email.");
    } finally {
      setResending(false);
    }
  };

  return (
    <div className="wrap" style={{ paddingBottom: 72, maxWidth: 640 }}>
      <p className="kicker" style={{ marginTop: 28 }}>{t("auth.verificationKicker")}</p>
      <h1>{t("auth.verificationTitle")}</h1>
      {verified ? (
        <div className="success-box">{t("auth.verificationComplete")} <Link to="/sign-in">{t("auth.signInButton")}</Link></div>
      ) : (
        <>
          <p>
            {email
              ? t("auth.verificationInstructionsFor", { email })
              : t("auth.verificationInstructions")}
          </p>
          {deliveryStatus && deliveryStatus !== "Sent" ? (
            <div className="warn-banner">
              {t("auth.verificationDeliveryUnavailable", { status: deliveryStatus })}
            </div>
          ) : null}
          <form className="form-card" onSubmit={submit}>
            {error ? <div className="warn-banner">{error}</div> : null}
            <div className="field">
              <label htmlFor="ve-uid">{t("auth.verificationUserId")}</label>
              <input id="ve-uid" value={userId} onChange={(e) => setUserId(e.target.value)} disabled={submitting} />
            </div>
            <div className="field">
              <label htmlFor="ve-tok">{t("auth.verificationToken")}</label>
              <textarea id="ve-tok" value={token} onChange={(e) => setToken(e.target.value)} disabled={submitting} />
            </div>
            <button type="submit" className="btn btn-primary" disabled={submitting}>
              {submitting ? t("auth.verifyingEmail") : t("auth.verifyEmail")}
            </button>
          </form>
          <form className="form-card" onSubmit={resend}>
            <div className="field">
              <label htmlFor="ve-email">{t("auth.fieldEmail")}</label>
              <input
                id="ve-email"
                type="email"
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                autoComplete="email"
                required
                disabled={resending}
              />
            </div>
            {resendMessage ? <div className="success-box">{resendMessage}</div> : null}
            <button type="submit" className="btn btn-secondary" disabled={resending}>
              {resending ? t("auth.resendingVerification") : t("auth.resendVerification")}
            </button>
          </form>
        </>
      )}
    </div>
  );
}
