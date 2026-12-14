/**
 * JSDoc data shape definitions for Travelio frontend entities.
 * These contracts align the mock repositories with future backend API payloads.
 */

/**
 * @typedef {"cairoGiza" | "luxor" | "aswan"} RegionId
 * @typedef {"verified" | "pending" | "unverified"} VerificationStatus
 * @typedef {"restaurant" | "hotel" | "experience" | "souvenir"} PlaceType
 */

/**
 * @typedef {Object} SourceAttribution
 * @property {string} label
 * @property {string} [url]
 */

/**
 * @typedef {Object} Destination
 * @property {string} slug
 * @property {string} name
 * @property {RegionId} region
 * @property {string} kicker
 * @property {string} summary
 * @property {string[]} highlights
 * @property {string} category
 * @property {string[]} interests
 * @property {string} visitDuration
 * @property {number} durationHours
 * @property {string} accessibility
 * @property {string} estimatedCostNote
 * @property {string} openingNote
 * @property {string} lastReviewed
 * @property {SourceAttribution} source
 * @property {string} location
 * @property {string} mapHint
 * @property {string} image
 * @property {string[]} nearby
 * @property {string[]} relatedGuides
 */

/**
 * @typedef {Object} Attraction
 * @property {string} slug
 * @property {string} name
 * @property {RegionId} region
 * @property {string} category
 * @property {string[]} interests
 * @property {number} durationHours
 * @property {string} durationLabel
 * @property {[number, number]} [costRange]
 * @property {string} costLabel
 * @property {string} accessibility
 * @property {string} summary
 * @property {string} visitGuidance
 * @property {string[]} highlights
 * @property {string} location
 * @property {string} [officialTicketUrl]
 * @property {SourceAttribution} source
 * @property {string} lastReviewed
 * @property {string} image
 * @property {string[]} related
 * @property {string[]} relatedGuides
 */

/**
 * @typedef {Object} Guide
 * @property {string} slug
 * @property {string} name
 * @property {string} headline
 * @property {string} bio
 * @property {string[]} languages
 * @property {string[]} specialties
 * @property {RegionId[]} regions
 * @property {"half-day" | "full-day" | "custom"} priceBasis
 * @property {number} priceFrom
 * @property {number} rating
 * @property {number} reviewCount
 * @property {VerificationStatus} verification
 * @property {string} verificationDetails
 * @property {string} availability
 * @property {string} serviceArea
 * @property {string} memberSince
 * @property {string} image
 * @property {Array<{id: string, author: string, rating: number, date: string, text: string}>} reviews
 */

/**
 * @typedef {Object} Place
 * @property {string} slug
 * @property {string} name
 * @property {PlaceType} type
 * @property {RegionId} region
 * @property {"$" | "$$" | "$$$"} price
 * @property {boolean} partner
 * @property {boolean} sponsored
 * @property {string} summary
 * @property {string} description
 * @property {string} location
 * @property {string} [distance]
 * @property {string} contact
 * @property {string} lastUpdated
 * @property {{min: number, max: number, dated: string}} [priceDated]
 * @property {string} image
 * @property {string[]} tags
 */

export const MODEL_SCHEMA_VERSION = "1.0.0";

