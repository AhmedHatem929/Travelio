import { useState } from "react";
import { useToast } from "../../context/ToastContext.jsx";
import { useI18n } from "../../i18n/index.js";

export default function Contact() {
  const { push } = useToast();
  const { t } = useI18n();
  const [form, setForm] = useState({ name: "", email: "", topic: "planning", message: "" });
  const [errors, setErrors] = useState({});
  const [sent, setSent] = useState(false);

  const submit = (e) => {
    e.preventDefault();
    const next = {};
    if (form.name.trim().length < 2) next.name = t("contact.errName");
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(form.email)) next.email = t("contact.errEmail");
    if (form.message.trim().length < 10) next.message = t("contact.errMessage");
    setErrors(next);
    if (Object.keys(next).length) return;
    setSent(true);
    push(t("contact.toastRecorded"));
  };

  return (
    <div className="wrap" style={{ paddingBottom: 72 }}>
      <h1 style={{ marginTop: 28 }}>{t("contact.title")}</h1>
      <p className="lede">{t("contact.lede")}</p>
      {sent ? (
        <div className="success-box">{t("contact.sentBox")}</div>
      ) : (
        <form className="form-card" onSubmit={submit}>
          <div className="field">
            <label htmlFor="cna">{t("contact.fieldName")}</label>
            <input id="cna" value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} />
            {errors.name ? <span className="field-error">{errors.name}</span> : null}
          </div>
          <div className="field">
            <label htmlFor="cem">{t("contact.fieldEmail")}</label>
            <input id="cem" type="email" value={form.email} onChange={(e) => setForm({ ...form, email: e.target.value })} />
            {errors.email ? <span className="field-error">{errors.email}</span> : null}
          </div>
          <div className="field">
            <label htmlFor="cto">{t("contact.fieldTopic")}</label>
            <select id="cto" value={form.topic} onChange={(e) => setForm({ ...form, topic: e.target.value })}>
              <option value="planning">{t("contact.topics.planning")}</option>
              <option value="listing">{t("contact.topics.listing")}</option>
              <option value="guide">{t("contact.topics.guide")}</option>
              <option value="other">{t("contact.topics.other")}</option>
            </select>
          </div>
          <div className="field">
            <label htmlFor="cme">{t("contact.fieldMessage")}</label>
            <textarea id="cme" value={form.message} onChange={(e) => setForm({ ...form, message: e.target.value })} />
            {errors.message ? <span className="field-error">{errors.message}</span> : null}
          </div>
          <button className="btn btn-primary" type="submit">
            {t("common.send")}
          </button>
        </form>
      )}
    </div>
  );
}
