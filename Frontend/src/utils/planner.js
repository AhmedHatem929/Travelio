import { attractions, destinations } from "../data/catalog.js";
import { guides } from "../data/guides.js";

const PACE_STOPS = { slow: 2, moderate: 3, full: 4 };

const REGION_FOR_START = {
  cairo: "cairoGiza",
  giza: "cairoGiza",
  luxor: "luxor",
  aswan: "aswan",
};

function id() {
  return `stop-${Math.random().toString(36).slice(2, 8)}`;
}

function transferMinutes(fromRegion, toRegion, pace) {
  if (fromRegion === toRegion) return pace === "slow" ? 25 : 18;
  return 0;
}

function mealCost(party, pace) {
  const per = pace === "full" ? 280 : 220;
  return per * party;
}

function transportCost(dayIndex, party, start, preferences) {
  if (preferences?.includes("public-transport") && dayIndex === 0) return 40 * party;
  if (start === "cairo" || start === "giza") return 350 + party * 40;
  return 220 + party * 30;
}

export function generateItinerary(plan) {
  const days = Number(plan.durationDays) || 3;
  const party = Number(plan.partySize) || 2;
  const budget = Number(plan.budget) || 0;
  const currency = plan.currency || "EGP";
  const budgetEGP = currency === "USD" ? budget * 48 : budget;
  const pace = plan.pace || "moderate";
  const interests = plan.interests || [];
  const access = plan.accessibility || "none";
  const start = plan.startLocation || "cairo";
  const homeRegion = REGION_FOR_START[start] || "cairoGiza";
  const stopsPerDay = PACE_STOPS[pace] || 3;

  let pool = attractions.filter((a) => {
    if (access === "limited-mobility" && a.accessibility === "limited") return false;
    if (interests.length && !a.interests.some((i) => interests.includes(i))) {
      return a.region === homeRegion;
    }
    return true;
  });

  pool.sort((a, b) => {
    const aHome = a.region === homeRegion ? 0 : 1;
    const bHome = b.region === homeRegion ? 0 : 1;
    if (aHome !== bHome) return aHome - bHome;
    const aInt = a.interests.filter((i) => interests.includes(i)).length;
    const bInt = b.interests.filter((i) => interests.includes(i)).length;
    return bInt - aInt;
  });

  if (pool.length < days) pool = [...attractions];

  const daysOut = [];
  const used = new Set();
  let cursor = 0;

  for (let d = 0; d < days; d += 1) {
    const dayStops = [];
    let region = homeRegion;
    for (let s = 0; s < stopsPerDay; s += 1) {
      let next = pool.find((a, idx) => idx >= cursor && !used.has(a.slug));
      if (!next) next = pool.find((a) => !used.has(a.slug)) || pool[s % pool.length];
      used.add(next.slug);
      cursor += 1;
      const costKnown =
        Array.isArray(next.costRange) && next.costRange[1] > 0
          ? next.costRange[0] * party
          : null;
      const prev = dayStops[dayStops.length - 1];
      const travel = prev
        ? transferMinutes(prev.region, next.region, pace)
        : 15;
      dayStops.push({
        id: id(),
        attractionSlug: next.slug,
        name: next.name,
        region: next.region,
        durationHours: next.durationHours,
        travelMinutes: travel,
        costEGP: costKnown,
        costUnknown: costKnown == null,
        costCategory: "tickets",
        why: `Selected for ${next.interests.slice(0, 2).join(" and ")} in ${next.region === "cairoGiza" ? "Cairo & Giza" : next.region}.`,
        sourceUrl: next.source?.url,
        sourceLabel: next.source?.label,
        lastReviewed: next.lastReviewed,
        replaceOptions: attractions
          .filter((a) => a.slug !== next.slug && a.region === next.region)
          .slice(0, 4)
          .map((a) => a.slug),
      });
      region = next.region;
    }

    const meals = mealCost(party, pace);
    const transport = transportCost(d, party, start, plan.preferences);
    daysOut.push({
      day: d + 1,
      title: destinations.find((x) => x.region === region)?.name || "Egypt day",
      region,
      stops: dayStops,
      extras: [
        {
          id: id(),
          name: "Meals (sample estimate)",
          costEGP: meals,
          costUnknown: false,
          costCategory: "meals",
        },
        {
          id: id(),
          name: "Local transport (sample estimate)",
          costEGP: transport,
          costUnknown: false,
          costCategory: "transport",
        },
      ],
    });
  }

  const guide = guides.find((g) => g.regions.includes(homeRegion) && g.verification === "verified");
  const guideCost = plan.preferences?.includes("skip-guide")
    ? null
    : guide
      ? guide.priceFrom
      : null;

  if (guide && guideCost != null && daysOut[0]) {
    daysOut[0].extras.push({
      id: id(),
      name: `Optional guide — ${guide.name} (${guide.priceBasis})`,
      costEGP: guideCost,
      costUnknown: false,
      costCategory: "guide",
      guideSlug: guide.slug,
    });
  }

  return {
    id: `trip-${Date.now()}`,
    name: plan.tripName || `${days}-day Egypt outline`,
    createdAt: new Date().toISOString(),
    plan,
    days: daysOut,
    assumptions: [
      "Ticket figures are sample estimates, not live official prices.",
      "Unknown prices are excluded from totals rather than counted as zero.",
      "Hotel and international flights are omitted unless you add them.",
      "The assistant only uses Travelio’s curated mock catalogue for this prototype.",
    ],
    why: whyText(plan, homeRegion, interests, pace),
    uncertainty:
      access === "limited-mobility"
        ? "Several major sites have uneven ground. This outline may still overstate how much walking is realistic."
        : "Opening hours and extra-tomb availability can change after the last-reviewed dates on each stop.",
  };
}

