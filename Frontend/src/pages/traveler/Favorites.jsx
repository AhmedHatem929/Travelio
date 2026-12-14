import { Link } from "react-router";
import { EmptyState } from "../../components/ui.jsx";
import { useApp } from "../../context/AppContext.jsx";
import { useToast } from "../../context/ToastContext.jsx";
import { useI18n } from "../../i18n/index.js";

function toFavEntry(raw) {
  if (typeof raw === "string") {
    return { key: raw, slug: raw, name: raw, kind: null };
  }
  return {
    key: raw.key || raw.id || raw.slug,
    id: raw.id,
    slug: raw.slug || raw.id || raw.key,
    name: raw.name || raw.slug || raw.id,
    kind: raw.kind || null,
  };
}

export default function Favorites() {
  const { favorites, toggleFavorite } = useApp();
  const { push } = useToast();
  const { t } = useI18n();

  const dests = (favorites.destinations || []).map(toFavEntry);
  const atts = (favorites.attractions || []).map(toFavEntry);
  const gs = (favorites.guides || []).map(toFavEntry);
  const ps = (favorites.places || []).map(toFavEntry);
  const empty = !dests.length && !atts.length && !gs.length && !ps.length;

  const remove = (type, key, label) => {
    toggleFavorite(type, key);
    push(t("favorites.toastRemoved", { label }));
  };

  if (empty) {
    return (
      <div className="wrap" style={{ padding: "48px 0" }}>
        <h1>{t("favorites.title")}</h1>
        <EmptyState
          title={t("favorites.emptyTitle")}
          text={t("favorites.emptyText")}
          action={
            <Link className="btn btn-primary" to="/destinations">
              {t("favorites.emptyAction")}
            </Link>
          }
        />
      </div>
    );
  }

  const Block = ({ title, rows, type, href }) =>
    rows.length ? (
      <section style={{ marginBottom: 36 }}>
        <h2>{title}</h2>
        <div className="saved-list">
          {rows.map((r) => {
            const target = type === "places" && r.kind ? `${href}/${r.kind}/${r.slug}` : `${href}/${r.slug}`;
            return (
              <article key={r.key} className="saved-item">
                <Link to={target}>
                  <strong>{r.name}</strong>
                </Link>
                <button type="button" className="btn btn-ghost" onClick={() => remove(type, r.key, r.name)}>
                  {t("common.remove")}
                </button>
              </article>
            );
          })}
        </div>
      </section>
    ) : null;

  return (
    <div className="wrap" style={{ paddingBottom: 72 }}>
      <h1 style={{ marginTop: 28 }}>{t("favorites.title")}</h1>
      <Block title={t("favorites.destinations")} rows={dests} type="destinations" href="/destinations" />
      <Block title={t("favorites.attractions")} rows={atts} type="attractions" href="/attractions" />
      <Block title={t("favorites.guides")} rows={gs} type="guides" href="/guides" />
      <Block title={t("favorites.places")} rows={ps} type="places" href="/places" />
    </div>
  );
}
