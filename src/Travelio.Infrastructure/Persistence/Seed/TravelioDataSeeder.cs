using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Travelio.Domain.Entities;
using Travelio.Domain.Enums;
using Travelio.Infrastructure.Identity;

namespace Travelio.Infrastructure.Persistence.Seed;

public static class TravelioDataSeeder
{
    public static async Task SeedAsync(
        TravelioDbContext db,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole<Guid>> roleManager,
        bool includeDemoUsersAndSampleCatalog = true)
    {
        // 1. Seed Roles
        foreach (var role in RoleConstants.AllRoles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                var result = await roleManager.CreateAsync(new IdentityRole<Guid>(role));
                if (!result.Succeeded && !await roleManager.RoleExistsAsync(role))
                {
                    throw new InvalidOperationException(
                        $"Failed to create required role '{role}': {string.Join(", ", result.Errors.Select(error => error.Code))}");
                }
            }
        }

        // 2. Seed MVP Regions (Cairo & Giza, Luxor, Aswan)
        var requiredRegions = new[]
        {
            new Region
            {
                Id = 1,
                Code = "cairo-giza",
                NameEn = "Cairo & Giza",
                NameAr = "القاهرة والجيزة",
                DescriptionEn = "Egypt's capital and the Giza Plateau, home to the Pyramids, Egyptian antiquities museums, and historic Islamic and Coptic Cairo.",
                IsActiveInMvp = true
            },
            new Region
            {
                Id = 2,
                Code = "luxor",
                NameEn = "Luxor",
                NameAr = "الأقصر",
                DescriptionEn = "Ancient Thebes on the East and West Banks of the Nile, featuring Karnak, Luxor Temple, and the Valley of the Kings.",
                IsActiveInMvp = true
            },
            new Region
            {
                Id = 3,
                Code = "aswan",
                NameEn = "Aswan",
                NameAr = "أسوان",
                DescriptionEn = "Southern Nile gateway featuring Philae Temple, Nubian heritage, Elephantine Island, and Abu Simbel access.",
                IsActiveInMvp = true
            }
        };
        var existingRegions = await db.Regions.ToListAsync();
        var existingCodes = existingRegions.Select(region => region.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existingIds = existingRegions.Select(region => region.Id).ToHashSet();
        foreach (var region in requiredRegions)
        {
            if (existingCodes.Contains(region.Code))
            {
                continue;
            }

            if (existingIds.Contains(region.Id))
            {
                throw new InvalidOperationException(
                    $"Cannot seed required region '{region.Code}' because region ID {region.Id} is already in use.");
            }

            db.Regions.Add(region);
        }

        if (db.ChangeTracker.HasChanges())
        {
            await db.SaveChangesAsync();
        }

        if (!includeDemoUsersAndSampleCatalog)
        {
            return;
        }

        // 3. Seed Demo Role Accounts (for evaluation/demo; override in production)
        var adminUser = await EnsureUserAsync(userManager, "admin@travelio.demo", "Travelio Admin", RoleConstants.Admin, "Travelio@Demo123!");
        var editorUser = await EnsureUserAsync(userManager, "editor@travelio.demo", "Travelio Content Editor", RoleConstants.Editor, "Travelio@Demo123!");
        await EnsureUserAsync(userManager, "moderator@travelio.demo", "Travelio Moderator", RoleConstants.Moderator, "Travelio@Demo123!");
        await EnsureUserAsync(userManager, "traveler@travelio.demo", "Nadia Traveler", RoleConstants.Traveler, "Travelio@Demo123!");
        var guideUser1 = await EnsureUserAsync(userManager, "guide.cairo@travelio.demo", "Karim Hassan (Guide)", RoleConstants.Provider, "Travelio@Demo123!");
        var guideUser2 = await EnsureUserAsync(userManager, "guide.luxor@travelio.demo", "Mona El-Masry (Guide)", RoleConstants.Provider, "Travelio@Demo123!");

        if (await db.Destinations.AnyAsync())
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;

        // 4. Seed Providers (Verified & Pending Guides)
        var guide1 = new Provider
        {
            UserId = guideUser1.Id,
            ProviderType = ProviderType.TourGuide,
            DisplayName = "Karim Hassan — Licensed Egyptologist",
            Bio = "Ministry-licensed Egyptologist specializing in Giza Plateau, Saqqara, and Islamic Cairo heritage walks.",
            ServiceRegionId = 1,
            LanguagesCsv = "English,Arabic,French",
            SpecialtiesCsv = "Ancient Egypt,Pyramids,Islamic Cairo,Museums",
            PriceBasis = PriceBasis.PerDay,
            IndicativeMinPrice = 1800m,
            IndicativeMaxPrice = 2500m,
            Currency = "EGP",
            VerificationStatus = VerificationStatus.Verified,
            VerifiedAt = now.AddDays(-15),
            VerifiedById = adminUser.Id,
            VerificationMethod = "Egyptian Tour Guides Syndicate License Check",
            InquiryAvailable = true,
            AvailabilityNotes = "Available Saturday through Thursday; request 48 hours ahead.",
            IsAvailabilityConfirmed = false,
            RatingAverage = 4.85m,
            ReviewCount = 12,
            LastReviewedAt = now.AddDays(-5),
            CreatedAt = now,
            UpdatedAt = now,
            LastEditedById = adminUser.Id
        };

        var guide2 = new Provider
        {
            UserId = guideUser2.Id,
            ProviderType = ProviderType.TourGuide,
            DisplayName = "Mona El-Masry — Upper Egypt Specialist",
            Bio = "Specialized in Karnak, Valley of the Kings, and Aswan Nubian cultural history.",
            ServiceRegionId = 2,
            LanguagesCsv = "English,Arabic,Spanish",
            SpecialtiesCsv = "New Kingdom Temples,Valley of the Kings,Nubian Heritage",
            PriceBasis = PriceBasis.PerDay,
            IndicativeMinPrice = 2000m,
            IndicativeMaxPrice = 2800m,
            Currency = "EGP",
            VerificationStatus = VerificationStatus.Verified,
            VerifiedAt = now.AddDays(-10),
            VerifiedById = adminUser.Id,
            VerificationMethod = "Egyptian Tour Guides Syndicate License Check",
            InquiryAvailable = true,
            AvailabilityNotes = "Morning West Bank tours and afternoon East Bank walks.",
            IsAvailabilityConfirmed = false,
            RatingAverage = 4.90m,
            ReviewCount = 8,
            LastReviewedAt = now.AddDays(-4),
            CreatedAt = now,
            UpdatedAt = now,
            LastEditedById = adminUser.Id
        };

        db.Providers.AddRange(guide1, guide2);

        // 5. Seed Destinations across Cairo/Giza, Luxor, and Aswan
        var gizaPyramids = CreateDestination(
            1, "giza-pyramids-plateau", "Archaeological Site", "history,architecture,photography", "Giza Plateau",
            29.979235m, 31.134202m, 180, "Daily 07:00 - 17:00 (winter) / 06:00 - 18:00 (summer)", null,
            true, true, "https://egymonuments.com/",
            "Giza Pyramids & Great Sphinx", "الأهرامات وأبو الهول",
            "Iconic Old Kingdom pyramid complex and the Great Sphinx overlooking Cairo.",
            "Explore the Great Pyramid of Khufu, Khafre, Menkaure, and the Valley Temple on the Giza Plateau.",
            ["Great Pyramid of Khufu", "Great Sphinx", "Panoramic Viewpoint"],
            "Arrive before 08:30 to avoid peak midday heat and crowds. Purchase official site tickets only at the official portal or gate.",
            "Paved pathways exist between major viewpoints; uneven sand around interior entrances.",
            now, now.AddDays(30), editorUser.Id);

        var gemMuseum = CreateDestination(
            1, "grand-egyptian-museum", "Museum", "history,museums,culture", "Al Remaya Square, Giza",
            29.995065m, 31.119412m, 180, "Daily 09:00 - 18:00", null,
            true, true, "https://visit-gem.com/",
            "Grand Egyptian Museum (GEM)", "المتحف المصري الكبير",
            "World-class archaeological museum near the Giza Pyramids housing Tutankhamun galleries.",
            "Modern museum complex presenting monumental statues, the Grand Staircase, and curated ancient Egyptian collections.",
            ["Hanging Obelisk", "Grand Staircase", "Atrium of Ramesses II"],
            "Book timed-entry tickets directly on the official museum website.",
            "Full step-free access, elevators, and accessible restrooms available.",
            now, now.AddDays(30), editorUser.Id);

        var islamicCairo = CreateDestination(
            1, "al-muizz-historic-cairo", "Heritage District", "history,architecture,culture,shopping", "Historic Cairo",
            30.050915m, 31.261522m, 120, "Open street daily; monuments typically 09:00 - 17:00", "Friday prayer hours may limit interior mosque entry.",
            true, false, "https://egymonuments.com/",
            "Al-Muizz Street & Historic Cairo", "شارع المعز لدين الله الفاطمي",
            "Open-air pedestrian heritage street lined with medieval mosques, madrasas, and historic houses.",
            "Walk along one of the oldest streets in Cairo featuring Qalawun Complex and Sultan Barquq.",
            ["Qalawun Complex", "Al-Hakim Mosque", "Bayt Al-Suhaymi"],
            "Evening walks offer illuminated facades; wear comfortable walking shoes for cobblestones.",
            "Cobblestone street segments and historic steps inside monuments limit wheelchair access.",
            now, now.AddDays(45), editorUser.Id);

        var karnak = CreateDestination(
            2, "karnak-temple-complex", "Temple Complex", "history,architecture,photography", "East Bank, Luxor",
            25.718835m, 32.657270m, 150, "Daily 06:00 - 17:30", null,
            true, true, "https://egymonuments.com/",
            "Karnak Temple Complex", "معبد الكرنك",
            "Vast ancient sanctuary featuring the Great Hypostyle Hall and Sacred Lake.",
            "Constructed over two millennia by successive pharaohs, Karnak is Egypt's largest temple complex.",
            ["Great Hypostyle Hall", "Avenue of Sphinxes", "Sacred Lake"],
            "Start early morning to enjoy soft light across the sandstone columns.",
            "Main central axis is flat hard-packed earth/stone suitable for wheelchairs with assistance.",
            now, now.AddDays(30), editorUser.Id);

        var valleyKings = CreateDestination(
            2, "valley-of-the-kings", "Royal Necropolis", "history,archaeology", "West Bank, Luxor",
            25.740165m, 32.601411m, 150, "Daily 06:00 - 17:00", null,
            true, false, "https://egymonuments.com/",
            "Valley of the Kings", "وادي الملوك",
            "Royal burial valley of New Kingdom pharaohs with richly painted tombs.",
            "Standard ticket includes entry to three selected open tombs; special tombs such as Seti I or Tutankhamun require separate official tickets.",
            ["Tomb of Ramesses IV", "Tomb of Merenptah", "West Bank Panorama"],
            "Photography rules inside tombs vary; check official gate notices on arrival.",
            "Electric shuttle serves the entrance; tomb interiors have steep wooden ramps and stairs.",
            now, now.AddDays(30), editorUser.Id);

        var philae = CreateDestination(
            3, "philae-temple-aswan", "Island Temple", "history,scenic,photography", "Agilkia Island, Aswan",
            24.025556m, 32.884167m, 120, "Daily 07:00 - 16:00", null,
            false, null, "https://egymonuments.com/",
            "Philae Temple (Temple of Isis)", "معبد فيلة",
            "UNESCO-relocated island sanctuary dedicated to Goddess Isis on the Nile.",
            "Reached by short boat crossing from the Marina; showcases Ptolemaic reliefs and Trajan's Kiosk.",
            ["Temple of Isis", "Trajan's Kiosk", "Nilometer"],
            "Confirm boat fee separately at the official marina pier before boarding.",
            null,
            now, now.AddDays(30), editorUser.Id);

        db.Destinations.AddRange(gizaPyramids, gemMuseum, islamicCairo, karnak, valleyKings, philae);

        // FactSources & CostEstimates (including 1 explicit UNKNOWN cost example per FR-021)
        var gizaFact = CreateFact(TargetEntityType.Destination, gizaPyramids.Id, "AdmissionAndHours",
            "Plateau general entry 540 EGP (foreign adult); hours 07:00-17:00", "https://egymonuments.com/",
            SourceType.GovernmentMinistry, now.AddDays(-5), now.AddDays(30), editorUser.Id);
        var gemFact = CreateFact(TargetEntityType.Destination, gemMuseum.Id, "AdmissionAndHours",
            "Adult entry estimate 1200 EGP (check official portal for category tiers)", "https://visit-gem.com/",
            SourceType.OfficialVenue, now.AddDays(-5), now.AddDays(30), editorUser.Id);
        var muizzFact = CreateFact(TargetEntityType.Destination, islamicCairo.Id, "AdmissionAndHours",
            "Street access free; Qalawun / monument combined ticket ~220 EGP", "https://egymonuments.com/",
            SourceType.GovernmentMinistry, now.AddDays(-7), now.AddDays(45), editorUser.Id);
        var karnakFact = CreateFact(TargetEntityType.Destination, karnak.Id, "AdmissionAndHours",
            "General entry 450 EGP", "https://egymonuments.com/",
            SourceType.GovernmentMinistry, now.AddDays(-5), now.AddDays(30), editorUser.Id);
        var votkFact = CreateFact(TargetEntityType.Destination, valleyKings.Id, "AdmissionAndHours",
            "General entry 600 EGP (3 tombs)", "https://egymonuments.com/",
            SourceType.GovernmentMinistry, now.AddDays(-5), now.AddDays(30), editorUser.Id);
        var philaeFact = CreateFact(TargetEntityType.Destination, philae.Id, "AdmissionAndHours",
            "General temple ticket 450 EGP; island access boat fee varies at pier", "https://egymonuments.com/",
            SourceType.GovernmentMinistry, now.AddDays(-40), now.AddDays(-2), editorUser.Id); // Intentionally stale for demo/FR-061!

        db.FactSources.AddRange(gizaFact, gemFact, muizzFact, karnakFact, votkFact, philaeFact);

        db.CostEstimates.AddRange(
            CreateAdmissionCost(gizaPyramids.Id, 540m, 540m, "EGP", PriceConfidence.VerifiedOfficial, gizaFact.Id, now, "General plateau admission; Great Pyramid interior is extra."),
            CreateAdmissionCost(gemMuseum.Id, 1200m, 1200m, "EGP", PriceConfidence.VerifiedOfficial, gemFact.Id, now, "General gallery admission."),
            CreateAdmissionCost(islamicCairo.Id, 0m, 220m, "EGP", PriceConfidence.CuratedEstimate, muizzFact.Id, now, "Street walk is free; monument entry optional."),
            CreateAdmissionCost(karnak.Id, 450m, 450m, "EGP", PriceConfidence.VerifiedOfficial, karnakFact.Id, now, "Standard temple entry."),
            CreateAdmissionCost(valleyKings.Id, 600m, 600m, "EGP", PriceConfidence.VerifiedOfficial, votkFact.Id, now, "Includes 3 open tombs."),
            CreateAdmissionCost(philae.Id, null, null, null, PriceConfidence.Unknown, philaeFact.Id, null, "Combined temple + pier boat total marked unknown pending fee confirmation.")
        );

        // 6. Seed Activities & Experiences
        var feluccaAct = new ActivityExperience
        {
            RegionId = 3,
            DestinationId = philae.Id,
            ProviderId = guide2.Id,
            Category = "Cultural Cruise",
            LocationName = "Aswan Nile Corniche",
            Latitude = 24.088900m,
            Longitude = 32.899800m,
            DurationMinutes = 90,
            IndicativeMinPrice = 400m,
            IndicativeMaxPrice = 700m,
            Currency = "EGP",
            PriceBasis = PriceBasis.PerGroup,
            Status = ListingStatus.Published,
            LastReviewedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
            LastEditedById = editorUser.Id
        };
        feluccaAct.Translations.Add(new ActivityTranslation
        {
            ActivityExperienceId = feluccaAct.Id,
            Locale = "en",
            Name = "Sunset Nile Felucca Sail around Elephantine Island",
            Description = "Traditional wooden sailboat excursion around Elephantine Island and Kitchener's botanical views.",
            PracticalNotes = "Confirm boat duration and captain agreement before departure."
        });

        var soundLightAct = new ActivityExperience
        {
            RegionId = 2,
            DestinationId = karnak.Id,
            Category = "Evening Show",
            LocationName = "Karnak Temple",
            Latitude = 25.718835m,
            Longitude = 32.657270m,
            DurationMinutes = 75,
            IndicativeMinPrice = 20m,
            IndicativeMaxPrice = 25m,
            Currency = "USD",
            PriceBasis = PriceBasis.PerPerson,
            Status = ListingStatus.Published,
            LastReviewedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
            LastEditedById = editorUser.Id
        };
        soundLightAct.Translations.Add(new ActivityTranslation
        {
            ActivityExperienceId = soundLightAct.Id,
            Locale = "en",
            Name = "Karnak Sound & Light Evening Show",
            Description = "Illuminated nocturnal walk narrating the history of ancient Thebes through Karnak's courts.",
            PracticalNotes = "Language schedules vary by evening; verify at the official Sound & Light portal."
        });

        var cairoWorkshopAct = new ActivityExperience
        {
            RegionId = 1,
            DestinationId = islamicCairo.Id,
            ProviderId = guide1.Id,
            Category = "Heritage Walk",
            LocationName = "Historic Cairo",
            Latitude = 30.047800m,
            Longitude = 31.262200m,
            DurationMinutes = 120,
            IndicativeMinPrice = 350m,
            IndicativeMaxPrice = 550m,
            Currency = "EGP",
            PriceBasis = PriceBasis.PerPerson,
            Status = ListingStatus.Published,
            LastReviewedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
            LastEditedById = editorUser.Id
        };
        cairoWorkshopAct.Translations.Add(new ActivityTranslation
        {
            ActivityExperienceId = cairoWorkshopAct.Id,
            Locale = "en",
            Name = "Artisan Guilds & Historic Cairo Architecture Walk",
            Description = "Guided cultural walk introducing traditional brass, wood inlay, and Fatimid stonework.",
            PracticalNotes = "Includes stops at public historic landmarks only."
        });

        db.ActivitiesExperiences.AddRange(feluccaAct, soundLightAct, cairoWorkshopAct);

        // 7. Seed Souvenir Shops (Editorial + Partner + Sponsored per FR-040 & FR-043)
        var khanShop = new SouvenirShop
        {
            RegionId = 1,
            DestinationId = islamicCairo.Id,
            AddressOrArea = "Khan El-Khalili, Historic Cairo",
            Latitude = 30.047700m,
            Longitude = 31.262300m,
            ContactOrSellerUrl = "https://example.org/craft-collective-cairo",
            CommercialStatus = CommercialStatus.Editorial,
            DisclosureLabel = "Editorial listing — curated craft cooperative; no paid placement.",
            Status = ListingStatus.Published,
            LastReviewedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
            LastEditedById = editorUser.Id
        };
        khanShop.Translations.Add(new SouvenirShopTranslation
        {
            SouvenirShopId = khanShop.Id,
            Locale = "en",
            Name = "Cairo Heritage Craft Cooperative",
            Description = "Fixed-price artisan cooperative showcasing hand-carved alabaster, brassware, and woven textiles.",
            ShopDetails = "Open daily 10:00 - 21:00. Clear item price tags displayed."
        });
        khanShop.Products.Add(new SouvenirProduct
        {
            SouvenirShopId = khanShop.Id,
            MinPrice = 250m,
            MaxPrice = 450m,
            Currency = "EGP",
            PriceUpdatedAt = now,
            SellerUrl = "https://example.org/craft-collective-cairo/brass-lantern",
            IsActive = true,
            Translations =
            {
                new SouvenirProductTranslation
                {
                    Locale = "en",
                    Name = "Hand-pierced Mini Brass Lantern",
                    Description = "Traditional Egyptian geometric lantern handcrafted in Historic Cairo."
                }
            }
        });

        var luxorPartnerShop = new SouvenirShop
        {
            RegionId = 2,
            DestinationId = karnak.Id,
            AddressOrArea = "Karnak Corniche Road, Luxor",
            Latitude = 25.713000m,
            Longitude = 32.651000m,
            ContactOrSellerUrl = "https://example.org/thebes-papyrus-atelier",
            CommercialStatus = CommercialStatus.Sponsored,
            DisclosureLabel = "Sponsored placement — commercial partner disclosed; does not override budget or safety rules.",
            Status = ListingStatus.Published,
            LastReviewedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
            LastEditedById = editorUser.Id
        };
        luxorPartnerShop.Translations.Add(new SouvenirShopTranslation
        {
            SouvenirShopId = luxorPartnerShop.Id,
            Locale = "en",
            Name = "Thebes Authentic Papyrus Atelier",
            Description = "Curated papyrus workshop demonstrating traditional Nile reed sheet preparation and hand-painted artworks.",
            ShopDetails = "Certificate of authenticity provided with purchases."
        });
        luxorPartnerShop.PartnerReferral = new PartnerReferral
        {
            SouvenirShopId = luxorPartnerShop.Id,
            PlacementType = CommercialStatus.Sponsored,
            DisclosureLabel = luxorPartnerShop.DisclosureLabel!,
            AttributionCode = "thebes-papyrus-01",
            CommissionTerms = "Disclosed partner referral pilot.",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
            LastEditedById = adminUser.Id
        };
        luxorPartnerShop.Products.Add(new SouvenirProduct
        {
            SouvenirShopId = luxorPartnerShop.Id,
            MinPrice = null,
            MaxPrice = null,
            Currency = null,
            PriceUpdatedAt = null,
            IsActive = true,
            Translations =
            {
                new SouvenirProductTranslation
                {
                    Locale = "en",
                    Name = "Custom Hand-Painted Cartouche Papyrus",
                    Description = "Price varies by sheet dimensions and complexity (unknown until selected)."
                }
            }
        });

        db.SouvenirShops.AddRange(khanShop, luxorPartnerShop);

        // 8. Seed Trust Guide Articles (FR-052)
        db.TrustGuideArticles.AddRange(
            new TrustGuideArticle
            {
                Slug = "official-egypt-monument-tickets",
                Category = "Ticketing",
                TitleEn = "How to Verify Official Monument & Museum Tickets in Egypt",
                TitleAr = "كيفية التحقق من تذاكر المعالم والمتاحف الرسمية في مصر",
                BodyEn = "Always verify official admission fees and purchase tickets solely through official Ministry of Tourism and Antiquities portals or authorized venue counters. Travelio links directly to official sources and never resells tickets.",
                BodyAr = "تحقق دائماً من الأسعار الرسمية واشترِ التذاكر فقط عبر البوابات الرسمية أو منافذ البيع المعتمدة.",
                OfficialReferenceUrl = "https://egymonuments.com/",
                IsPublished = true,
                LastReviewedAt = now,
                CreatedAt = now,
                UpdatedAt = now,
                LastEditedById = editorUser.Id
            },
            new TrustGuideArticle
            {
                Slug = "verified-tour-guides-meaning",
                Category = "Providers",
                TitleEn = "What the 'Verified' Badge Means for Tour Guides",
                TitleAr = "ماذا تعني شارة التوثيق للمرشدين السياحيين",
                BodyEn = "A Verified badge indicates an administrator reviewed the guide's submitted identity and licensing credentials on the recorded verification date. Ratings remain traveler opinions, and any listing can be reported for moderation review.",
                BodyAr = "تشير شارة التوثيق إلى مراجعة الإدارة لوثائق الهوية والترخيص المقدمة بتاريخ محدد.",
                OfficialReferenceUrl = null,
                IsPublished = true,
                LastReviewedAt = now,
                CreatedAt = now,
                UpdatedAt = now,
                LastEditedById = editorUser.Id
            });

        await db.SaveChangesAsync();
    }

