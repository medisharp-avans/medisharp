import { flushPromises, mount } from '@vue/test-utils'
import { expect, it, vi } from 'vitest'
import { invoiceService, type InvoiceDraft } from '@/services/invoiceService'
import InvoiceView from '@/views/invoices/InvoiceView.vue'

vi.mock('@/services/invoiceService', () => ({
  invoiceService: { getDrafts: vi.fn(), send: vi.fn() },
}))

it('sends the reviewed invoice only after confirmation', async () => {
  const invoice: InvoiceDraft = {
    id: 8,
    patientName: 'Jan Testpersoon',
    recipientEmail: 'jan@example.test',
    reason: 'NoInsurer',
    status: 'Draft',
    amount: 150,
  }
  const result = { items: [invoice], page: 1, totalPages: 1, totalCount: 1, pageSize: 20 }
  vi.mocked(invoiceService.getDrafts)
    .mockResolvedValueOnce(result)
    .mockResolvedValueOnce({ ...result, items: [], totalPages: 0, totalCount: 0 })
  vi.mocked(invoiceService.send).mockResolvedValue(undefined)

  const wrapper = mount(InvoiceView)
  await flushPromises()
  await wrapper.get('li button').trigger('click')
  expect(wrapper.get('dialog').text()).toContain('jan@example.test')
  expect(wrapper.get('dialog').text()).toContain('150,00')
  expect(invoiceService.send).not.toHaveBeenCalled()

  await wrapper.get('[data-testid="confirm-dialog-cancel"]').trigger('click')
  expect(invoiceService.send).not.toHaveBeenCalled()
  await wrapper.get('li button').trigger('click')
  await wrapper.get('[data-testid="confirm-dialog-confirm"]').trigger('click')
  await flushPromises()

  expect(invoiceService.send).toHaveBeenCalledExactlyOnceWith(8, 'jan@example.test')
  expect(wrapper.get('[role="status"]').text()).toContain('per e-mail verstuurd')
  expect(wrapper.find('li button').exists()).toBe(false)
  wrapper.unmount()
})
