/**
 * All API endpoints in one place, so a view never contains a literal URL.
 * Paths are relative: the Vite dev proxy and nginx forward /api to the server.
 */
export const endpoints = {
  appointments: '/appointments',
  claims: {
    overview: '/claims',
    toReviewCount: '/claims/to-review-count',
  },
  planning: {
    patients: '/planning/search/patients',
    specialists: '/planning/search/specialists',
    treatmentCodes: '/planning/treatmentcodes',
  },
} as const
