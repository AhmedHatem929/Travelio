import { useEffect, useState } from "react";
import { EnglishContentNotice, LoadingState, SourceLine } from "../../components/ui.jsx";
import { useI18n } from "../../i18n/index.js";
import { contentRepository } from "../../services/repositories/index.js";
import { formatDate } from "../../utils/format.js";

export default function TravelGuide() {
  const { language, t } = useI18n();
  const fallbackSections = contentRepository.getTravelGuideSections();
  const [sections, setSections] = useState(fallbackSections);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    let active = true;
    setLoading(true);
    contentRepository
      .fetchTrustGuide(language)
      .then((articles) => {
        if (!active) return;
        if (Array.isArray(articles) && articles.length > 0) {
          setSections(
            articles.map((a) => ({
              id: a.slug || a.id,
              title: a.title,
              body: String(a.body || "")
                .split(/\n+/)
                .filter(Boolean),
              source: a.sourceUrl ? { label: a.category || t("common.source"), url: a.sourceUrl } : null,
              lastReviewed: formatDate(a.lastReviewedAt, language),
            })),
          );
        } else {
          setSections(fallbackSections);
        }
      })
      .catch(() => {
        if (active) setSections(fallbackSections);
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, [fallbackSections, language, t]);

  return (
    <div className="wrap-wide" style={{ paddingBottom: 72 }}>
      <p className="kicker" style={{ marginTop: 28 }}>
        {t("travelGuide.kicker")}
      </p>
      <h1>{t("travelGuide.title")}</h1>
      <p className="lede">{t("travelGuide.lede")}</p>
      <EnglishContentNotice />
      {loading ? <LoadingState /> : null}
      <div className="travel-guide-layout">
        <nav className="toc side-panel" aria-label={t("travelGuide.tocLabel")}>
          <p className="kicker" style={{ margin: "0 0 4px" }}>
            {t("travelGuide.tocLabel")}
          </p>
          {sections.map((s, idx) => (
            <a key={s.id} href={`#${s.id}`}>
              <span className="toc-num">0{idx + 1}</span>
              <span>{s.title}</span>
            </a>
          ))}
        </nav>
        <div className="reading guide-sections">
          {sections.map((s, idx) => (
            <section key={s.id} id={s.id} className="guide-section-card">
              <p className="kicker" style={{ margin: "0 0 6px" }}>
                0{idx + 1}
              </p>
              <h2>{s.title}</h2>
              {s.body.map((p) => (
                <p key={p}>{p}</p>
              ))}
              <SourceLine source={s.source} lastReviewed={s.lastReviewed} />
            </section>
          ))}
        </div>
      </div>
    </div>
  );
}
