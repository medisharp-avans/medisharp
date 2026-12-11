/**
 * All API endpoints in one place, so a view never contains a literal URL.
 * Paths are relative to the /api base URL of services/api.ts.
 */
export const endpoints = {
  appointments: 'appointments',
  claims: {
    overview: 'Claims',
    toReviewCount: 'Claims/to-review-count',
    submitBatch: 'Claims/batches',
    maxBatchSize: 'Claims/batches/max-size',
  },
  planning: {
    patients: 'Planning/search/patients',
    specialists: 'Planning/search/specialists',
    treatmentCodes: 'Planning/treatmentcodes',
  },
} as const
