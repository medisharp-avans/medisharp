import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, expect, it, vi } from 'vitest'
import { invoiceService } from '@/services/invoiceService'
import type { InvoiceOverview } from '@/types/invoice'
import InvoiceView from '@/views/invoices/InvoiceView.vue'
import PaymentPlanDialog from '@/views/invoices/PaymentPlanDialog.vue'

vi.mock('@/services/invoiceService', () => ({
  invoiceService: {
    getOverview: vi.fn<typeof invoiceService.getOverview>(),
    send: vi.fn<typeof invoiceService.send>(),
    getPaymentPlan: vi.fn<typeof invoiceService.getPaymentPlan>(),
    savePaymentPlan: vi.fn<typeof invoiceService.savePaymentPlan>(),
  },
}))

beforeEach(() => vi.resetAllMocks())

const draft: InvoiceOverview = {
  id: 8,
  patientName: 'Jan Testpersoon',
  recipientEmail: 'jan@example.test',
  reason: 'NoInsurer',
  status: 'Draft',
  amount: 150,
  invoiceNumber: null,
  hasPaymentPlan: false,
}

function pageOf(items: InvoiceOverview[]) {
  return {
    items,
    page: 1,
    totalPages: items.length ? 1 : 0,
    totalCount: items.length,
    pageSize: 20,
  }
}

it('sends the reviewed invoice only after confirmation', async () => {
  vi.mocked(invoiceService.getOverview)
    .mockResolvedValueOnce(pageOf([draft]))
    .mockResolvedValueOnce(pageOf([]))
  vi.mocked(invoiceService.send).mockResolvedValue(undefined)

  const wrapper = mount(InvoiceView)
  await flushPromises()
  await wrapper.get('[data-testid="send-invoice"]').trigger('click')
  expect(wrapper.get('dialog').text()).toContain('jan@example.test')
  expect(wrapper.get('dialog').text()).toContain('150,00')
  expect(invoiceService.send).not.toHaveBeenCalled()

  await wrapper.get('[data-testid="confirm-dialog-cancel"]').trigger('click')
  expect(invoiceService.send).not.toHaveBeenCalled()
  await wrapper.get('[data-testid="send-invoice"]').trigger('click')
  await wrapper.get('[data-testid="confirm-dialog-confirm"]').trigger('click')
  await flushPromises()

  expect(invoiceService.send).toHaveBeenCalledExactlyOnceWith(8, 'jan@example.test')
  expect(wrapper.get('[role="status"]').text()).toContain('per e-mail verstuurd')
  expect(wrapper.find('li button').exists()).toBe(false)
  wrapper.unmount()
})

