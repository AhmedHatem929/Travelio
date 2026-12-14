import { Link } from "react-router";
import { useI18n } from "../../i18n/index.js";

const providerTypes = [
  { value: "TourGuide", titleKey: "tourGuideTitle", descriptionKey: "tourGuideDescription" },
  { value: "SouvenirShopOwner", titleKey: "shopTitle", descriptionKey: "shopDescription" },
  { value: "ActivityProvider", titleKey: "activityTitle", descriptionKey: "activityDescription" },
];

export default function ProviderLanding() {
  const { t } = useI18n();

  return (
    <div className="wrap" style={{ paddingBottom: 72 }}>
      <section className="hero" style={{ paddingTop: 48 }}>
        <p className="kicker">{t("providerLanding.kicker")}</p>
        <h1>{t("providerLanding.title")}</h1>
        <p className="lede">{t("providerLanding.lede")}</p>
        <p>{t("providerLanding.registrationNote")}</p>
        <div className="cta-row">
          <Link className="btn btn-primary" to="/guide-application">
            {t("providerLanding.startApplication")}
          </Link>
          <Link className="btn btn-ghost" to="/create-account">
            {t("providerLanding.createAccount")}
          </Link>
        </div>
      </section>

      <section aria-labelledby="provider-types-title" style={{ marginTop: 36 }}>
        <h2 id="provider-types-title">{t("providerLanding.typesTitle")}</h2>
        <div className="card-grid">
          {providerTypes.map((providerType) => (
            <article className="card" key={providerType.value}>
              <h3>{t(`providerLanding.${providerType.titleKey}`)}</h3>
              <p>{t(`providerLanding.${providerType.descriptionKey}`)}</p>
              <Link
                className="btn btn-ghost"
                to={`/guide-application?type=${providerType.value}`}
              >
                {t("providerLanding.applyForType")}
              </Link>
            </article>
          ))}
        </div>
      </section>

      <section className="success-box" style={{ marginTop: 32 }}>
        <h2>{t("providerLanding.reviewTitle")}</h2>
        <p>{t("providerLanding.reviewDescription")}</p>
      </section>
    </div>
  );
}
