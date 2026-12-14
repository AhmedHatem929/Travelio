import { expect, test as base } from "@playwright/test";
import { randomBytes, randomUUID } from "node:crypto";

const frontendUrl = "http://127.0.0.1:5174";
const apiBaseUrl = "http://127.0.0.1:5001";
const localOrigins = new Set([new URL(frontendUrl).origin, new URL(apiBaseUrl).origin]);

const test = base.extend({
  monitoredPage: async ({ page }, use, testInfo) => {
    const failures = [];
    const writes = [];
    const externalImageFontFailures = [];
    const externalImageFontCancellations = [];
    const externalConsoleErrors = [];
    const isLocalRequest = (url) => {
      try {
        return localOrigins.has(new URL(url).origin);
      } catch {
        return false;
      }
    };

    page.on("pageerror", (error) => failures.push(`page error: ${error.message}`));
    page.on("console", (message) => {
      if (message.type() !== "error") return;
      const sourceUrl = message.location().url;
      if (sourceUrl && /\/api\/v1\/providers\/me\/application(?:\?|$)/.test(sourceUrl)) return;
      if (sourceUrl && !isLocalRequest(sourceUrl) && /^https?:/.test(sourceUrl)) {
        externalConsoleErrors.push({ url: sourceUrl, message: message.text() });
      } else {
        failures.push(`console error: ${message.text()}`);
      }
    });
    page.on("requestfailed", (request) => {
      const assetType = request.resourceType();
      const errorText = request.failure()?.errorText;
      const wasCancelled =
        ["NS_BINDING_ABORTED", "net::ERR_ABORTED"].includes(errorText) ||
        /cancel+ed/i.test(errorText || "");
      if (["image", "font"].includes(assetType) && !isLocalRequest(request.url()) && wasCancelled) {
        externalImageFontCancellations.push({
          type: assetType,
          url: request.url(),
          error: errorText || "Request cancelled",
        });
      } else if (["image", "font"].includes(assetType) && !isLocalRequest(request.url())) {
        externalImageFontFailures.push({
          type: assetType,
          url: request.url(),
          error: errorText || "Request failed",
        });
      } else if (isLocalRequest(request.url()) && !wasCancelled) {
        failures.push(`request failed: ${request.method()} ${request.url()} (${errorText})`);
      }
    });
    page.on("response", (response) => {
      const expectedNoApplication =
        response.status() === 404 &&
        new URL(response.url()).pathname === "/api/v1/providers/me/application";
      if (isLocalRequest(response.url()) && response.status() >= 400 && !expectedNoApplication) {
        failures.push(`HTTP ${response.status()}: ${response.url()}`);
      } else if (
        response.status() >= 400 &&
        ["image", "font"].includes(response.request().resourceType()) &&
        /^https?:/.test(response.url())
      ) {
        externalImageFontFailures.push({
          type: response.request().resourceType(),
          url: response.url(),
          status: response.status(),
        });
      }
    });
    page.on("request", (request) => {
      if (request.method() !== "GET" && /\/api\/v1\/(trips\/plan|itineraries)/.test(request.url())) {
        writes.push(`${request.method()} ${request.url()}`);
      }
    });

    await use({ page, failures, writes });
    await testInfo.attach("external-image-font-failures", {
      body: Buffer.from(
        JSON.stringify(
          { externalImageFontFailures, externalImageFontCancellations, externalConsoleErrors },
          null,
          2,
        ),
      ),
      contentType: "application/json",
    });
    console.log(
      `External asset report (${testInfo.project.name} / ${testInfo.title}): ${JSON.stringify({
        externalImageFontFailures,
        externalImageFontCancellations,
        externalConsoleErrors,
      })}`,
    );
    if (testInfo.status === testInfo.expectedStatus) expect(failures).toEqual([]);
  },
});

async function getApiJson(request, path) {
  const response = await request.get(`${apiBaseUrl}/api/v1${path}`);
  expect(response.ok(), `${path} should return HTTP ${response.status()}`).toBeTruthy();
  return response.json();
}

