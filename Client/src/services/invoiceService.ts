import api from '@/services/api'
import type { PagedResult } from '@/types/pagination'

export interface InvoiceOverview {
  id: number
  patientName: string
  recipientEmail: string | null
  reason: 'NoInsurer' | 'LateCancellation' | 'NotReimbursed'
  status: 'Draft' | 'Sending' | 'Open' | 'Paid' | 'SentToCollection' | 'WrittenOff'
  amount: number
  invoiceNumber: string | null
  hasPaymentPlan: boolean
}

export interface PaymentPlan {
  numberOfInstallments: number
  installmentAmount: number
  startDate: string
  terms: string | null
}

export const invoiceService = {
  async getOverview(list: 'drafts' | 'sent', page: number): Promise<PagedResult<InvoiceOverview>> {
    const { data } = await api.get<PagedResult<InvoiceOverview>>(`invoices/${list}`, {
      params: { page },
      skipErrorRedirect: true,
    })
    return data
  },

  async send(id: number, recipientEmail: string): Promise<void> {
    await api.post(
      `invoices/${id}/send`,
      { recipientEmail },
      {
        timeout: 45_000,
        skipErrorRedirect: true,
      },
    )
  },

  async getPaymentPlan(id: number): Promise<PaymentPlan | null> {
    const response = await api.get<PaymentPlan>(`invoices/${id}/payment-plan`, {
      skipErrorRedirect: true,
    })
    return response.status === 204 ? null : response.data
  },

  async savePaymentPlan(id: number, plan: PaymentPlan): Promise<void> {
    await api.put(`invoices/${id}/payment-plan`, plan, { skipErrorRedirect: true })
  },
}
