# TRAVELIO Backend API

Backend REST API for **TRAVELIO** — Egypt Tourism Discovery and Budget-Aware Experience Planning Platform, implemented strictly against [Travelio_SRS_Revised_v1.1.docx](Documentation/Travelio_SRS_Revised_v1.1.docx).

## Scope & Boundaries (Revised SRS v1.1)

- **MVP Regions:** Cairo & Giza, Luxor, and Aswan.
- **Included Domains:**
  - Tourist Attractions (Destinations), sourced operating facts, stale-fact tracking, and external official ticket links
  - Provider applications for tour guides, activity providers, and souvenir shops (encrypted verification evidence, admin decisions, and private application data)
  - Provider subscription plans with admin-managed prices, payment verification, renewal/cancellation, and public visibility tied to an active subscription
  - Tour Guides (Directory, comparison, non-payment inquiries, and service-confirmed reviews)
  - Activities & Experiences (provider-owned activity listings)
  - Souvenir Shops & Products (provider-owned shops, explicit `Editorial`, `Partner`, and `Sponsored` disclosures, and privacy-minimized referral click tracking)
  - Trip Planning Engine (Guest mode via `X-Guest-Token`, registered saved trips, stop add/remove/reorder/replace, shareable links, offline summary export)
  - Budget Estimation Engine (Categorized into **Admission**, **Activity / Experience**, **Guide Fees**, and **Optional Souvenir Spending**; unknown prices are never treated as zero; exchange rates are never invented)
  - Grounded AI Trip Planning (Constrained to approved database catalog, strict output grounding validation, and deterministic fallback when unconfigured/unavailable)
  - Reviews, Reports, Disputes & Moderation
  - Administration, Editorial Content Tools, Stale Source Reporting, Aggregate Analytics & Audit Logs
- **Explicitly Excluded:** Restaurants and cafés, transportation services/dispatch, traveler ticket/booking checkout, ticket resale, and booking confirmations. Provider subscription billing has a development-only simulator; production payment processing is not configured.

---

## Architecture

Clean Architecture Modular Monolith targeting **.NET 10.0**:

- `src/Travelio.Domain` — Domain entities, enums, and domain exceptions (zero persistence/framework coupling).
- `src/Travelio.Application` — Use-case services, DTOs, FluentValidation validators, `BudgetEstimationEngine`, `AiOutputGroundingValidator`, `TripPlanningService`, and port interfaces.
- `src/Travelio.Infrastructure` — EF Core `TravelioDbContext` (SQL Server), entity configurations, SQL Server migrations (`Persistence/Migrations`), ASP.NET Core Identity + JWT token service, `TravelioDataSeeder`, and replaceable external adapters (OpenAI-compatible AI, Map/Haversine distance, SMTP Email, Data Protection encrypted local evidence storage, and the payment-gateway port).
- `src/Travelio.API` — ASP.NET Core Web API controllers (`/api/v1/...`), RBAC policies, `GlobalExceptionMiddleware` (`ProblemDetails`), rate limiting, CORS, Swagger/OpenAPI, and `/health`.
- `tests/Travelio.UnitTests` — Unit tests for budget estimation, AI grounding validation, and input validators.
- `tests/Travelio.IntegrationTests` — End-to-end API integration tests using `WebApplicationFactory<Program>` and in-memory SQLite.

---

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/) (`10.0.x`)
- SQL Server / SQL Server LocalDB (for running migrations and the API against SQL Server)

---

## Configuration & Secrets

Secrets and credentials are **not hardcoded**. Configure them via User Secrets (local development) or a production secret manager/environment variables.

New accounts must verify their email before they can sign in. Email delivery is disabled by default in Development; use a local SMTP sink or configure a development SMTP account to test registration. Seeded Development accounts remain confirmed. Production startup refuses to run unless cookie authentication and email delivery are configured.

Provider subscription prices are intentionally unconfigured and no commercial price is seeded. An Admin must enter and explicitly commercially approve a positive monthly price per provider type before checkout becomes available. Development and Testing use a server-side simulated payment event; browser redirects or client-submitted success flags are never treated as payment confirmation. Production uses an unavailable gateway adapter until a real payment provider, webhook-signature verification, merchant credentials, and refund/cancellation behavior are selected and configured.

### 1. Required JWT Signing Key (32+ characters)

```powershell
cd src/Travelio.API
dotnet user-secrets init
dotnet user-secrets set "Jwt:SigningKey" "REPLACE_WITH_A_SECURE_RANDOM_32_PLUS_CHAR_SECRET"
```

Or via environment variable:
```powershell
$env:Jwt__SigningKey = "REPLACE_WITH_A_SECURE_RANDOM_32_PLUS_CHAR_SECRET"
```

### 2. SQL Server Connection String

