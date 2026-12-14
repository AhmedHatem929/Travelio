import { Link } from "react-router";
import { useI18n } from "../../i18n/index.js";

export default function About() {
  const { t } = useI18n();
  const principles = t("about.principles");

  return (
    <div className="wrap reading" style={{ paddingBottom: 72 }}>
      <p className="kicker" style={{ marginTop: 28 }}>
        {t("about.kicker")}
      </p>
      <h1>{t("about.title")}</h1>
      <p className="lede">{t("about.lede")}</p>
      <h2>{t("about.missionTitle")}</h2>
      <p>{t("about.missionBody")}</p>
      <h2>{t("about.principlesTitle")}</h2>
      <ul>
        {principles.map((p) => (
          <li key={p}>{p}</li>
        ))}
      </ul>
      <h2>{t("about.trustTitle")}</h2>
      <p>
        {t("about.trustBodyBefore")} <Link to="/trust-and-safety">{t("about.trustLink")}</Link>.
      </p>
    </div>
  );
}
