/** Mirrors Server.Models.Enums.Claims_and_invoices.ClaimLineStatus. */
export enum ClaimLineStatus {
  Pending = 0,
  Reimbursed = 1,
  PartiallyReimbursed = 2,
  Rejected = 3,
}

/** Dutch labels for claim line statuses. */
export const claimLineStatusLabels: Record<ClaimLineStatus, string> = {
  [ClaimLineStatus.Pending]: 'In afwachting',
  [ClaimLineStatus.Reimbursed]: 'Volledig vergoed',
  [ClaimLineStatus.PartiallyReimbursed]: 'Gedeeltelijk vergoed',
  [ClaimLineStatus.Rejected]: 'Afgewezen',
}

/** Tailwind classes for claim line status badges. */
export const claimLineStatusClasses: Record<ClaimLineStatus, string> = {
  [ClaimLineStatus.Pending]: 'bg-amber-100 text-amber-900 border-amber-300',
  [ClaimLineStatus.Reimbursed]: 'bg-green-100 text-green-900 border-green-200',
  [ClaimLineStatus.PartiallyReimbursed]: 'bg-blue-100 text-blue-900 border-blue-200',
  [ClaimLineStatus.Rejected]: 'bg-red-100 text-red-900 border-red-200',
}

/** Mirrors Server.Models.Enums.ClaimStatus (serialized as a number). */
export enum ClaimStatus {
  ToReview = 0,
  ReadyToSend = 1,
  Submitted = 2,
  Processed = 3,
  HandledManually = 4,
}

/** Dutch labels shown to the user. */
export const claimStatusLabels: Record<ClaimStatus, string> = {
  [ClaimStatus.ToReview]: 'Te controleren',
  [ClaimStatus.ReadyToSend]: 'Klaar om te versturen',
  [ClaimStatus.Submitted]: 'Ingediend',
  [ClaimStatus.Processed]: 'Verwerkt',
  [ClaimStatus.HandledManually]: 'Handmatig afgehandeld',
}

/** All statuses with their label, in workflow order, e.g. for a status filter. */
export const claimStatusOptions = (
  Object.values(ClaimStatus).filter((v) => typeof v === 'number') as ClaimStatus[]
).map((status) => ({ value: status, label: claimStatusLabels[status] }))

/** Tailwind classes for the status badge, so every view shows a status in the same colour. */
export const claimStatusClasses: Record<ClaimStatus, string> = {
  [ClaimStatus.ToReview]: 'bg-amber-100 text-amber-900 border-amber-300',
  [ClaimStatus.ReadyToSend]: 'bg-blue-100 text-blue-900 border-blue-200',
  [ClaimStatus.Submitted]: 'bg-purple-100 text-purple-900 border-purple-200',
  [ClaimStatus.Processed]: 'bg-green-100 text-green-900 border-green-200',
  [ClaimStatus.HandledManually]: 'bg-gray-100 text-gray-800 border-gray-200',
}

/**
 * What the insurer's answers say about a claim as a whole (Server.Models.Enums.Claims.ClaimOutcome, serialized as text).
 * Worked out by the server from the claim lines; null while the claim is not processed.
 */
export type ClaimOutcome = 'FullyReimbursed' | 'PartiallyReimbursed' | 'Rejected' | 'ActionRequired'

/** Dutch labels for the outcome of a claim. */
export const claimOutcomeLabels: Record<ClaimOutcome, string> = {
  FullyReimbursed: 'Volledig vergoed',
  PartiallyReimbursed: 'Gedeeltelijk vergoed',
  Rejected: 'Afgewezen',
  ActionRequired: 'Actie nodig',
}

/** All outcomes with their label, e.g. for the outcome filter. */
export const claimOutcomeOptions = (Object.keys(claimOutcomeLabels) as ClaimOutcome[]).map(
  (outcome) => ({ value: outcome, label: claimOutcomeLabels[outcome] }),
)

/** Tailwind classes for the outcome badge. */
export const claimOutcomeClasses: Record<ClaimOutcome, string> = {
  FullyReimbursed: 'bg-green-100 text-green-900 border-green-200',
  PartiallyReimbursed: 'bg-blue-100 text-blue-900 border-blue-200',
  Rejected: 'bg-red-100 text-red-900 border-red-200',
  ActionRequired: 'bg-amber-100 text-amber-900 border-amber-300',
}