test("homepage navigation displays regions returned by the live API", async ({ monitoredPage, request }) => {
  const { page } = monitoredPage;
  const regions = await getApiJson(request, "/regions");
  expect(regions.length).toBeGreaterThan(0);

  await page.goto("/");
  await expect(page.getByRole("heading", { name: "A quieter way to plan Egypt." })).toBeVisible();
  await page.getByRole("link", { name: "Explore destinations" }).click();
  await expect(page).toHaveURL(/\/destinations$/);

  for (const region of regions) {
    await expect(page.getByRole("heading", { name: region.nameEn, exact: true })).toBeVisible();
  }

  const luxor = regions.find((region) => region.code === "luxor");
  expect(luxor).toBeTruthy();
  await page.locator("main").getByRole("link", { name: luxor.nameEn, exact: true }).click();
  await expect(page).toHaveURL(/\/destinations\/luxor$/);
  await expect(page.getByRole("heading", { name: luxor.nameEn, exact: true })).toBeVisible();
});

test("attractions list and detail render live API data", async ({ monitoredPage, request }) => {
  const { page } = monitoredPage;
  const attractions = await getApiJson(request, "/attractions?page=1&pageSize=12&locale=en");
  expect(attractions.items.length).toBeGreaterThan(0);

  await page.goto("/attractions");
  await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
  const firstAttraction = attractions.items[0];
  const attractionLink = page.getByRole("link", { name: firstAttraction.name, exact: true });
  await expect(attractionLink).toBeVisible();
  await attractionLink.click();

  await expect(page).toHaveURL(new RegExp(`/attractions/${firstAttraction.slug}$`));
  await expect(page.getByRole("heading", { level: 1 })).toContainText(firstAttraction.name);
});

test("guides directory and profile render live API data", async ({ monitoredPage, request }) => {
  const { page } = monitoredPage;
  const guides = await getApiJson(request, "/guides?page=1&pageSize=12");
  expect(guides.items.length).toBeGreaterThan(0);

  await page.goto("/guides");
  await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
  const firstGuide = guides.items[0];
  await page.getByRole("link", { name: firstGuide.displayName, exact: true }).click();

  await expect(page).toHaveURL(new RegExp(`/guides/${firstGuide.id}$`));
  await expect(page.getByRole("heading", { level: 1 })).toContainText(firstGuide.displayName);
});

test("places and practical guide display API-backed listings and guidance", async ({ monitoredPage, request }) => {
  const { page } = monitoredPage;
  const activities = await getApiJson(request, "/activities?page=1&pageSize=12&locale=en");
  const shops = await getApiJson(request, "/souvenir-shops?page=1&pageSize=12&locale=en");
  const trustGuide = await getApiJson(request, "/trust-guide?locale=en");
  expect(activities.items.length + shops.items.length).toBeGreaterThan(0);
  expect(trustGuide.length).toBeGreaterThan(0);

  const activitiesLoaded = page.waitForResponse(
    (response) => response.url().includes("/api/v1/activities") && response.ok(),
  );
  const shopsLoaded = page.waitForResponse(
    (response) => response.url().includes("/api/v1/souvenir-shops") && response.ok(),
  );
  await page.goto("/places");
  await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
  const firstListing = activities.items[0] || shops.items[0];
  await expect(page.getByText(firstListing.name, { exact: true })).toBeVisible();
  await Promise.all([activitiesLoaded, shopsLoaded]);

  const trustGuideLoaded = page.waitForResponse(
    (response) => response.url().includes("/api/v1/trust-guide") && response.ok(),
  );
  await page.goto("/travel-guide");
  await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
  await expect(page.getByRole("heading", { name: trustGuide[0].title, exact: true })).toBeVisible();
  await trustGuideLoaded;
});

test("provider landing and registration CTA are discoverable in English and Arabic", async ({ monitoredPage }) => {
  const { page } = monitoredPage;
  await page.goto("/create-account");
  await expect(page.locator(".auth-provider-cta").getByRole("link", { name: "Become a provider" })).toBeVisible();
  await expect(page.getByRole("navigation", { name: "Primary" }).getByRole("link", { name: "Become a provider" })).toBeVisible();
  await expect(page.locator("footer").getByRole("link", { name: "Become a provider" })).toBeVisible();

  await page.locator(".auth-provider-cta").getByRole("link", { name: "Become a provider" }).click();
  await expect(page).toHaveURL(/\/become-a-provider$/);
  await expect(page.getByRole("heading", { name: "Share your local expertise with travelers" })).toBeVisible();
  await expect(page.getByRole("heading", { name: "Tour guide", exact: true })).toBeVisible();
  await expect(page.getByRole("heading", { name: "Souvenir shop", exact: true })).toBeVisible();
  await expect(page.getByRole("heading", { name: "Activity provider", exact: true })).toBeVisible();

  await expect(page.locator('a[href="/guide-application?type=TourGuide"]')).toBeVisible();
  await expect(page.locator('a[href="/guide-application?type=SouvenirShopOwner"]')).toBeVisible();
  await expect(page.locator('a[href="/guide-application?type=ActivityProvider"]')).toBeVisible();

  await page.getByRole("button", { name: "Toggle language" }).click();
  await expect(page.getByRole("heading", { name: "شارك خبرتك المحلية مع المسافرين" })).toBeVisible();
  await expect(page.locator("footer").getByRole("link", { name: "انضم كمقدم خدمة" })).toBeVisible();
});

