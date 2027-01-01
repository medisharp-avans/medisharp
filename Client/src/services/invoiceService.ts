import api from '@/services/api'
import type { InvoiceOverview, InvoiceSearch, PaymentPlan } from '@/types/invoice'
import type { PagedResult } from '@/types/pagination'

export const invoiceService = {
  async getOverview(query: InvoiceSearch): Promise<PagedResult<InvoiceOverview>> {
    const { data } = await api.post<PagedResult<InvoiceOverview>>('invoices/search', query, {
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
    await api.put(`invoices/${id}/payment-plan`, plan, {
      timeout: 45_000,
      skipErrorRedirect: true,
    })
  },
}
