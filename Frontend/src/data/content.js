export const travelGuideSections = [
  {
    id: "transport",
    title: "Getting between cities",
    body: [
      "Cairo, Luxor, and Aswan are linked by domestic flights, the Nile-side rail line, and night trains. Travelio does not sell transport tickets. Check current timetables with the operator you intend to use.",
      "Inside Cairo, allow far more time than a map suggests. Giza Plateau transfers are simpler from Giza than from the east bank at rush hour.",
      "In Luxor, East Bank sites are close to town. West Bank days need a morning vehicle or organised transfer and a buffer for checkpoints.",
    ],
    source: { label: "Egyptian National Railways / operator sites", url: "https://enr.gov.eg/" },
    lastReviewed: "2026-10-01",
  },
  {
    id: "costs",
    title: "Planning costs",
    body: [
      "On-the-ground costs usually split into tickets, local transport, meals, and optional guiding. Hotel rates sit outside Travelio’s itinerary engine unless you add them as a known figure.",
      "Ticket prices for antiquities sites change. Any EGP figure on Travelio is a sample estimate with a last-reviewed date. Confirm on the official monuments portal before you travel.",
      "Unknown prices are shown as unknown. They are never treated as zero in totals.",
    ],
    source: { label: "Egypt Monuments official portal", url: "https://egymonuments.gov.eg/" },
    lastReviewed: "2026-10-12",
  },
  {
    id: "tickets",
    title: "Ticket safety",
    body: [
      "Buy antiquities tickets from official counters or the published government site. Travelio never sells official attraction tickets and never collects payment.",
      "Be cautious of anyone who approaches you at a gate claiming to skip a queue or offer a special rate. If you are unsure, walk to the marked ticket window.",
      "Keep paper or digital receipts until you leave the site. Interior pyramid or extra-tomb tickets, when they exist, are separate products.",
    ],
    source: { label: "Ministry of Tourism and Antiquities", url: "https://egymonuments.gov.eg/" },
    lastReviewed: "2026-10-12",
  },
  {
    id: "customs",
    title: "Local customs",
    body: [
      "Dress modestly at religious sites: covered shoulders and knees are a respectful baseline. Remove shoes when asked.",
      "Ask before photographing people, especially in residential streets and places of worship.",
      "Ramadan hours, Friday prayers, and public holidays change opening patterns. Treat any Travelio timetable note as last-reviewed guidance.",
    ],
    source: { label: "State Information Service", url: "https://www.sis.gov.eg/" },
    lastReviewed: "2026-09-20",
  },
  {
    id: "accessibility",
    title: "Accessibility",
    body: [
      "Many monuments involve sand, steps, and long outdoor walks with little shade. ‘Partial’ on Travelio means some routes are more manageable, not that a site is step-free.",
      "Museums are generally easier than desert valleys. Tell guides about mobility needs in your inquiry; they can shorten a route but cannot change the terrain.",
      "If a listing lacks accessibility detail, treat that as unknown rather than accessible.",
    ],
    source: { label: "Travelio accessibility notes", url: "https://egymonuments.gov.eg/" },
    lastReviewed: "2026-08-30",
  },
  {
    id: "contacts",
    title: "Useful contacts",
    body: [
      "Emergencies in Egypt: 122 (police), 123 (ambulance). Confirm these numbers if you are traveling after this page’s last review date.",
      "For antiquities opening questions, use the official monuments portal rather than informal gate offers.",
      "To report a listing or provider on Travelio, use the Trust & safety page. Reports in this prototype stay on your device.",
    ],
    source: { label: "Public emergency numbering (verify locally)", url: "https://www.sis.gov.eg/" },
    lastReviewed: "2026-07-01",
  },
];

export const defaultReports = [
  {
    id: "rep-1",
    targetType: "place",
    target: "khedivial-bistro",
    reason: "Outdated hours",
    detail: "A traveler noted Friday hours may have changed. Sample report.",
    status: "open",
    created: "2026-10-14",
  },
  {
    id: "rep-2",
    targetType: "guide",
    target: "youssef-nabil",
    reason: "Unclear pricing",
    detail: "Inquiry reply allegedly quoted a different basis than the profile. Sample report — unverified.",
    status: "open",
    created: "2026-10-20",
  },
  {
    id: "rep-3",
    targetType: "attraction",
    target: "valley-of-the-kings",
    reason: "Stale ticket note",
    detail: "Extra-tomb combination may have changed. Sample report.",
    status: "resolved",
    created: "2026-09-02",
  },
];

export const defaultApplications = [
  {
    id: "app-1",
    name: "Hany Adel",
    languages: "Arabic, English",
    areas: "Cairo & Giza",
    specialties: "Family days, museums",
    priceBasis: "half-day",
    evidence: "Described a sample license number without uploading documents.",
    status: "pending",
    submitted: "2026-10-22",
  },
  {
    id: "app-2",
    name: "Rania Fawzy",
    languages: "Arabic, French, English",
    areas: "Luxor",
    specialties: "Temples, photography",
    priceBasis: "full-day",
    evidence: "Stated membership in a local syndicate — not verified in this demo.",
    status: "pending",
    submitted: "2026-10-19",
  },
  {
    id: "app-3",
    name: "Mostafa Farouk",
    languages: "Arabic, German",
    areas: "Aswan",
    specialties: "Nile, slow travel",
    priceBasis: "custom",
    evidence: "Offered to email a sample insurance summary. No files stored.",
    status: "more-info",
    submitted: "2026-10-05",
  },
];

export const defaultAudit = [
  {
    id: "aud-1",
    at: "2026-10-28T09:12:00",
    actor: "Demo admin",
    action: "Resolved report rep-3 (stale ticket note).",
  },
  {
    id: "aud-2",
    at: "2026-10-21T14:40:00",
    actor: "Demo admin",
    action: "Requested more information from Mostafa Farouk.",
  },
];

export const staleContent = [
  {
    id: "stale-1",
    item: "Valley of the Kings extra-tomb note",
    lastReviewed: "2026-09-28",
    reason: "Conservation closures rotate frequently.",
  },
  {
    id: "stale-2",
    item: "Egyptian Museum object locations",
    lastReviewed: "2026-09-30",
    reason: "Collections continue to move between sites.",
  },
  {
    id: "stale-3",
    item: "Felucca sample fares",
    lastReviewed: "2026-09-15",
    reason: "Boat fares are negotiated and seasonal.",
  },
];