test("sign-in validation and protected favorites route do not submit credentials", async ({ monitoredPage }) => {
  const { page, writes } = monitoredPage;
  await page.goto("/sign-in");
  await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
  await page.getByLabel("Email").fill("traveler@example.test");
  await page.getByRole("button", { name: /sign in/i }).click();
  await expect(page.locator("#sp").locator("xpath=..").locator(".field-error")).toBeVisible();
  expect(writes).toEqual([]);

  await page.goto("/favorites");
  await expect(page).toHaveURL(/\/sign-in$/);
  await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
});

test("registration, login, and authenticated saved-trip CRUD use isolated data", async ({
  monitoredPage,
  request,
}, testInfo) => {
  testInfo.setTimeout(60_000);
  const { page } = monitoredPage;
  const email = `playwright-${randomUUID()}@example.test`;
  const password = `Tio-${randomBytes(18).toString("hex")}aA9`;
  const originalTitle = `Playwright trip ${randomUUID()}`;
  const updatedTitle = `${originalTitle} updated`;
  let accessToken = null;
  let itineraryId = null;

  try {
    await page.goto("/create-account");
    await page.getByLabel("Name").fill("Playwright QA Traveler");
    await page.getByLabel("Email").fill(email);
    await page.getByLabel("Password").fill(password);
    await page.getByRole("checkbox").check();

    const registrationResponsePromise = page.waitForResponse(
      (response) => response.url().endsWith("/api/v1/auth/register") && response.request().method() === "POST",
    );
    await page.getByRole("button", { name: /create account/i }).click();
    const registrationResponse = await registrationResponsePromise;
    expect(registrationResponse.status()).toBe(201);
    const registration = await registrationResponse.json();
    expect(registration.userId).toBeTruthy();
    expect(registration.accessToken).toBeUndefined();
    await expect(page).toHaveURL(/\/verify-email/);

    const resendResponsePromise = page.waitForResponse(
      (response) =>
        response.url().endsWith("/api/v1/auth/resend-verification") &&
        response.request().method() === "POST",
    );
    await page.getByRole("button", { name: "Resend confirmation email" }).click();
    expect((await resendResponsePromise).status()).toBe(202);
    await expect(
      page.getByText("If the account needs verification, a confirmation email will be sent."),
    ).toBeVisible();

    const verificationResponse = await request.get(
      `${apiBaseUrl}/_test/email-verification/${registration.userId}`,
    );
    expect(verificationResponse.ok()).toBeTruthy();
    const { token } = await verificationResponse.json();
    expect(token).toBeTruthy();
    await page.getByLabel("Verification token").fill(token);
    const verifyResponsePromise = page.waitForResponse(
      (response) =>
        response.url().endsWith("/api/v1/auth/verify-email") &&
        response.request().method() === "POST",
    );
    await page.getByRole("button", { name: "Verify email" }).click();
    expect((await verifyResponsePromise).ok()).toBeTruthy();
    await expect(page.getByText("Your email has been verified.")).toBeVisible();
    await page.locator("#main").getByRole("link", { name: "Sign in" }).click();

    await page.goto("/sign-in");
    await page.getByLabel("Email").fill(email);
    await page.getByLabel("Password").fill(password);
    const loginResponsePromise = page.waitForResponse(
      (response) => response.url().endsWith("/api/v1/auth/login") && response.request().method() === "POST",
    );
    await page.getByRole("button", { name: /sign in/i }).click();
    const loginResponse = await loginResponsePromise;
    expect(loginResponse.ok()).toBeTruthy();
    const login = await loginResponse.json();
    accessToken = login.accessToken;
    expect(accessToken).toBeTruthy();
    await expect(page).toHaveURL(/\/$/);

    await page.goto("/plan");
    await page.locator("#pt").fill(originalTitle);
    const next = page.locator(".planner-actions").getByRole("button").nth(1);
    await next.click();
    await next.click();
    await next.click();
    const createTripResponsePromise = page.waitForResponse(
      (response) => response.url().endsWith("/api/v1/trips/plan") && response.request().method() === "POST",
    );
    await page.getByRole("button", { name: /generate itinerary/i }).click();
    const createTripResponse = await createTripResponsePromise;
    expect(createTripResponse.status()).toBe(201);
    const itinerary = await createTripResponse.json();
    itineraryId = itinerary.id;
    expect(itineraryId).toBeTruthy();
    await expect(page.getByRole("heading", { name: originalTitle, exact: true })).toBeVisible();

    await page.goto("/saved-trips");
    const tripRow = page.locator("article.saved-item").first();
    await expect(tripRow.getByRole("heading", { name: originalTitle, exact: true })).toBeVisible();

    await tripRow.getByRole("button", { name: "Rename" }).click();
    await tripRow.locator("input").fill(updatedTitle);
    const renameResponsePromise = page.waitForResponse(
      (response) =>
        response.url().endsWith(`/api/v1/itineraries/${itineraryId}`) &&
        response.request().method() === "PATCH",
    );
    await tripRow.getByRole("button", { name: "Save" }).click();
    const renameResponse = await renameResponsePromise;
    expect(renameResponse.ok()).toBeTruthy();
    await expect(tripRow.getByRole("heading", { name: updatedTitle, exact: true })).toBeVisible();

    const readTripResponsePromise = page.waitForResponse(
      (response) =>
        response.url().endsWith(`/api/v1/itineraries/${itineraryId}`) &&
        response.request().method() === "GET",
    );
    await tripRow.getByRole("button", { name: "Edit" }).click();
    const readTripResponse = await readTripResponsePromise;
    expect(readTripResponse.ok()).toBeTruthy();
    await expect(page).toHaveURL(new RegExp(`/itinerary/${itineraryId}$`));
    await expect(page.getByRole("heading", { name: updatedTitle, exact: true })).toBeVisible();

    await page.goto("/saved-trips");
    const renamedTripRow = page.locator("article.saved-item").filter({ hasText: updatedTitle });
    await expect(renamedTripRow.getByRole("heading", { name: updatedTitle, exact: true })).toBeVisible();
    const deleteTripResponsePromise = page.waitForResponse(
      (response) =>
        response.url().endsWith(`/api/v1/itineraries/${itineraryId}`) &&
        response.request().method() === "DELETE",
    );
    await renamedTripRow.getByRole("button", { name: "Delete" }).click();
    const deleteTripResponse = await deleteTripResponsePromise;
    expect(deleteTripResponse.status()).toBe(204);
    await expect(page.getByRole("heading", { name: "Nothing saved yet" })).toBeVisible();

    const tripsResponse = await request.get(`${apiBaseUrl}/api/v1/itineraries?page=1&pageSize=30`, {
      headers: { Authorization: `Bearer ${accessToken}` },
    });
    expect(tripsResponse.ok()).toBeTruthy();
    expect((await tripsResponse.json()).items).toHaveLength(0);
    itineraryId = null;
  } finally {
    if (accessToken && itineraryId) {
      const response = await request.delete(`${apiBaseUrl}/api/v1/itineraries/${itineraryId}`, {
        headers: { Authorization: `Bearer ${accessToken}` },
      });
      expect([204, 404]).toContain(response.status());
    }

    if (accessToken) {
      const response = await request.delete(`${apiBaseUrl}/api/v1/users/me`, {
        headers: { Authorization: `Bearer ${accessToken}` },
      });
      expect(response.status()).toBe(204);
    }
  }
});

