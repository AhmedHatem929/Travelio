import { Link } from "react-router";
import { useApp } from "../context/AppContext.jsx";
import { useI18n } from "../i18n/index.js";

export function Footer() {
  const { t } = useI18n();
  const { hasRole } = useApp();

  if (hasRole("Admin", "Editor", "Moderator", "Provider")) return null;

  return (
    <footer className="footer">
      <div className="pattern-edge" aria-hidden="true" />
      <div className="wrap-wide footer-grid">
        <div>
          <p className="kicker">{t("footer.kicker")}</p>
          <h3 className="serif footer-brand-title">{t("footer.tagline")}</h3>
          <p className="small footer-description">{t("footer.description")}</p>
        </div>
        <div>
          <h3>{t("footer.colDestinations")}</h3>
          <ul>
            <li>
              <Link to="/destinations/cairo-giza">{t("regions.cairoGiza")}</Link>
            </li>
            <li>
              <Link to="/destinations/luxor">{t("regions.luxor")}</Link>
            </li>
            <li>
              <Link to="/destinations/aswan">{t("regions.aswan")}</Link>
            </li>
            <li>
              <Link to="/attractions">{t("footer.allAttractions")}</Link>
            </li>
          </ul>
        </div>
        <div>
          <h3>{t("footer.colResources")}</h3>
          <ul>
            <li>
              <Link to="/travel-guide">{t("footer.practicalGuide")}</Link>
            </li>
            <li>
              <Link to="/trust-and-safety">{t("footer.trustAndSafety")}</Link>
            </li>
            <li>
              <Link to="/plan">{t("footer.tripPlanner")}</Link>
            </li>
            <li>
              <a href="https://egymonuments.gov.eg/" target="_blank" rel="noreferrer">
                {t("footer.officialPortal")}
              </a>
            </li>
          </ul>
        </div>
        <div>
          <h3>{t("footer.colPartners")}</h3>
          <ul>
            <li>
              <Link to="/places">{t("footer.selectedListings")}</Link>
            </li>
            <li>
              <Link to="/become-a-provider">{t("footer.becomeProvider")}</Link>
            </li>
            <li>
              <Link to="/guide-portal">{t("footer.guidePortal")}</Link>
            </li>
            <li>
              <Link to="/contact">{t("footer.contact")}</Link>
            </li>
            <li>
              <Link to="/about">{t("footer.about")}</Link>
            </li>
          </ul>
        </div>
      </div>
      <div className="wrap-wide footer-bottom">
        <span>{t("footer.copyright", { year: new Date().getFullYear() })}</span>
        <span>{t("footer.disclaimer")}</span>
      </div>
    </footer>
  );
}
