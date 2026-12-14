import { ChevronDown, Globe, LayoutDashboard, LogOut, Menu, Search, Settings, User, X } from "lucide-react";
import { useEffect, useMemo, useState } from "react";
import { Link, NavLink, useNavigate } from "react-router";
import { useApp } from "../context/AppContext.jsx";
import { useToast } from "../context/ToastContext.jsx";
import { useI18n } from "../i18n/index.js";
import { catalogRepository, guidesRepository } from "../services/repositories/index.js";
import { BrandMark, Modal } from "./ui.jsx";

export function Header() {
  const { user, logout, hasRole } = useApp();
  const { push } = useToast();
  const { language, setLanguage, t } = useI18n();
  const [open, setOpen] = useState(false);
  const [searchOpen, setSearchOpen] = useState(false);
  const [q, setQ] = useState("");
  const [hits, setHits] = useState([]);
  const [searching, setSearching] = useState(false);
  const [accountOpen, setAccountOpen] = useState(false);
  const navigate = useNavigate();

  const signOut = async () => {
    try {
      await logout();
      navigate("/");
    } catch {
      push("Could not complete sign out. Please try again.");
    }
  };

  const isStaff = hasRole("Admin", "Editor", "Moderator");
  const isProvider = hasRole("Provider") && !isStaff;
  const isTravelerOnly = !user || (!isStaff && !isProvider);

  const links = useMemo(() => {
    if (isStaff) {
      return [
        { to: "/admin", label: t("nav.adminDashboard") },
        { to: "/become-a-provider", label: t("nav.becomeProvider") },
        { to: "/settings", label: t("nav.settings") },
      ];
    }
    if (isProvider) {
      return [
        { to: "/guide-portal", label: t("nav.providerDashboard") },
        { to: "/become-a-provider", label: t("nav.becomeProvider") },
        { to: "/settings", label: t("nav.settings") },
      ];
    }
    return [
      { to: "/", label: t("common.home") },
      { to: "/destinations", label: t("nav.destinations") },
      { to: "/attractions", label: t("nav.attractions") },
      { to: "/guides", label: t("nav.guides") },
      { to: "/places", label: t("nav.places") },
      { to: "/plan", label: t("nav.planTrip") },
      { to: "/travel-guide", label: t("nav.travelGuide") },
      { to: "/become-a-provider", label: t("nav.becomeProvider") },
    ];
  }, [isProvider, isStaff, t]);

  const brandTarget = isStaff ? "/admin" : isProvider ? "/guide-portal" : "/";

  useEffect(() => {
    const query = q.trim();
    if (!searchOpen || query.length < 2) {
      setHits([]);
      return;
    }

    let cancelled = false;
    setSearching(true);
    const timer = window.setTimeout(async () => {
      try {
        const [attractionsRes, guidesRes] = await Promise.all([
          catalogRepository.fetchAttractions({ search: query, locale: language, pageSize: 5 }),
          guidesRepository.fetchGuides({ search: query, pageSize: 5 }),
        ]);
        if (cancelled) return;
        const attHits = (attractionsRes?.items || []).map((a) => ({
          to: `/attractions/${a.slug}`,
          label: a.name,
          kind: t("nav.kindAttraction"),
        }));
        const guideHits = (guidesRes?.items || []).map((g) => ({
          to: `/guides/${g.id}`,
          label: g.displayName,
          kind: t("nav.kindGuide"),
        }));
        setHits([...attHits, ...guideHits].slice(0, 8));
      } catch {
        if (!cancelled) setHits([]);
      } finally {
        if (!cancelled) setSearching(false);
      }
    }, 250);

    return () => {
      cancelled = true;
      window.clearTimeout(timer);
    };
  }, [language, q, searchOpen, t]);

  const toggleLang = () => setLanguage(language === "en" ? "ar" : "en");

  return (
    <header className="header">
      <div className="header-inner">
        <Link to={brandTarget} className="brand" onClick={() => setOpen(false)}>
          <BrandMark className="brand-mark" />
          {t("common.brand")}
        </Link>

        <nav className="nav-main" aria-label="Primary">
          {links.map((l) => (
            <NavLink key={l.to} to={l.to}>
              {l.label}
            </NavLink>
          ))}
        </nav>

        <div className="header-actions">
          {isTravelerOnly ? (
            <button type="button" className="icon-btn" aria-label={t("common.search")} onClick={() => setSearchOpen(true)}>
              <Search size={18} />
            </button>
          ) : null}
          <button
            type="button"
            className="icon-btn hide-sm"
            aria-label={t("nav.toggleLanguage")}
            onClick={toggleLang}
          >
            <Globe size={18} />
            <span className="small">{language === "en" ? "EN" : "ع"}</span>
          </button>
          {user ? (
            <div className="account-menu">
              <button
                type="button"
                className="icon-btn account-trigger hide-sm"
                aria-expanded={accountOpen}
                aria-label={t("nav.account")}
                onClick={() => setAccountOpen((value) => !value)}
              >
                <User size={18} />
                <ChevronDown size={14} />
              </button>
              {accountOpen ? (
                <div className="account-dropdown">
                  <div className="account-summary">
                    <strong>{user.fullName}</strong>
                    <span className="small muted">{user.email}</span>
                  </div>
                  {isStaff ? (
                    <Link to="/admin" onClick={() => setAccountOpen(false)}>
                      <LayoutDashboard size={16} /> {t("nav.adminDashboard")}
                    </Link>
                  ) : isProvider ? (
                    <Link to="/guide-portal" onClick={() => setAccountOpen(false)}>
                      <LayoutDashboard size={16} /> {t("nav.providerDashboard")}
                    </Link>
                  ) : (
                    <>
                      <Link to="/saved-trips" onClick={() => setAccountOpen(false)}>
                        <LayoutDashboard size={16} /> {t("nav.savedTrips")}
                      </Link>
                      <Link to="/favorites" onClick={() => setAccountOpen(false)}>
                        <LayoutDashboard size={16} /> {t("nav.favorites")}
                      </Link>
                    </>
                  )}
                  {!isStaff && !isProvider ? (
                    <Link to="/guide-portal" onClick={() => setAccountOpen(false)}>
                      <LayoutDashboard size={16} /> {t("nav.providerApplication")}
                    </Link>
                  ) : null}
                  <Link to="/become-a-provider" onClick={() => setAccountOpen(false)}>
                    {t("nav.becomeProvider")}
                  </Link>
                  <Link to="/settings" onClick={() => setAccountOpen(false)}>
                    <Settings size={16} /> {t("nav.settings")}
                  </Link>
                  <button
                    type="button"
                    onClick={() => {
                      void signOut();
                      setAccountOpen(false);
                    }}
                  >
                    <LogOut size={16} /> {t("nav.signOut")}
                  </button>
                </div>
              ) : null}
            </div>
          ) : (
            <Link className="icon-btn hide-sm" to="/sign-in" aria-label={t("nav.signIn")}>
              <User size={18} />
            </Link>
          )}
          {isTravelerOnly ? (
            <Link className="btn btn-primary hide-sm" to="/plan">
              {t("nav.planCta")}
            </Link>
          ) : null}
          <button
            type="button"
            className="icon-btn menu-toggle"
            aria-expanded={open}
            aria-label={open ? t("nav.closeMenu") : t("nav.openMenu")}
            onClick={() => setOpen((v) => !v)}
          >
            {open ? <X size={18} /> : <Menu size={18} />}
          </button>
        </div>
      </div>

      <nav className={`mobile-nav ${open ? "open" : ""}`} aria-label="Mobile">
        {links.map((l) => (
          <NavLink key={l.to} to={l.to} onClick={() => setOpen(false)}>
            {l.label}
          </NavLink>
        ))}
        {user && isTravelerOnly ? (
          <>
            <NavLink to="/guide-portal" onClick={() => setOpen(false)}>
              {t("nav.providerApplication")}
            </NavLink>
            <NavLink to="/favorites" onClick={() => setOpen(false)}>
              {t("nav.favorites")}
            </NavLink>
            <NavLink to="/saved-trips" onClick={() => setOpen(false)}>
              {t("nav.savedTrips")}
            </NavLink>
          </>
        ) : null}
        {!user ? (
          <NavLink to="/sign-in" onClick={() => setOpen(false)}>
            {t("nav.signIn")}
          </NavLink>
        ) : (
          <>
            <NavLink to="/settings" onClick={() => setOpen(false)}>
              {t("nav.settings")}
            </NavLink>
            <button
              type="button"
              className="btn btn-ghost"
              onClick={() => {
                void signOut();
                setOpen(false);
              }}
            >
              {t("nav.signOut")}
            </button>
          </>
        )}
        <button type="button" className="btn btn-ghost" onClick={toggleLang}>
          {t("nav.languageSwitchLabel")}
        </button>
      </nav>

      {searchOpen ? (
        <Modal title={t("nav.searchTitle")} onClose={() => setSearchOpen(false)}>
          <form
            className="field"
            onSubmit={(e) => {
              e.preventDefault();
              setSearchOpen(false);
              navigate(`/attractions?q=${encodeURIComponent(q)}`);
            }}
          >
            <label htmlFor="global-search">{t("nav.searchLabel")}</label>
            <input
              id="global-search"
              value={q}
              onChange={(e) => setQ(e.target.value)}
              autoFocus
              placeholder={t("nav.searchPlaceholder")}
            />
          </form>
          <div className="search-hits">
            {searching ? <p className="muted small">{t("common.loading")}</p> : null}
            {!searching && q.trim().length >= 2 && hits.length === 0 ? (
              <p className="muted">{t("nav.searchEmpty")}</p>
            ) : null}
            {hits.map((h) => (
              <Link key={h.to} to={h.to} onClick={() => setSearchOpen(false)}>
                <strong>{h.label}</strong>
                <div className="small muted">{h.kind}</div>
              </Link>
            ))}
          </div>
        </Modal>
      ) : null}
    </header>
  );
}