test("provider application, admin approval, simulated subscription payment, and activity publishing work end to end", async ({
  monitoredPage,
  request,
}, testInfo) => {
  testInfo.setTimeout(60_000);
  const { page } = monitoredPage;
  const email = `provider-${randomUUID()}@example.test`;
  const password = `Tio-${randomBytes(18).toString("hex")}aA9`;
  let accessToken = null;

  try {
    await page.goto("/create-account");
    await page.getByLabel("Name").fill("Playwright Activity Provider");
    await page.getByLabel("Email").fill(email);
    await page.getByLabel("Password").fill(password);
    await page.getByRole("checkbox").check();
    const registrationPromise = page.waitForResponse(
      (response) => response.url().endsWith("/api/v1/auth/register") && response.request().method() === "POST",
    );
    await page.getByRole("button", { name: /create account/i }).click();
    const registrationResponse = await registrationPromise;
    expect(registrationResponse.status()).toBe(201);
    const registration = await registrationResponse.json();

    const verificationResponse = await request.get(
      `${apiBaseUrl}/_test/email-verification/${registration.userId}`,
    );
    expect(verificationResponse.ok()).toBeTruthy();
    const { token } = await verificationResponse.json();
    await page.getByLabel("Verification token").fill(token);
    const verifyPromise = page.waitForResponse(
      (response) => response.url().endsWith("/api/v1/auth/verify-email"),
    );
    await page.getByRole("button", { name: "Verify email" }).click();
    expect((await verifyPromise).ok()).toBeTruthy();

    await page.goto("/sign-in");
    await page.getByLabel("Email").fill(email);
    await page.getByLabel("Password").fill(password);
    const loginPromise = page.waitForResponse(
      (response) => response.url().endsWith("/api/v1/auth/login") && response.request().method() === "POST",
    );
    await page.getByRole("button", { name: /sign in/i }).click();
    const loginResponse = await loginPromise;
    expect(loginResponse.ok()).toBeTruthy();
    accessToken = (await loginResponse.json()).accessToken;
    expect(accessToken).toBeTruthy();

    await page.goto("/guide-application");
    await expect(page.locator("#gvm")).toHaveValue("Egyptian Tour Guides Syndicate license");
    await page.getByRole("button", { name: "Toggle language" }).click();
    await expect(page.locator("#gvm")).toHaveValue("ترخيص نقابة المرشدين السياحيين المصريين");
    await page.getByRole("button", { name: "تبديل اللغة" }).click();
    await expect(page.locator("#gvm")).toHaveValue("Egyptian Tour Guides Syndicate license");
    await page.getByLabel("Provider type").selectOption("ActivityProvider");
    await expect(page.locator("#gvm")).toHaveValue("Business or activity operating license");
    await page.getByLabel("Provider type").selectOption("SouvenirShopOwner");
    await expect(page.locator("#gvm")).toHaveValue("Commercial registration or shop license");
    await page.getByLabel("Provider type").selectOption("ActivityProvider");
    await page.locator("#gn").fill("Playwright Activity Studio");
    await page.locator("#gbio").fill("Locally operated cultural workshops and guided activities.");
    await page.locator("#gla").fill("");
    await page.locator("#gsp").fill("Craft workshops, cultural tours");
    await page.locator("#g-contact-email").fill(email);
    await page.locator("#g-contact-phone").fill("+201000000099");
    await page.locator("#g-business-address").fill("Luxor, Egypt");
    await page.locator("#g-business-details").fill("Independent activity provider for small-group workshops.");
    await page.locator("#gev").setInputFiles({
      name: "provider-license.pdf",
      mimeType: "application/pdf",
      buffer: Buffer.from("%PDF-1.4 Playwright verification evidence"),
    });

    const applicationPromise = page.waitForResponse(
      (response) => response.url().endsWith("/api/v1/providers/onboarding") && response.request().method() === "POST",
    );
    await page.getByRole("button", { name: "Submit application" }).click();
    const applicationResponse = await applicationPromise;
    expect(applicationResponse.status()).toBe(201);
    const provider = await applicationResponse.json();
    expect(provider.verificationStatus).toBe("Pending");
    await expect(page.getByRole("heading", { name: "Pending review" })).toBeVisible();

    const adminLoginResponse = await request.post(`${apiBaseUrl}/api/v1/auth/login`, {
      data: { email: "admin@travelio.demo", password: "Travelio@Demo123!" },
    });
    expect(adminLoginResponse.ok()).toBeTruthy();
    const adminToken = (await adminLoginResponse.json()).accessToken;
    const adminHeaders = { Authorization: `Bearer ${adminToken}` };

    const planResponse = await request.put(
      `${apiBaseUrl}/api/v1/admin/providers/subscription-plans/ActivityProvider`,
      {
        headers: adminHeaders,
        data: { monthlyPrice: 1, currency: "EGP", isCommerciallyApproved: true, isEnabled: true },
      },
    );
    expect(planResponse.ok()).toBeTruthy();

    const approvalResponse = await request.post(
      `${apiBaseUrl}/api/v1/admin/providers/${provider.id}/application-decision`,
      { headers: adminHeaders, data: { decision: "Approved", decisionNotes: "Automated isolated test approval" } },
    );
    expect(approvalResponse.ok()).toBeTruthy();

    const promotedLoginResponse = await request.post(`${apiBaseUrl}/api/v1/auth/login`, {
      data: { email, password },
    });
    expect(promotedLoginResponse.ok()).toBeTruthy();
    expect((await promotedLoginResponse.json()).roles).toContain("Provider");

    await page.getByRole("button", { name: "Account" }).click();
    await page.getByRole("button", { name: "Sign out" }).click();
    await page.goto("/sign-in");
    await page.getByLabel("Email").fill(email);
    await page.getByLabel("Password").fill(password);
    const promotedBrowserLoginPromise = page.waitForResponse(
      (response) => response.url().endsWith("/api/v1/auth/login") && response.request().method() === "POST",
    );
    await page.getByRole("button", { name: /sign in/i }).click();
    const promotedBrowserLogin = await promotedBrowserLoginPromise;
    expect(promotedBrowserLogin.ok()).toBeTruthy();
    accessToken = (await promotedBrowserLogin.json()).accessToken;
    await expect(page.getByRole("navigation", { name: "Primary" }).getByRole("link", { name: "Provider dashboard" })).toBeVisible();

    await page.goto("/guide-portal");
    await expect(page.getByText("Approved", { exact: true })).toBeVisible();
    const checkoutPromise = page.waitForResponse(
      (response) => response.url().endsWith("/api/v1/provider-subscriptions/me") &&
        response.request().method() === "POST",
      { timeout: 10_000 },
    );
    await page.getByRole("button", { name: "Start / renew subscription" }).click();
    const checkoutResponse = await checkoutPromise;
    expect(checkoutResponse.status()).toBe(201);

    const simulatedPayment = page.getByRole("button", { name: "Simulate payment (Development only)" });
    await expect(simulatedPayment).toBeVisible();
    const paymentPromise = page.waitForResponse(
      (response) => response.url().includes("/simulate-payment") && response.request().method() === "POST",
    );
    await simulatedPayment.click();
    expect((await paymentPromise).ok()).toBeTruthy();

    const activityName = `Playwright Workshop ${randomUUID()}`;
    await page.getByLabel("Activity name (English)").fill(activityName);
    await page.getByLabel("Description (English)").fill("A small-group local craft workshop.");
    await page.getByLabel("Activity category").fill("Workshop");
    await page.getByLabel("Location name").fill("Luxor East Bank");
    const createActivityPromise = page.waitForResponse(
      (response) => response.url().endsWith("/api/v1/providers/me/activities") &&
        response.request().method() === "POST",
    );
    await page.getByRole("button", { name: "Create listing" }).click();
    expect((await createActivityPromise).status()).toBe(201);
    await expect(page.getByRole("heading", { name: activityName, exact: true })).toBeVisible();

    const publicActivities = await getApiJson(request, "/activities?page=1&pageSize=100&locale=en");
    expect(publicActivities.items.some((activity) => activity.name === activityName)).toBeTruthy();
  } finally {
    if (accessToken) {
      const cleanup = await request.delete(`${apiBaseUrl}/api/v1/users/me`, {
        headers: { Authorization: `Bearer ${accessToken}` },
      });
      expect(cleanup.status()).toBe(204);
    }
  }
});