function whyText(plan, region, interests, pace) {
  const interestText = interests.length
    ? `weighted toward ${interests.join(", ")}`
    : "balanced across the catalogue";
  return `This outline starts in ${region === "cairoGiza" ? "Cairo & Giza" : region}, runs ${plan.durationDays || 3} days at a ${pace} pace, and is ${interestText}. Stops are drawn only from Travelio’s curated Cairo, Luxor, and Aswan records.`;
}

export function totalsForTrip(trip) {
  let known = 0;
  let unknownCount = 0;
  const byCategory = {};

  const add = (item) => {
    const cat = item.costCategory || "other";
    if (!byCategory[cat]) byCategory[cat] = { known: 0, unknown: 0 };
    if (item.costUnknown || item.costEGP == null) {
      unknownCount += 1;
      byCategory[cat].unknown += 1;
    } else {
      known += item.costEGP;
      byCategory[cat].known += item.costEGP;
    }
  };

  trip.days.forEach((day) => {
    day.stops.forEach(add);
    day.extras.forEach(add);
  });

  const budgetEGP =
    trip.plan?.currency === "USD"
      ? Number(trip.plan.budget) * 48
      : Number(trip.plan?.budget) || 0;

  return {
    known,
    unknownCount,
    byCategory,
    budgetEGP,
    overBudget: budgetEGP > 0 && known > budgetEGP,
    overBy: budgetEGP > 0 ? known - budgetEGP : 0,
  };
}

export function cheaperAlternatives(trip) {
  const ideas = [];
  const hasGuide = trip.days.some((d) => d.extras.some((e) => e.costCategory === "guide"));
  if (hasGuide) {
    ideas.push({
      id: "drop-guide",
      label: "Remove the optional guide day rate",
      detail: "Self-guided visits still need official tickets. This is not a booking change.",
    });
  }
  ideas.push({
    id: "swap-valley",
    label: "Swap Valley of the Kings for a shorter East Bank temple morning",
    detail: "West Bank days concentrate ticket and transport cost.",
  });
  ideas.push({
    id: "public-transport",
    label: "Use published rail/metro where practical instead of private cars",
    detail: "More realistic in Cairo than between Upper Egypt sites.",
  });
  ideas.push({
    id: "free-walking",
    label: "Keep Islamic Cairo or Aswan souq as a low-ticket afternoon",
    detail: "Walking quarters still involve meals and heat; they are not free days overall.",
  });
  return ideas;
}

export function applyAlternative(trip, altId) {
  const next = structuredClone(trip);
  if (altId === "drop-guide") {
    next.days.forEach((d) => {
      d.extras = d.extras.filter((e) => e.costCategory !== "guide");
    });
  }
  if (altId === "swap-valley") {
    const replacement = attractions.find((a) => a.slug === "luxor-temple");
    next.days.forEach((d) => {
      d.stops = d.stops.map((s) => {
        if (s.attractionSlug !== "valley-of-the-kings" || !replacement) return s;
        return {
          ...s,
          attractionSlug: replacement.slug,
          name: replacement.name,
          durationHours: replacement.durationHours,
          costEGP: replacement.costRange ? replacement.costRange[0] * (Number(trip.plan.partySize) || 2) : null,
          costUnknown: !replacement.costRange || replacement.costRange[1] === 0,
          why: "Lower-cost East Bank alternative to a West Bank tomb morning.",
        };
      });
    });
  }
  return next;
}

export function attractionBySlug(slug) {
  return attractions.find((a) => a.slug === slug);
}
