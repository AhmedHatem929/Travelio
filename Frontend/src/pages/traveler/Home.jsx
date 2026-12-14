import { useEffect, useState } from "react";
import { Link } from "react-router";
import { ErrorBanner, SafeImage, VerifyBadge } from "../../components/ui.jsx";
import { useI18n } from "../../i18n/index.js";
import { catalogRepository, guidesRepository } from "../../services/repositories/index.js";
import { resolveCatalogImage } from "../../services/repositories/catalogRepository.js";
import { regionLabel } from "../../utils/format.js";

export default function Home() {
  const { language, t } = useI18n();
  const images = catalogRepository.getImages();
  const [regions, setRegions] = useState([]);
  const [guides, setGuides] = useState([]);
  const [error, setError] = useState(null);

  useEffect(() => {
    let active = true;
    Promise.all([
      catalogRepository.fetchRegions(),
      guidesRepository.fetchGuides({ pageSize: 4 }),
    ])
      .then(([regionsData, guidesData]) => {
        if (!active) return;
        setRegions(Array.isArray(regionsData) ? regionsData : []);
        setGuides(guidesData?.items || []);
        setError(null);
      })
      .catch((err) => {
        if (active) setError(err);
      });
    return () => {
      active = false;
    };
  }, []);

  const cairo = regions.find((r) => r.code === "cairo-giza");
  const luxor = regions.find((r) => r.code === "luxor");
  const aswan = regions.find((r) => r.code === "aswan");
  const featuredGuide = guides[0] || null;
  const howSteps = t("home.howSteps");
  const ledgerRows = t("home.ledgerSampleRows");

  return (
    <>
      <section className="home-hero">
        <div className="home-hero-media">
          <SafeImage
            className="hero-photo"
            src={images.gizaPlateau}
            alt="The Giza pyramids rising above the desert at first light"
            fallbackLabel={t("regions.cairoGiza")}
          />
          <p className="home-hero-caption">{t("home.heroCaption")}</p>
        </div>
        <div className="home-hero-copy">
          <h1>{t("home.heroTitle")}</h1>
          <p className="lede">{t("home.heroLede")}</p>
          <div className="cta-row">
            <Link className="btn btn-primary" to="/plan">
              {t("home.heroPrimary")}
            </Link>
            <Link className="btn btn-ghost" to="/destinations">
              {t("home.heroSecondary")}
            </Link>
          </div>
          <p className="small muted" style={{ marginTop: 28 }}>
            {t("home.heroFootnote")}
          </p>
        </div>
      </section>

      <section className="section">
        <div className="wrap-wide">
          <ErrorBanner error={error} />
          <div className="section-head">
            <div>
              <p className="kicker">{t("home.regionsKicker")}</p>
              <h2>{t("home.regionsTitle")}</h2>
            </div>
            <Link to="/destinations">{t("home.regionsLink")}</Link>
          </div>
          <div className="feature-dest">
            <Link to="/destinations/cairo-giza" className="feature-main">
              <SafeImage
                src={resolveCatalogImage("cairo-giza")}
                alt="Cairo and the Giza escarpment in warm light"
                fallbackLabel={t("regions.cairoGiza")}
              />
              <div className="feature-caption">
                <p className="kicker">01</p>
                <h2>{language === "ar" ? cairo?.nameAr || t("regions.cairoGiza") : cairo?.nameEn || t("regions.cairoGiza")}</h2>
                <p>{cairo?.descriptionEn || regionLabel("cairo-giza", language)}</p>
              </div>
            </Link>
            <div className="stack">
              <Link to="/destinations/luxor" className="stack-card">
                <SafeImage
                  src={resolveCatalogImage("luxor")}
                  alt="Stone colonnades at a Luxor temple"
                  fallbackLabel={t("regions.luxor")}
                />
                <div className="copy">
                  <p className="kicker">02</p>
                  <h3>{language === "ar" ? luxor?.nameAr || t("regions.luxor") : luxor?.nameEn || t("regions.luxor")}</h3>
                  <p>{luxor?.descriptionEn || regionLabel("luxor", language)}</p>
                </div>
              </Link>
              <Link to="/destinations/aswan" className="stack-card">
                <SafeImage
                  src={resolveCatalogImage("aswan")}
                  alt="Wooden boats on the Nile at Aswan"
                  fallbackLabel={t("regions.aswan")}
                />
                <div className="copy">
                  <p className="kicker">03</p>
                  <h3>{language === "ar" ? aswan?.nameAr || t("regions.aswan") : aswan?.nameEn || t("regions.aswan")}</h3>
                  <p>{aswan?.descriptionEn || regionLabel("aswan", language)}</p>
                </div>
              </Link>
            </div>
          </div>
        </div>
      </section>

      <section className="section" style={{ paddingTop: 0 }}>
        <div className="wrap">
          <p className="kicker">{t("home.howKicker")}</p>
          <h2>{t("home.howTitle")}</h2>
          <div className="how-grid">
            {howSteps.map((step, i) => (
              <div className="how-step" key={step.title}>
                <div className="how-num">0{i + 1}</div>
                <div className="how-body">
                  <h3>{step.title}</h3>
                  <p className="muted">{step.body}</p>
                </div>
              </div>
            ))}
          </div>
        </div>
      </section>

      <section className="section" style={{ background: "color-mix(in srgb, var(--sand) 35%, var(--ivory))" }}>
        <div className="wrap ledger">
          <div>
            <p className="kicker">{t("home.ledgerKicker")}</p>
            <h2>{t("home.ledgerTitle")}</h2>
            <p className="lede">{t("home.ledgerLede")}</p>
            <Link className="btn btn-primary" to="/plan" style={{ marginTop: 18 }}>
              {t("home.ledgerCta")}
            </Link>
          </div>
          <div className="ledger-table">
            <p className="kicker">{t("home.ledgerSampleKicker")}</p>
            <h3>{t("home.ledgerSampleTitle")}</h3>
            {ledgerRows.map(([k, v]) => (
              <div className="ledger-row" key={k}>
                <span>{k}</span>
                <strong>{v}</strong>
              </div>
            ))}
            <p className="small muted" style={{ marginTop: 12 }}>
              {t("home.ledgerSampleNote")}
            </p>
          </div>
        </div>
      </section>

      <section className="section">
        <div className="wrap-wide guide-feature">
          <SafeImage
            src={null}
            alt={featuredGuide ? `Guide ${featuredGuide.displayName}` : t("guides.title")}
            fallbackLabel={featuredGuide?.displayName || t("guides.title")}
          />
          <div>
            <p className="kicker">{t("home.guideKicker")}</p>
            <h2>{featuredGuide?.displayName || t("guides.title")}</h2>
            <p className="lede">{featuredGuide?.bio || t("guides.lede")}</p>
            <div className="cta-row">
              {featuredGuide ? (
                <Link className="btn btn-primary" to={`/guides/${featuredGuide.id}`}>
                  {t("home.guideProfile")}
                </Link>
              ) : null}
              <Link className="btn btn-ghost" to="/guides">
                {t("home.guideBrowse")}
              </Link>
            </div>
            {guides.length > 1 ? (
              <div className="guide-list" style={{ marginTop: 28 }}>
                {guides.slice(1, 4).map((g) => (
                  <Link key={g.id} to={`/guides/${g.id}`}>
                    <span>
                      <strong>{g.displayName}</strong>
                      <div className="small muted">
                        {regionLabel(g.serviceRegionCode, language)} · {g.languages?.join(", ")}
                      </div>
                    </span>
                    <VerifyBadge status={g.verificationStatus} />
                  </Link>
                ))}
              </div>
            ) : null}
          </div>
        </div>
      </section>

      <section className="section" style={{ paddingTop: 0 }}>
        <div className="wrap tips-split">
          <div>
            <p className="kicker">{t("home.tipsKicker")}</p>
            <h2>{t("home.tipsTitle")}</h2>
            <p>{t("home.tipsLede")}</p>
            <p>
              <Link to="/travel-guide">{t("home.tipsCta")}</Link>
              {" · "}
              <Link to="/trust-and-safety">{t("footer.trustAndSafety")}</Link>
            </p>
          </div>
          <blockquote className="pullquote">
            {language === "ar"
              ? "«قول إن السعر غير معروف أكثر صدقًا من رقم مرتب لا نستطيع تأكيده.»"
              : "“Unknown is more honest than a tidy number we cannot stand behind.”"}
          </blockquote>
        </div>
      </section>

      <section className="home-cta">
        <div className="wrap">
          <p className="kicker">{t("home.ctaKicker")}</p>
          <h2>{t("home.ctaTitle")}</h2>
          <p className="home-cta-copy">
            {language === "ar"
              ? "لا يتطلب التخطيط إنشاء حساب، ويمكنك حفظ المسودات أو مشاركتها عبر رابط."
              : "No account required to generate an itinerary. Sign in to save trips permanently across devices."}
          </p>
          <div className="cta-row">
            <Link className="btn btn-primary" to="/plan">
              {t("home.ctaButton")}
            </Link>
            <Link className="btn home-cta-secondary" to="/trust-and-safety">
              {t("home.ctaSecondary")}
            </Link>
          </div>
        </div>
      </section>
    </>
  );
}
