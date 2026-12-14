import { X } from "lucide-react";
import { useEffect, useState } from "react";
import { createPortal } from "react-dom";
import { Link } from "react-router";
import { useToast } from "../context/ToastContext.jsx";
import { useI18n } from "../i18n/index.js";
import { normalizeVerificationKey } from "../utils/format.js";

export function BrandMark({ className = "" }) {
  return (
    <svg className={className} viewBox="0 0 32 32" aria-hidden="true">
      <rect width="32" height="32" rx="6" fill="#142B49" />
      <path d="M5 23c4-7 9-7 14 0 4-6 7-7 8-7" stroke="#EDF2F7" strokeWidth="1.8" fill="none" />
      <circle cx="23" cy="11" r="2.1" fill="#A9BDD3" />
    </svg>
  );
}

export function SafeImage({ src, alt, className = "", fallbackLabel }) {
  const [failed, setFailed] = useState(false);

  if (!src || failed) {
    return (
      <div className={`img-fallback ${className}`.trim()} role="img" aria-label={alt || fallbackLabel || "Travelio"}>
        <span>{fallbackLabel || alt || "Travelio · Egypt"}</span>
      </div>
    );
  }

  return <img className={className} src={src} alt={alt} loading="lazy" onError={() => setFailed(true)} />;
}

export function Badge({ children, tone = "default" }) {
  const cls = {
    default: "badge",
    ok: "badge badge-ok",
    warn: "badge badge-warn",
    muted: "badge badge-muted",
    clay: "badge badge-clay",
  }[tone];
  return <span className={cls}>{children}</span>;
}

export function VerifyBadge({ status }) {
  const { t } = useI18n();
  const key = normalizeVerificationKey(status);
  if (key === "verified") return <Badge tone="ok">{t("status.verified")}</Badge>;
  if (key === "pending") return <Badge tone="warn">{t("status.pending")}</Badge>;
  if (key === "suspended") return <Badge tone="clay">{t("status.suspended")}</Badge>;
  return <Badge tone="muted">{t("status.unverified")}</Badge>;
}

export function LoadingState({ message }) {
  const { t } = useI18n();
  return (
    <div className="empty" role="status" aria-live="polite">
      <p className="muted">{message || t("common.loading")}</p>
    </div>
  );
}

export function ErrorBanner({ error, onRetry }) {
  const { t } = useI18n();
  if (!error) return null;
  const text = typeof error === "string" ? error : error.message || "Unexpected error.";
  return (
    <div className="warn-banner" role="alert">
      <p>{text}</p>
      {onRetry ? (
        <button type="button" className="btn btn-ghost" onClick={onRetry}>
          {t("common.retry") || "Retry"}
        </button>
      ) : null}
    </div>
  );
}

export function PaginationBar({ page, totalPages, onPageChange }) {
  const { t } = useI18n();
  if (!totalPages || totalPages <= 1) return null;
  return (
    <div className="cta-row" style={{ marginTop: 28, justifyContent: "center" }}>
      <button
        type="button"
        className="btn btn-ghost"
        disabled={page <= 1}
        onClick={() => onPageChange(page - 1)}
      >
        {t("common.back")}
      </button>
      <span className="small muted" style={{ alignSelf: "center" }}>
        {page} / {totalPages}
      </span>
      <button
        type="button"
        className="btn btn-ghost"
        disabled={page >= totalPages}
        onClick={() => onPageChange(page + 1)}
      >
        {t("common.next")}
      </button>
    </div>
  );
}

export function EstimateNote({ children }) {
  return (
    <p className="estimate">
      <span aria-hidden="true">※</span>
      <span>{children}</span>
    </p>
  );
}

export function EnglishContentNotice() {
  const { isRtl, t } = useI18n();
  if (!isRtl) return null;
  return (
    <p className="lang-note" dir="rtl">
      {t("common.englishContentNote")}
    </p>
  );
}

export function SourceLine({ source, lastReviewed }) {
  const { t } = useI18n();
  if (!source) return null;
  return (
    <p className="source-line">
      {t("common.source")}:{" "}
      {source.url ? (
        <a href={source.url} target="_blank" rel="noreferrer" dir="ltr">
          {source.label}
        </a>
      ) : (
        source.label
      )}
      {lastReviewed ? ` · ${t("common.lastReviewed", { date: lastReviewed })}` : null}
    </p>
  );
}

export function EmptyState({ title, text, action }) {
  return (
    <div className="empty">
      <h3>{title}</h3>
      <p className="muted">{text}</p>
      {action}
    </div>
  );
}

export function Breadcrumbs({ items }) {
  return (
    <nav className="crumbs wrap" aria-label="Breadcrumb">
      {items.map((item, i) => (
        <span key={item.href || item.label}>
          {i > 0 ? " / " : null}
          {item.href ? <Link to={item.href}>{item.label}</Link> : <span>{item.label}</span>}
        </span>
      ))}
    </nav>
  );
}

export function Modal({ title, onClose, children, labelledBy = "dialog-title" }) {
  const { t } = useI18n();

  useEffect(() => {
    const onKey = (e) => {
      if (e.key === "Escape") onClose();
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [onClose]);

  return createPortal(
    <div className="dialog-backdrop" onClick={onClose} role="presentation">
      <div
        className="dialog"
        role="dialog"
        aria-modal="true"
        aria-labelledby={labelledBy}
        onClick={(e) => e.stopPropagation()}
      >
        <div className="dialog-head">
          <h2 id={labelledBy}>{title}</h2>
          <button type="button" className="icon-btn" onClick={onClose} aria-label={t("common.close")}>
            <X size={18} />
          </button>
        </div>
        {children}
      </div>
    </div>,
    document.body,
  );
}

export function Toasts() {
  const { toasts, dismiss } = useToast();
  return (
    <div className="toast-stack" aria-live="polite">
      {toasts.map((t) => (
        <button
          key={t.id}
          type="button"
          className={`toast ${t.tone === "warn" ? "warn" : ""}`}
          onClick={() => dismiss(t.id)}
        >
          {t.message}
        </button>
      ))}
    </div>
  );
}

export function FavoriteButton({ active, onClick, label }) {
  const { t } = useI18n();
  return (
    <button
      type="button"
      className={active ? "btn btn-clay" : "btn btn-ghost"}
      onClick={onClick}
      aria-pressed={active}
    >
      {active ? t("common.saved") : label || t("common.save")}
    </button>
  );
}

export function Chip({ active, children, onClick }) {
  return (
    <button type="button" className={`chip ${active ? "active" : ""}`} aria-pressed={active} onClick={onClick}>
      {children}
    </button>
  );
}