test("saved trips are protected for signed-out visitors", async ({ monitoredPage }) => {
  const { page } = monitoredPage;
  await page.goto("/saved-trips");
  await expect(page).toHaveURL(/\/sign-in$/);
  await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
});

test("trip planning steps are usable without creating a persisted itinerary", async ({ monitoredPage }) => {
  const { page, writes } = monitoredPage;
  await page.goto("/plan");
  await expect(page.getByRole("heading", { level: 1 })).toBeVisible();

  const next = page.locator(".planner-actions").getByRole("button").nth(1);
  await next.click();
  await expect(page.locator("#ps")).toBeVisible();
  await next.click();
  await expect(page.getByText("history", { exact: true })).toBeVisible();
  await next.click();
  await expect(page.getByText("Include verified tour guide suggestions", { exact: true })).toBeVisible();
  await expect(page.getByRole("button", { name: /generate/i })).toBeVisible();
  expect(writes).toEqual([]);
});

test("mobile navigation opens and reaches attractions", async ({ monitoredPage }) => {
  const { page } = monitoredPage;
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto("/");
  await page.getByRole("button", { name: "Open menu" }).click();
  await page.getByRole("navigation", { name: "Mobile" }).getByRole("link", { name: "Attractions" }).click();
  await expect(page).toHaveURL(/\/attractions$/);
  await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
});
