using Travelio.Application.Features.Planning;
using Travelio.Domain.Entities;
using Travelio.Domain.Enums;

namespace Travelio.UnitTests;

public class BudgetEstimationEngineTests
{
    [Fact]
    public void UnknownCosts_AreNeverTreatedAsZero_AndAreCountedAndWarned()
    {
        var stops = new List<ItineraryStop>
        {
            new()
            {
                DisplayName = "Giza Pyramids",
                CostCategory = CostCategory.Admission,
                EstimatedMinCost = 540m,
                EstimatedMaxCost = 540m,
                Currency = "EGP",
                IsCostUnknown = false
            },
            new()
            {
                DisplayName = "Philae Temple",
                CostCategory = CostCategory.Admission,
                EstimatedMinCost = null,
                EstimatedMaxCost = null,
                Currency = null,
                IsCostUnknown = true
            }
        };

        var breakdown = BudgetEstimationEngine.Evaluate(1000m, "EGP", stops);

        Assert.Equal(540m, breakdown.PrimaryCurrencyKnownMinTotal);
        Assert.Equal(540m, breakdown.PrimaryCurrencyKnownMaxTotal);
        Assert.Equal(1, breakdown.UnknownCostItemCount);
        Assert.False(breakdown.IsOverBudget);
        Assert.Contains(breakdown.Warnings, w => w.Contains("unknown pricing", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void OverBudget_SetsIsOverBudget_AndEmitsWarningAndAlternatives()
    {
        var stops = new List<ItineraryStop>
        {
            new()
            {
                DisplayName = "GEM",
                CostCategory = CostCategory.Admission,
                EstimatedMinCost = 1200m,
                EstimatedMaxCost = 1200m,
                Currency = "EGP",
                IsCostUnknown = false
            },
            new()
            {
                DisplayName = "Guide",
                CostCategory = CostCategory.GuideFee,
                EstimatedMinCost = 1800m,
                EstimatedMaxCost = 2500m,
                Currency = "EGP",
                IsCostUnknown = false
            }
        };

        var alternatives = new List<BudgetAlternativeDto>
        {
            new(ItineraryStopType.Destination, Guid.NewGuid(), "Al-Muizz Street", 0m, 220m, "EGP", "Cheaper attraction")
        };

        var breakdown = BudgetEstimationEngine.Evaluate(2000m, "EGP", stops, alternatives);

        Assert.True(breakdown.IsOverBudget);
        Assert.Equal(3000m, breakdown.PrimaryCurrencyKnownMinTotal);
        Assert.Equal(3700m, breakdown.PrimaryCurrencyKnownMaxTotal);
        Assert.Single(breakdown.CheaperAlternatives);
        Assert.Contains(breakdown.Warnings, w => w.Contains("exceeds your declared budget", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void MixedCurrencyItems_DoNotInventExchangeRates_AndReportSeparately()
    {
        var stops = new List<ItineraryStop>
        {
            new()
            {
                DisplayName = "Karnak Temple",
                CostCategory = CostCategory.Admission,
                EstimatedMinCost = 450m,
                EstimatedMaxCost = 450m,
                Currency = "EGP",
                IsCostUnknown = false
            },
            new()
            {
                DisplayName = "Sound & Light Show",
                CostCategory = CostCategory.ActivityExperience,
                EstimatedMinCost = 20m,
                EstimatedMaxCost = 25m,
                Currency = "USD",
                IsCostUnknown = false
            }
        };

        var breakdown = BudgetEstimationEngine.Evaluate(1000m, "EGP", stops);

        Assert.Equal(450m, breakdown.PrimaryCurrencyKnownMinTotal);
        Assert.Single(breakdown.AdditionalCurrencyTotals);
        Assert.Equal("USD", breakdown.AdditionalCurrencyTotals[0].Currency);
        Assert.Equal(20m, breakdown.AdditionalCurrencyTotals[0].KnownMinTotal);
        Assert.NotNull(breakdown.MixedCurrencyNotice);
        Assert.Contains("Exchange rates are not invented", breakdown.MixedCurrencyNotice);
    }

    [Fact]
    public void ScaleByPartyAndBasis_HandlesAllPriceBasisModesCorrectly()
    {
        Assert.Equal((1000m, 1000m),
            BudgetEstimationEngine.ScaleByPartyAndBasis(500m, 500m, PriceBasis.PerPerson, partySize: 2, durationDays: 3, durationMinutes: 120));

        Assert.Equal((600m, 900m),
            BudgetEstimationEngine.ScaleByPartyAndBasis(600m, 900m, PriceBasis.PerGroup, partySize: 4, durationDays: 2, durationMinutes: 90));

        Assert.Equal((3600m, 5400m),
            BudgetEstimationEngine.ScaleByPartyAndBasis(1800m, 2700m, PriceBasis.PerDay, partySize: 4, durationDays: 2, durationMinutes: 480));

        Assert.Equal((300m, 300m),
            BudgetEstimationEngine.ScaleByPartyAndBasis(150m, 150m, PriceBasis.PerHour, partySize: 2, durationDays: 1, durationMinutes: 90));

        Assert.Equal((null, null),
            BudgetEstimationEngine.ScaleByPartyAndBasis(null, null, PriceBasis.PerPerson, partySize: 2, durationDays: 1, durationMinutes: 60));
    }
}