`appsettings.Development.json` uses LocalDB by default:
```json
"ConnectionStrings": {
  "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=TravelioDb;Trusted_Connection=True;TrustServerCertificate=True;"
}
```
Override via `ConnectionStrings__DefaultConnection` in production.

### 3. Optional External Integrations

All external integrations degrade gracefully when left unconfigured (`Enabled: false`):

| Section | Keys | Behavior When Unconfigured |
| :--- | :--- | :--- |
| `AiPlanner` | `Enabled`, `Endpoint`, `ApiKey`, `Model`, `TimeoutSeconds` | Returns unavailable and uses deterministic itinerary planning (`AiFallbackUsed = true`) |
| `MapService` | `Enabled`, `RoutingEndpoint`, `TimeoutSeconds` | Falls back to local Haversine coordinate distance calculation |
| `Email` | `Enabled`, `SmtpHost`, `SmtpPort`, `FromAddress`, `Username`, `Password` | Skips SMTP send and records `EmailDeliveryStatus.SkippedNotConfigured` |
| `EvidenceStorage` | `RootPath` (default `App_Data/Evidence`) | Stores Data-Protection-encrypted evidence files outside `wwwroot`; use persistent shared storage in production |
| Provider payments | `IProviderPaymentGateway` implementation and provider-specific secrets | Development/Testing use an isolated simulator. Production returns HTTP 503 until a real server-verified payment adapter is configured; do not place gateway secrets in `VITE_*` settings. |

### Production deployment requirements

The production frontend is served with the API behind the same origin. The frontend Nginx container requires `TRAVELIO_API_UPSTREAM` to name the API's internal origin; the public host and API upstream must be chosen by the deployment owner. Do not expose the API directly to browsers or use bearer tokens in production.

Before deploying, configure all of the following in the deployment platform (never commit credentials):

- `AllowedHosts`: the actual public application host, without `*`.
- `TRAVELIO_API_UPSTREAM`: the reachable internal API origin for the frontend proxy.
- `ConnectionStrings__DefaultConnection` and `Jwt__SigningKey` (use a randomly generated signing key of at least 32 characters).
- `Auth__UseHttpOnlyCookies=true`.
- `Email__Enabled=true`, `Email__SmtpHost`, valid `Email__SmtpPort`, valid `Email__FromAddress`, and `Email__UseSsl=true`; provide SMTP username/password together when the relay requires authentication. Store any password in the secret manager.
- `DataProtection__KeyRingPath`: an absolute, persistent, writable, access-controlled location shared by API replicas. Protect the key ring at rest with the deployment platform's encrypted storage/key-management mechanism; the application needs access to the same keys to decrypt evidence and maintain authentication tokens.
- `EvidenceStorage__RootPath`: an absolute, persistent, writable location shared by API replicas. Back up the encrypted provider verification evidence and protect access to its Data Protection key ring.
- `ForwardedHeaders__KnownProxies__0` (and further indexed entries if needed): the actual trusted reverse-proxy IPs. The API intentionally does not trust arbitrary forwarded headers.
- `Database__MigrateOnStartup=false` and `Database__SeedOnStartup=false`; apply schema migrations through the deployment's controlled migration process.
- `Database__SeedCoreDataOnStartup=true`: after schema migration, the API additively ensures the required roles and the three MVP regions exist. It does not create demo users/catalog or overwrite existing rows. Start one API instance for this initialization before scaling out, to avoid concurrent bootstrap races.
- Configure a real payment-provider adapter, webhook signature secret, merchant account, and provider-approved refund/cancellation handling before enabling subscriptions commercially. The current Production adapter intentionally fails closed and cannot accept real payments.

TLS must terminate at a trusted HTTPS ingress, with HSTS enabled there. Keep the Nginx-to-API connection on a private network. `Cors__AllowedOrigins` may remain empty for same-origin hosting; if a separate client origin is intentionally added, list only its exact HTTPS origin and revisit the cookie/CORS deployment design.

The API rate limits use in-process memory and therefore apply per instance. Configure additional rate limits at the trusted ingress/gateway before scaling or exposing production traffic.

An unpopulated variable-name template is available at [deployment.env.example](deployment.env.example). Map values into the deployment platform; do not commit a populated copy or use the example's empty values as production configuration.

### Container build

With Docker installed, build from the repository root for the API (the root `.dockerignore` excludes local environment files, build output, and `App_Data`):

```powershell
docker build -f src/Travelio.API/Dockerfile -t travelio-api:local .
docker build -f Frontend/Dockerfile -t travelio-frontend:local Frontend
```