it('calculates both fields and saves the payment plan on a sent unpaid invoice', async () => {
  const sent: InvoiceOverview = { ...draft, status: 'Open', invoiceNumber: 'NOTA-2027-000008' }
  vi.mocked(invoiceService.getOverview)
    .mockResolvedValueOnce(pageOf([]))
    .mockResolvedValue(pageOf([sent]))
  vi.mocked(invoiceService.getPaymentPlan).mockResolvedValue(null)
  vi.mocked(invoiceService.savePaymentPlan).mockResolvedValue(undefined)

  const wrapper = mount(InvoiceView)
  await flushPromises()
  await wrapper.get('button[aria-pressed="false"]').trigger('click')
  await flushPromises()
  expect(invoiceService.getOverview).toHaveBeenLastCalledWith(
    expect.objectContaining({ sent: true, page: 1 }),
  )
  expect(wrapper.text()).toContain('NOTA-2027-000008')

  await wrapper.get('li button').trigger('click')
  await flushPromises()
  expect(invoiceService.getPaymentPlan).toHaveBeenCalledWith(8)
  const dialog = wrapper.get('[data-testid="payment-plan-dialog"]')
  expect(dialog.text()).toContain('ontvangt de patiënt een e-mail met de nota en het termijnschema')
  const count = dialog.get<HTMLInputElement>('input[inputmode="numeric"]')
  const amount = dialog.get<HTMLInputElement>('input[inputmode="decimal"]')
  const confirm = dialog.get('[data-testid="payment-plan-dialog-confirm"]')
  await count.setValue('999999999999999')
  expect(amount.element.value).toBe('')
  expect(count.attributes('aria-invalid')).toBe('true')
  expect(dialog.get('[role="alert"]').text()).toContain('maximaal 15.000 termijnen')
  expect(confirm.attributes('disabled')).toBeDefined()

  await count.setValue('7')
  expect(amount.element.value).toBe('')
  expect(dialog.get('[role="alert"]').text()).toContain('niet exact over dit aantal')
  expect(confirm.attributes('disabled')).toBeDefined()

  await count.setValue('3')
  expect(count.attributes('aria-invalid')).toBeUndefined()
  expect(amount.element.value).toBe('50,00')
  await amount.setValue('37,50')
  expect(count.element.value).toBe('4')
  await amount.setValue('50,001')
  expect(count.element.value).toBe('')
  expect(amount.attributes('aria-invalid')).toBe('true')
  expect(dialog.get('[role="alert"]').text()).toContain('twee decimalen')

  await amount.setValue('49,99')
  expect(count.element.value).toBe('')
  expect(dialog.get('[role="alert"]').text()).toContain('past niet exact')
  expect(confirm.attributes('disabled')).toBeDefined()
  await dialog.get('input[type="date"]').setValue('2027-02-01')
  await confirm.trigger('click')
  expect(invoiceService.savePaymentPlan).not.toHaveBeenCalled()

  await amount.setValue('50,00')
  expect(count.element.value).toBe('3')
  await confirm.trigger('click')
  await flushPromises()
  expect(invoiceService.savePaymentPlan).toHaveBeenCalledExactlyOnceWith(8, {
    numberOfInstallments: 3,
    installmentAmount: 50,
    startDate: '2027-02-01',
    terms: null,
  })
  expect(wrapper.get('[role="status"]').text()).toContain('betalingsregeling is opgeslagen')
  wrapper.unmount()
})

it('applies the patient name and payment status before loading the first page', async () => {
  vi.mocked(invoiceService.getOverview).mockResolvedValue(pageOf([]))
  const wrapper = mount(InvoiceView)
  await flushPromises()
  await wrapper.get('button[aria-pressed="false"]').trigger('click')
  await flushPromises()

  await wrapper.get('#invoice-patient-search').setValue(' Jan Jansen ')
  await wrapper.get('#invoice-status-filter').trigger('click')
  const option = wrapper.findAll('[role="option"]').find((item) => item.text() === 'Betaald')
  if (!option) throw new Error('Expected the paid invoice filter.')
  await option.trigger('click')
  await wrapper.get('form').trigger('submit')
  await flushPromises()

  expect(invoiceService.getOverview).toHaveBeenLastCalledWith({
    page: 1,
    sent: true,
    search: 'Jan Jansen',
    status: 'Paid',
  })
  expect(wrapper.text()).toContain('Geen patiëntnota’s met deze filters.')
  wrapper.unmount()
})

it.each([
  { invoiceAmount: 60, limit: 6_000, label: '6.000', installment: '0,01' },
  { invoiceAmount: 400, limit: 20_000, label: '20.000', installment: '0,02' },
])(
  'shows and accepts the highest exact installment count for €$invoiceAmount',
  async ({ invoiceAmount, limit, label, installment }) => {
    vi.mocked(invoiceService.getPaymentPlan).mockResolvedValue(null)
    const wrapper = mount(PaymentPlanDialog, {
      props: { invoiceId: draft.id, patientName: draft.patientName, invoiceAmount },
    })
    await flushPromises()
    const count = wrapper.get<HTMLInputElement>('input[inputmode="numeric"]')
    const amount = wrapper.get<HTMLInputElement>('input[inputmode="decimal"]')
    await count.setValue(String(limit + 1))
    expect(wrapper.get('[role="alert"]').text()).toContain(`maximaal ${label} termijnen`)

    await count.setValue(String(limit))
    expect(wrapper.find('[role="alert"]').exists()).toBe(false)
    expect(amount.element.value).toBe(installment)
    wrapper.unmount()
  },
)