    private static async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string fullName,
        string role,
        string password)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = fullName,
                PreferredLanguage = "en",
                ConsentAccepted = true,
                ConsentAcceptedAt = DateTimeOffset.UtcNow,
                CreatedAt = DateTimeOffset.UtcNow
            };
            var createResult = await userManager.CreateAsync(user, password);
            EnsureIdentitySucceeded(createResult, $"create demo user '{email}'");

            var roleResult = await userManager.AddToRoleAsync(user, role);
            EnsureIdentitySucceeded(roleResult, $"assign role '{role}' to demo user '{email}'");
        }
        return user;
    }

    private static void EnsureIdentitySucceeded(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Failed to {operation}: {string.Join(", ", result.Errors.Select(error => error.Code))}");
        }
    }

    private static Destination CreateDestination(
        int regionId,
        string slug,
        string category,
        string interestsCsv,
        string areaName,
        decimal lat,
        decimal lon,
        int visitMinutes,
        string hours,
        string? seasonalNotes,
        bool accessKnown,
        bool? wheelchair,
        string officialUrl,
        string nameEn,
        string nameAr,
        string summaryEn,
        string descEn,
        string[] highlights,
        string tipsEn,
        string? accessNotes,
        DateTimeOffset reviewedAt,
        DateTimeOffset reviewDueAt,
        Guid editorId)
    {
        var dest = new Destination
        {
            RegionId = regionId,
            Slug = slug,
            Category = category,
            InterestsCsv = interestsCsv,
            AreaName = areaName,
            Latitude = lat,
            Longitude = lon,
            EstimatedVisitMinutes = visitMinutes,
            OpeningHoursSummary = hours,
            SeasonalClosureNotes = seasonalNotes,
            AccessibilityKnown = accessKnown,
            WheelchairAccessible = wheelchair,
            OfficialTicketUrl = officialUrl,
            ExternalTicketDisclosureRequired = true,
            Status = ListingStatus.Published,
            LastReviewedAt = reviewedAt,
            ReviewDueAt = reviewDueAt,
            CreatedAt = reviewedAt,
            UpdatedAt = reviewedAt,
            LastEditedById = editorId
        };

        dest.Translations.Add(new DestinationTranslation
        {
            DestinationId = dest.Id,
            Locale = "en",
            Name = nameEn,
            Summary = summaryEn,
            Description = descEn,
            HighlightsJson = JsonSerializer.Serialize(highlights),
            PracticalTips = tipsEn,
            AccessibilityNotes = accessNotes
        });

        dest.Translations.Add(new DestinationTranslation
        {
            DestinationId = dest.Id,
            Locale = "ar",
            Name = nameAr,
            Summary = summaryEn,
            Description = descEn,
            HighlightsJson = JsonSerializer.Serialize(highlights),
            PracticalTips = tipsEn,
            AccessibilityNotes = accessNotes
        });

        return dest;
    }

    private static FactSource CreateFact(
        TargetEntityType entityType,
        Guid entityId,
        string category,
        string value,
        string sourceUrl,
        SourceType sourceType,
        DateTimeOffset verifiedAt,
        DateTimeOffset reviewDueAt,
        Guid editorId) =>
        new()
        {
            EntityType = entityType,
            EntityId = entityId,
            FactCategory = category,
            FactValue = value,
            SourceUrl = sourceUrl,
            SourceType = sourceType,
            VerifiedAt = verifiedAt,
            ReviewDueAt = reviewDueAt,
            EditorId = editorId,
            CreatedAt = verifiedAt,
            UpdatedAt = verifiedAt,
            LastEditedById = editorId
        };

    private static CostEstimate CreateAdmissionCost(
        Guid destinationId,
        decimal? min,
        decimal? max,
        string? currency,
        PriceConfidence confidence,
        Guid factSourceId,
        DateTimeOffset? updatedAt,
        string note) =>
        new()
        {
            EntityType = TargetEntityType.Destination,
            EntityId = destinationId,
            CostCategory = CostCategory.Admission,
            MinAmount = min,
            MaxAmount = max,
            Currency = currency,
            PriceBasis = min.HasValue ? PriceBasis.PerPerson : null,
            InclusionsNote = note,
            Confidence = confidence,
            FactSourceId = factSourceId,
            PriceUpdatedAt = updatedAt
        };
}
