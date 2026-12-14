import { Link } from "react-router";
import { useI18n } from "../../i18n/index.js";

export default function NotFound() {
  const { t } = useI18n();

  return (
    <div className="wrap" style={{ padding: "72px 0" }}>
      <p className="kicker">{t("notFound.kicker")}</p>
      <h1>{t("notFound.title")}</h1>
      <p className="lede">{t("notFound.lede")}</p>
      <div className="cta-row">
        <Link className="btn btn-primary" to="/">
          {t("notFound.backHome")}
        </Link>
        <Link className="btn btn-ghost" to="/destinations">
          {t("notFound.exploreDestinations")}
        </Link>
      </div>
    </div>
  );
}
