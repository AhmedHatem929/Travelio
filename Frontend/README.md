# Travelio Frontend

React + Vite frontend for TRAVELIO, connected to the ASP.NET Core API for catalog, guide, content, authentication, and itinerary workflows across **Cairo & Giza**, **Luxor**, and **Aswan**. User preferences and planner drafts are stored locally; authenticated saved trips are managed by the API.

Travelio does **not** sell official attraction tickets or process traveler bookings. Provider subscriptions use a development-only server-side payment simulator; real payment processing is not configured.

## Setup & Run

```bash
npm install
npm run dev
```

Open the local URL printed by Vite (usually `http://localhost:5173`).

Set `VITE_API_BASE_URL` to the backend origin (for local development, `http://localhost:5000`) and `VITE_DATA_MODE=api` in `.env.local`. Start the API and its configured SQL Server database before using API-backed pages. The API's development startup can run migrations and seed demo records; do not enable that behavior against a database whose records must be preserved.

New accounts require confirmed email before login. Development and Playwright retain bearer-token authentication; if development email delivery is disabled, newly registered users cannot sign in until confirmation is delivered. Use a configured development SMTP sink or seeded confirmed account rather than bypassing confirmation.

```bash
npm run build
npm run preview
```

## End-to-end tests

Run:

```bash
npm run test:e2e
```

Playwright starts a dedicated Vite server and a test API host backed by disposable in-memory SQLite. It does not connect to `TravelioDb`; the database and test evidence directory are discarded when the host exits. The test account and itinerary are also deleted through the API during cleanup. External image/font failures are recorded separately in the Playwright report. The regular development servers are not reused.

## Project Structure

```text
src/
  config/
    appConfig.js           # Safe VITE_* runtime configuration (API base URL, data mode)
  components/
    Footer.jsx
    Header.jsx
    Layout.jsx
    ui.jsx                 # Reusable UI primitives (SafeImage, Modal, Toasts, Badges, etc.)
  context/
    AppContext.jsx         # Centralized app state synced via storageService
    ToastContext.jsx
  data/
    schemas/
      models.js            # JSDoc entity contracts for destinations, attractions, guides, places
    catalog.js             # Sample destinations & attractions
    content.js             # Sample travel guide sections, moderation queues, audit log
    guides.js              # Sample guide profiles & reviews
    places.js              # Sample third-party restaurants, hotels, experiences, souvenirs
  i18n/
    locales/
      en.js                # English UI strings
      ar.js                # Arabic UI strings
    index.js               # Translator & useI18n() hook
  pages/
    admin/                 # Admin moderation & audit demo (Admin.jsx)
    auth/                  # Demo authentication (SignIn.jsx, CreateAccount.jsx)
    general/               # Shared info & 404 (About, Contact, TrustAndSafety, NotFound)
    guides/                # Guide provider portal & application
    traveler/              # Traveler discovery, planner, itinerary, saved lists
  services/
    api/
      apiClient.js         # HTTP client with auth, guest tokens, timeout, and error handling
    repositories/
      catalogRepository.js
      contentRepository.js
      guidesRepository.js
      placesRepository.js
      index.js
    storage/
      storageService.js    # Centralized localStorage wrapper
  styles/
    tokens.css             # Colors, typography, radii, shadows, layout widths
    reset.css              # Base element resets & accessibility focus/skip-link
    layout.css             # App shell, header, nav, breadcrumbs, footer
    components.css         # Buttons, forms, badges, tables, dialogs, toasts, fallbacks
    pages.css              # Home, catalog, detail, planner, saved lists, auth split
    rtl.css                # Arabic RTL typography & print rules
    global.css             # Layer entry point
  utils/
    format.js              # Locale-aware currency (EGP/USD), date, and region formatters
    planner.js             # Client-side itinerary generator & budget calculator
    storage.js             # Legacy re-export of storageService.js
  App.jsx
  main.jsx
```

## API integration

`src/config/appConfig.js` reads safe Vite runtime settings. `src/services/api/apiClient.js` centralizes HTTP requests, token refresh, guest sessions, timeouts, and API errors; repositories in `src/services/repositories/` map backend endpoints to page-level use cases. Keep API secrets on the backend and out of `VITE_*` variables.

## Production hosting and assets

The production build defaults to `VITE_API_BASE_URL=/api/v1` and cookie authentication. The frontend Nginx container proxies `/api/` and health checks to the required `TRAVELIO_API_UPSTREAM` internal API origin. Serve the app and API through one HTTPS origin; the API rejects production startup unless its secure-cookie/email requirements and trusted proxy configuration are present. See the repository [production deployment requirements](../README.md#production-deployment-requirements) for the complete configuration and remaining external dependencies.

Catalog photographs are bundled locally to avoid third-party image redirects. Their authors and licenses are listed in [ASSET_ATTRIBUTION.md](./ASSET_ATTRIBUTION.md). Guide cards use an original generic illustration rather than stock portraits. The Cairo, Manrope, and Cormorant Garamond fonts are still requested from Google Fonts; the CSS includes system-font fallbacks, but deployments that prohibit third-party font requests should self-host appropriately licensed font files. Playwright reports canceled external font requests separately from failed images/fonts.

## Localization (English & Arabic / LTR & RTL)

- Toggle between **EN** and **ع (Arabic)** in the header (or mobile menu).
- Language preference is persisted in `localStorage` under `travelio.prefs`.
- Switching language updates `document.documentElement.lang` (`en` / `ar`) and `dir` (`ltr` / `rtl`), and loads the `Cairo` Arabic typeface alongside `Manrope` and `Cormorant Garamond`.
- All UI chrome, navigation, forms, validation messages, dialogs, empty states, toasts, and date/currency formatting adapt to the active locale.
- Some catalogue descriptions and external source labels remain in English; when viewing in Arabic, an explicit notice is shown rather than silently altering factual source text.

## Data ownership by feature

| Feature | Current behavior |
| --- | --- |
| Destinations, attractions, guides, activities, shops, and trust guide | Read from the live API; provider listings are hidden until application approval and verified active subscription |
| Trip planning and itinerary management | Generated and managed through the API; planner form drafts are stored locally |
| Favorites and preferences | Stored in browser `localStorage` |
| Sign in, account creation, and profile | Managed by API authentication and user endpoints |
| Provider onboarding, encrypted evidence, monthly subscriptions, guide inquiries, provider-owned offerings, and administration | Managed by owner-checked API endpoints; admins review applications and configure prices; production checkout remains unconfigured |

Provider accounts are created through the normal free tourist registration flow, then submit an application from **Guide application**. The application flow collects the provider category, contact and business information, relevant profile details, optional HTTPS image URLs with attribution/rights confirmation, and a PDF/PNG/JPEG verification document. Verification documents are encrypted at rest and downloadable only by Admins. Pending providers cannot publish or appear in public results.

Admins can review and approve/reject/suspend applications and enter monthly plan prices for each provider type. Plans start unpriced and disabled; checkout remains unavailable until an Admin enters a positive price, checks commercial approval, and enables the plan. In Development and Testing, the provider portal offers a server-generated simulated payment confirmation. Production uses an unavailable gateway implementation and returns HTTP 503 until a real payment adapter and verified webhook configuration are supplied. Never treat a browser return URL as payment confirmation.
