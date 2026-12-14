using Travelio.Domain.Entities;
using Travelio.Domain.Enums;

namespace Travelio.Application.Features.Planning;

/// <summary>
/// Deterministic budget engine aligned with revised SRS FR-021 & FR-022.
/// Unknown prices remain null and are never treated as zero; exchange rates are never invented.
/// </summary>
public static class BudgetEstimationEngine
{
    public const string DefaultEstimateDisclaimer =
        "All costs are planning estimates based on sourced facts and indicative provider pricing, not guaranteed quotes or checkout totals.";

    public static (decimal? MinTotal, decimal? MaxTotal) ScaleByPartyAndBasis(
        decimal? unitMin,
        decimal? unitMax,
        PriceBasis? basis,
        int partySize,
        int durationDays,
        int durationMinutes)
    {
        if (unitMin is null && unitMax is null)
        {
            return (null, null);
        }

        var min = unitMin ?? unitMax!.Value;
        var max = unitMax ?? unitMin!.Value;

        decimal multiplier = basis switch
        {
            PriceBasis.PerPerson => Math.Max(1, partySize),
            PriceBasis.PerDay => Math.Max(1, durationDays),
            PriceBasis.PerHour => Math.Max(1m, Math.Ceiling(durationMinutes / 60m)),
            PriceBasis.PerGroup or PriceBasis.PerService or PriceBasis.Fixed or null => 1m,
            _ => 1m
        };

        return (decimal.Round(min * multiplier, 2), decimal.Round(max * multiplier, 2));
    }

    public static BudgetBreakdownDto Evaluate(
        decimal declaredBudget,
        string budgetCurrency,
        IReadOnlyList<ItineraryStop> stops,
        IReadOnlyList<BudgetAlternativeDto>? cheaperAlternatives = null)
    {
        var primaryCurrency = budgetCurrency.Trim().ToUpperInvariant();
        var warnings = new List<string>();
        var assumptions = new List<string>
        {
            "Cost breakdown separates Admission, Activity/Experience, Guide Fees, and Optional Souvenir Spending (per SRS FR-021).",
            "Restaurants/cafes and transportation services are excluded from MVP scope and are not estimated here."
        };

        var unknownCount = stops.Count(s => s.IsCostUnknown || (s.EstimatedMinCost is null && s.EstimatedMaxCost is null));

        var knownStops = stops
            .Where(s => !s.IsCostUnknown && (s.EstimatedMinCost.HasValue || s.EstimatedMaxCost.HasValue))
            .ToList();

        var primaryStops = knownStops
            .Where(s => string.Equals(s.Currency, primaryCurrency, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var primaryMin = primaryStops.Sum(s => s.EstimatedMinCost ?? s.EstimatedMaxCost ?? 0m);
        var primaryMax = primaryStops.Sum(s => s.EstimatedMaxCost ?? s.EstimatedMinCost ?? 0m);

        var otherCurrencies = knownStops
            .Where(s => !string.IsNullOrWhiteSpace(s.Currency) &&
                        !string.Equals(s.Currency, primaryCurrency, StringComparison.OrdinalIgnoreCase))
            .GroupBy(s => s.Currency!.ToUpperInvariant())
            .OrderBy(g => g.Key)
            .Select(g => new CurrencyTotalDto(
                g.Key,
                g.Sum(s => s.EstimatedMinCost ?? s.EstimatedMaxCost ?? 0m),
                g.Sum(s => s.EstimatedMaxCost ?? s.EstimatedMinCost ?? 0m)))
            .ToList();

        var categorySummaries = new List<CostCategorySummaryDto>();
        foreach (CostCategory cat in Enum.GetValues<CostCategory>())
        {
            var catStops = stops.Where(s => s.CostCategory == cat).ToList();
            if (catStops.Count == 0)
            {
                continue;
            }

            var catUnknown = catStops.Count(s => s.IsCostUnknown || (s.EstimatedMinCost is null && s.EstimatedMaxCost is null));
            var catKnownPrimary = catStops
                .Where(s => !s.IsCostUnknown &&
                            string.Equals(s.Currency, primaryCurrency, StringComparison.OrdinalIgnoreCase))
                .ToList();

            var catMin = catKnownPrimary.Sum(s => s.EstimatedMinCost ?? s.EstimatedMaxCost ?? 0m);
            var catMax = catKnownPrimary.Sum(s => s.EstimatedMaxCost ?? s.EstimatedMinCost ?? 0m);

            categorySummaries.Add(new CostCategorySummaryDto(
                cat,
                FormatCategoryLabel(cat),
                catMin,
                catMax,
                primaryCurrency,
                catUnknown));

            // Also add rows for any non-primary currencies in this category so totals stay transparent.
            foreach (var group in catStops
                .Where(s => !s.IsCostUnknown && !string.IsNullOrWhiteSpace(s.Currency) &&
                            !string.Equals(s.Currency, primaryCurrency, StringComparison.OrdinalIgnoreCase))
                .GroupBy(s => s.Currency!.ToUpperInvariant()))
            {
                categorySummaries.Add(new CostCategorySummaryDto(
                    cat,
                    FormatCategoryLabel(cat),
                    group.Sum(s => s.EstimatedMinCost ?? s.EstimatedMaxCost ?? 0m),
                    group.Sum(s => s.EstimatedMaxCost ?? s.EstimatedMinCost ?? 0m),
                    group.Key,
                    0));
            }
        }

        string? mixedCurrencyNotice = null;
        if (otherCurrencies.Count > 0)
        {
            var list = string.Join(", ", otherCurrencies.Select(c => $"{c.KnownMinTotal:0.##}-{c.KnownMaxTotal:0.##} {c.Currency}"));
            mixedCurrencyNotice =
                $"Some items are priced in other currencies ({list}) rather than {primaryCurrency}. " +
                "Exchange rates are not invented; convert using an official rate before finalizing.";
            warnings.Add(mixedCurrencyNotice);
        }

        if (unknownCount > 0)
        {
            warnings.Add(
                $"{unknownCount} itinerary item(s) have unknown pricing and are excluded from known totals (unknown values are never treated as zero).");
        }

        var isOverBudget = primaryMin > declaredBudget;
        if (isOverBudget)
        {
            warnings.Add(
                $"Known minimum estimate ({primaryMin:0.##} {primaryCurrency}) exceeds your declared budget ({declaredBudget:0.##} {primaryCurrency}). Consider removing paid stops or choosing cheaper alternatives.");
        }
        else if (primaryMax > declaredBudget)
        {
            warnings.Add(
                $"Upper estimate ({primaryMax:0.##} {primaryCurrency}) may exceed your declared budget ({declaredBudget:0.##} {primaryCurrency}).");
        }

        return new BudgetBreakdownDto(
            declaredBudget,
            primaryCurrency,
            primaryMin,
            primaryMax,
            otherCurrencies,
            categorySummaries,
            unknownCount,
            isOverBudget,
            mixedCurrencyNotice,
            warnings,
            assumptions,
            cheaperAlternatives ?? [],
            DefaultEstimateDisclaimer);
    }

    private static string FormatCategoryLabel(CostCategory cat) => cat switch
    {
        CostCategory.Admission => "Admission",
        CostCategory.ActivityExperience => "Activity / Experience",
        CostCategory.GuideFee => "Guide Fees",
        CostCategory.SouvenirOptional => "Optional Souvenir Spending",
        _ => cat.ToString()
    };
}