/** Columns the server can sort GET api/Claims on (PagedQuery.SortBy, case-insensitive text). */
export type ClaimSortField =
  | 'Id'
  | 'Patient'
  | 'PolicyNumber'
  | 'Status'
  | 'Outcome'
  | 'LineCount'
  | 'TotalAmount'
  | 'ReviewedBy'
  | 'CreatedAt'
  | 'SubmittedAt'
  | 'LastModifiedAt'

/** Query string of GET api/Claims (PagedQuery plus the status filter). */
export interface ClaimOverviewQuery {
  search?: string
  status?: ClaimStatus
  outcome?: ClaimOutcome
  sortBy?: ClaimSortField
  sortDescending?: boolean
  page: number
  pageSize: number
}

/** One row of GET api/Claims (Server.Models.DTO.Responses.ClaimOverviewDTO). */
export interface ClaimOverview {
  id: number
  patientId: number
  patientName: string
  policyNumber: string
  status: ClaimStatus
  lineCount: number
  totalAmount: number
  /** Null while the claim is not processed. Decided by the server. */
  outcome: ClaimOutcome | null
  /** Null while the claim is not reviewed yet. */
  reviewedByName: string | null
  createdAt: string
  submittedAt: string | null
  lastModifiedAt: string
  /** Why the claim may not be sent to the insurer, or null when it may. Decided by the server. */
  submitBlock: ClaimSubmitBlock | null
}

/** Mirrors Server.Models.Enums.Claims.ClaimSubmitBlock (serialized as text). */
export type ClaimSubmitBlock =
  'AlreadySubmitted' | 'NotReadyToSend' | 'NoTreatments' | 'TreatmentWithoutCode'

/**
 * Dutch wording of each reason, for one claim and for several, e.g. "Declaratie 4 is al ingediend."
 * The order is the order in which the reasons are shown.
 */
export const claimSubmitBlockTexts: Record<ClaimSubmitBlock, { one: string; many: string }> = {
  AlreadySubmitted: { one: 'is al ingediend', many: 'zijn al ingediend' },
  NotReadyToSend: {
    one: 'is nog niet klaar om te versturen',
    many: 'zijn nog niet klaar om te versturen',
  },
  NoTreatments: { one: 'heeft geen behandelingen', many: 'hebben geen behandelingen' },
  TreatmentWithoutCode: {
    one: 'heeft een behandeling zonder behandelcode',
    many: 'hebben een behandeling zonder behandelcode',
  },
}

/** POST api/Claims/batches (Server.Models.DTO.Requests.SubmitClaimBatchRequestDTO). */
export interface SubmitClaimBatchRequest {
  claimIds: number[]
}

/** One treatment as it was sent to the insurer (ClaimSubmissionLineDTO). */
export interface ClaimSubmissionLine {
  treatmentCode: string
  amount: number
  performedAt: string
}

/** One claim as it was sent to the insurer (ClaimSubmissionDTO). */
export interface ClaimSubmission {
  claimId: number
  policyNumber: string
  lines: ClaimSubmissionLine[]
  totalAmount: number
}

/** Answer of POST api/Claims/batches (ClaimBatchResultDTO): the new batch and what was sent. */
export interface ClaimBatchResult {
  batchId: number
  submittedAt: string
  claims: ClaimSubmission[]
}

/** POST api/Claims/{id}/resubmit (Server.Models.DTO.Requests.Claims.ResubmitClaimRequestDTO). */
export interface ResubmitClaimRequest {
  policyNumber: string
}

/** Details of GET api/Claims/{id} (ClaimDetailsDTO). */
export interface ClaimDetails {
  id: number
  patientName: string
  policyNumber: string
  status: ClaimStatus
  reviewedByName: string | null
  createdAt: string
  submittedAt: string | null
  lastModifiedAt: string
  /** What the insurer did with the lines in one sentence; null while no line has an answer. */
  outcomeSummary: string | null
  /** The claim may be corrected and sent to the insurer again (DEC-02). Decided by the server. */
  canResubmit: boolean
  /** The claim may be handled by hand (DEC-02). Decided by the server. */
  canHandleManually: boolean
  claimLines: ClaimLineDetails[]
}

/** One treatment within a claim (ClaimLineDetailsDTO). */
export interface ClaimLineDetails {
  id: number
  treatmentDescription: string
  treatmentCode: string
  appointmentStartTime: string
  appointmentEndTime: string
  submittedAmount: number
  reimbursedAmount: number | null
  status: ClaimLineStatus
  /** The reason of the insurer in plain Dutch; null when the line was reimbursed in full or is pending. */
  rejectionReason: string | null
  /** This line is sent again after the policy number is corrected (DEC-02). */
  canBeCorrected: boolean
  submissionCount: number
  submittedAt: string | null
}
