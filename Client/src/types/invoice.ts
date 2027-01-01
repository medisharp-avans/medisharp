export type SentInvoiceStatus = 'Open' | 'Paid' | 'SentToCollection' | 'WrittenOff'

export interface InvoiceOverview {
  id: number
  patientName: string
  recipientEmail: string | null
  reason: 'NoInsurer' | 'LateCancellation' | 'NotReimbursed'
  status: 'Draft' | 'Sending' | SentInvoiceStatus
  amount: number
  invoiceNumber: string | null
  hasPaymentPlan: boolean
}

export interface InvoiceSearch {
  page: number
  sent: boolean
  search?: string
  status?: SentInvoiceStatus
}

export interface PaymentPlan {
  numberOfInstallments: number
  installmentAmount: number
  startDate: string
  terms: string | null
}