The API image runs as a non-root user on port `8080`. Configure the frontend's `TRAVELIO_API_UPSTREAM` to the private API origin. Mount persistent storage at the configured Data Protection and evidence paths, use a private container network, and terminate TLS at the trusted ingress. The images are build artifacts only; this repository does not include production domains, certificates, credentials, or an orchestrator/compose deployment. Validate the Docker build and proxy behavior in the target environment before release.

Production cannot be considered ready until the real SQL Server, SMTP relay, public host, API upstream, reverse-proxy addresses, and persistent Data Protection/evidence storage are configured and verified. No production SQL Server, SMTP, Docker daemon, or Nginx runtime was available for this local audit.

---

## Database Setup & Migrations

Restore local CLI tools and apply all SQL Server migrations (including `AddProviderSubscriptions`):

```powershell
dotnet tool restore
dotnet tool run dotnet-ef database update --project src/Travelio.Infrastructure --startup-project src/Travelio.API
```

*(Development migration-on-startup applies all migrations, including `AddProviderSubscriptions`. Production keeps automatic migration and sample seeding disabled; apply the migration through a controlled deployment step.)*

---

## Running the API

```powershell
dotnet run --project src/Travelio.API
```

Open Swagger UI in Development:
- `https://localhost:<port>/swagger`
- Health check: `GET /health`

---

## Demo Seed Accounts (`Development` / Seeded Data)

| Role | Email | Password |
| :--- | :--- | :--- |
| `Admin` | `admin@travelio.demo` | `Travelio@Demo123!` |
| `Editor` | `editor@travelio.demo` | `Travelio@Demo123!` |
| `Moderator` | `moderator@travelio.demo` | `Travelio@Demo123!` |
| `Provider` (Cairo Guide) | `guide.cairo@travelio.demo` | `Travelio@Demo123!` |
| `Provider` (Luxor Guide) | `guide.luxor@travelio.demo` | `Travelio@Demo123!` |
| `Traveler` | `traveler@travelio.demo` | `Travelio@Demo123!` |

*(Demo accounts are intended strictly for local development and evaluation.)*

---

## Running Automated Tests

```powershell
dotnet test Travelio.sln
```

---

## MVP Implementation Checklist

- [x] **Module 1: Authentication & Authorization** — Email-confirmed registration/login, bearer JWT + refresh tokens in Development/Testing, production HttpOnly secure cookies with CSRF protection, refresh-token revocation, guest session tokens (`X-Guest-Token`), Profile view/update/delete, Admin role assignment, separate `Traveler`/`Provider`/`Editor`/`Moderator`/`Admin` RBAC.
- [x] **Module 2: Destination Management** — Regions (`cairo-giza`, `luxor`, `aswan`), Attraction search/filters, localization-ready translations (`en`/`ar`), coordinates, accessibility flags, `FactSources`, stale flags, official ticket external links + disclosures, Trust Guide articles.
- [x] **Module 3: Provider Applications & Subscriptions** — Tourist registration remains free; guide, shop, and activity-provider applications collect validated profile/contact data and encrypted evidence. Admins review applications and configure unpriced monthly plans. Providers are public only after approval and verified payment. Development payment confirmation is server-generated; the production gateway remains unconfigured.
- [x] **Module 4: Tour Guide Management** — Guide directory/filtering, non-payment inquiries, and service-confirmed reviews.
- [x] **Module 5: Activities & Experiences** — Curated and active provider-owned activity listings, filters, duration, indicative prices with explicit unknown (`null`) handling, provider & source references.
- [x] **Module 6: Souvenir Shops** — Curated and active provider-owned shops, locations, `Editorial`/`Partner`/`Sponsored` disclosure labels, product cards with dated/unknown pricing, privacy-minimized referral click tracking.
- [x] **Module 7: Trip Planning Engine** — Guest & registered planning, duration/party/start area/interests/pace/accessibility inputs, ordered stops, add/remove/reorder/replace stops with version recalculation, shareable read-only link, offline summary export.
- [x] **Module 8: Budget Estimation** — Separated Admission, Activity/Experience, Guide Fees, and Optional Souvenir Spending; multi-currency ISO display without invented exchange rates; over-budget warnings & cheaper alternatives; unknown prices never treated as zero.
- [x] **Module 9: AI Trip Planning** — Grounded candidate selection, `AiOutputGroundingValidator` rejecting unapproved IDs/out-of-range days, deterministic fallback, replaceable `IAiPlannerService`.
- [x] **Module 10: Reviews, Reports & Moderation** — Confirmed-service reviews, public report submission (`TRV-...` Case IDs), disputes/corrections, Moderator/Admin queues, listing restriction enforcement, audit logging.
- [x] **Module 11: Administration** — Editor content CRUD/archive, stale-source reporting, Admin application decisions, subscription pricing, provider verification & role management, privacy-minimized aggregate analytics, immutable `AuditLogs`.
