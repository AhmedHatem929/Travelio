import { useEffect, useState } from "react";
import { Link, useNavigate } from "react-router";
import { LogOut, Mail, ShieldCheck, Trash2, UserRound } from "lucide-react";
import { Badge } from "../../components/ui.jsx";
import { useApp } from "../../context/AppContext.jsx";
import { useToast } from "../../context/ToastContext.jsx";
import { useI18n } from "../../i18n/index.js";

export default function Settings() {
  const { user, refreshProfile, updateProfile, deleteAccount, logout } = useApp();
  const { push } = useToast();
  const { t } = useI18n();
  const navigate = useNavigate();

  const [fullName, setFullName] = useState(user?.fullName || "");
  const [preferredLanguage, setPreferredLanguage] = useState(user?.preferredLanguage || "en");
  const [consentAccepted, setConsentAccepted] = useState(user?.consentAccepted ?? true);
  const [saving, setSaving] = useState(false);
  const [deleting, setDeleting] = useState(false);
  const [confirmDelete, setConfirmDelete] = useState(false);
  const [error, setError] = useState("");

  useEffect(() => {
    refreshProfile().then((fresh) => {
      if (fresh) {
        setFullName(fresh.fullName || "");
        setPreferredLanguage(fresh.preferredLanguage || "en");
        setConsentAccepted(fresh.consentAccepted ?? true);
      }
    }).catch(() => {});
  }, [refreshProfile]);

  if (!user) return null;

  const save = async (event) => {
    event.preventDefault();
    setError("");
    if (fullName.trim().length < 2) {
      setError(t("auth.errName"));
      return;
    }
    setSaving(true);
    try {
      await updateProfile({
        fullName: fullName.trim(),
        preferredLanguage,
        consentAccepted,
      });
      push(t("settings.updated"));
    } catch (err) {
      setError(err?.message || "Could not update profile.");
    } finally {
      setSaving(false);
    }
  };

  const handleDelete = async () => {
    setDeleting(true);
    setError("");
    try {
      await deleteAccount();
      push(t("settings.accountDeleted") || "Account deleted");
      navigate("/", { replace: true });
    } catch (err) {
      setError(err?.message || "Could not delete account.");
      setDeleting(false);
    }
  };

  return (
    <div className="settings-page">
      <div className="settings-shell">
        <header className="settings-header">
          <p className="kicker">{t("settings.kicker")}</p>
          <h1>{t("settings.title")}</h1>
          <p className="lede">{t("settings.subtitle")}</p>
        </header>

        <div className="settings-grid">
          <aside className="settings-profile">
            <div className="settings-avatar" aria-hidden="true">
              {fullName.trim() ? fullName.trim().charAt(0).toUpperCase() : <UserRound size={28} />}
            </div>
            <h2>{fullName || t("settings.accountName")}</h2>
            <p>{user.email}</p>
            <div className="chip-row" style={{ justifyContent: "center", marginTop: 8 }}>
              {(user.roles?.length ? user.roles : [user.role]).map((r) => (
                <span key={r} className="settings-role">
                  <ShieldCheck size={15} />
                  {t(`settings.roles.${r.toLowerCase()}`) || r}
                </span>
              ))}
            </div>
            <div style={{ marginTop: 12 }}>
              {user.emailConfirmed ? (
                <Badge tone="ok">{t("settings.emailVerified") || "Email verified"}</Badge>
              ) : (
                <Link to="/verify-email" className="small">
                  {t("settings.verifyEmailPrompt") || "Email unverified — verify token"}
                </Link>
              )}
            </div>
          </aside>

          <form className="settings-card" onSubmit={save}>
            <div className="settings-card-heading">
              <div>
                <p className="kicker">{t("settings.profileKicker")}</p>
                <h2>{t("settings.profileTitle")}</h2>
              </div>
              <span className="settings-status">{t("settings.active")}</span>
            </div>

            {error ? <div className="warn-banner">{error}</div> : null}

            <div className="settings-fields">
              <div className="field">
                <label htmlFor="settings-name">{t("settings.fieldName")}</label>
                <div className="settings-input">
                  <UserRound size={18} />
                  <input
                    id="settings-name"
                    value={fullName}
                    onChange={(event) => setFullName(event.target.value)}
                    autoComplete="name"
                    disabled={saving || deleting}
                  />
                </div>
              </div>
              <div className="field">
                <label htmlFor="settings-email">{t("settings.fieldEmail")}</label>
                <div className="settings-input">
                  <Mail size={18} />
                  <input id="settings-email" type="email" value={user.email} readOnly disabled />
                </div>
              </div>
              <div className="field">
                <label htmlFor="settings-lang">{t("auth.fieldLanguage") || "Preferred language"}</label>
                <select
                  id="settings-lang"
                  value={preferredLanguage}
                  onChange={(e) => setPreferredLanguage(e.target.value)}
                  disabled={saving || deleting}
                >
                  <option value="en">English (en)</option>
                  <option value="ar">العربية (ar)</option>
                </select>
              </div>
            </div>

            <div className="settings-actions">
              <button className="btn btn-primary" type="submit" disabled={saving || deleting}>
                {saving ? t("common.saving") || "Saving..." : t("settings.save")}
              </button>
              <button
                className="btn btn-ghost settings-signout"
                type="button"
                disabled={saving || deleting}
                onClick={async () => {
                  try {
                    await logout();
                    navigate("/");
                  } catch (err) {
                    setError(err?.message || "Could not complete sign out. Please try again.");
                  }
                }}
              >
                <LogOut size={17} />
                {t("settings.signOut")}
              </button>
            </div>

            <div style={{ marginTop: 24, paddingTop: 18, borderTop: "1px solid var(--line)" }}>
              {!confirmDelete ? (
                <button
                  type="button"
                  className="btn btn-ghost"
                  onClick={() => setConfirmDelete(true)}
                  disabled={saving || deleting}
                >
                  <Trash2 size={16} /> {t("settings.deleteAccount") || "Delete account"}
                </button>
              ) : (
                <div className="warn-banner">
                  <p>{t("settings.deleteConfirmText") || "Soft-delete your account and sign out?"}</p>
                  <div className="cta-row">
                    <button type="button" className="btn btn-clay" onClick={handleDelete} disabled={deleting}>
                      {deleting ? "Deleting..." : t("settings.confirmDelete") || "Confirm delete"}
                    </button>
                    <button
                      type="button"
                      className="btn btn-ghost"
                      onClick={() => setConfirmDelete(false)}
                      disabled={deleting}
                    >
                      {t("common.close")}
                    </button>
                  </div>
                </div>
              )}
            </div>
          </form>
        </div>
      </div>
    </div>
  );
}
