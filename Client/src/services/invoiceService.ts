import api from '@/services/api'
import type { PagedResult } from '@/types/pagination'

export interface InvoiceDraft {
  id: number
  patientName: string
  recipientEmail: string | null
  reason: 'NoInsurer' | 'LateCancellation' | 'NotReimbursed'
  status: 'Draft' | 'Sending'
  amount: number
}

export const invoiceService = {
  async getDrafts(page: number): Promise<PagedResult<InvoiceDraft>> {
    const { data } = await api.get<PagedResult<InvoiceDraft>>('invoices/drafts', {
      params: { page },
      skipErrorRedirect: true,
    })
    return data
  },

  async send(id: number, recipientEmail: string): Promise<void> {
    await api.post(`invoices/${id}/send`, { recipientEmail }, {
      timeout: 45_000,
      skipErrorRedirect: true,
    })
  },
}
