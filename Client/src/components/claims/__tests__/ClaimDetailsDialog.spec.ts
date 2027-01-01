import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest'
import { mount, flushPromises } from '@vue/test-utils'
import { defineComponent, ref } from 'vue'
import ClaimDetailsDialog from '@/components/claims/ClaimDetailsDialog.vue'
import { claimService } from '@/services/claimService'
import { Feature, features } from '@/features'
import { ClaimStatus, ClaimLineStatus, type ClaimDetails } from '@/types/claim'

vi.mock('@/services/claimService', () => ({
  claimService: {
    getClaimDetails: vi.fn<(id: number) => Promise<ClaimDetails>>(),
    updateClaimStatus: vi.fn<(id: number, status: ClaimStatus) => Promise<void>>(),
    updateAmount: vi.fn<(claimId: number, lineId: number, amount: number) => Promise<void>>(),
    resubmit: vi.fn<(claimId: number, policyNumber: string) => Promise<void>>(),
    handleManually: vi.fn<(claimId: number) => Promise<void>>(),
    preparePatientInvoice: vi.fn<(lineId: number, confirmedAmount: number) => Promise<void>>(),
  },
}))

const mockClaim: ClaimDetails = {
  id: 42,
  patientName: 'Jan Jansen',
  policyNumber: 'POL-12345',
  status: ClaimStatus.ToReview,
  reviewedByName: null,
  createdAt: '2026-05-01T10:00:00Z',
  submittedAt: null,
  lastModifiedAt: '2026-05-01T10:00:00Z',
  outcomeSummary: null,
  canResubmit: false,
  canHandleManually: false,
  claimLines: [
    {
      id: 101,
      treatmentDescription: 'Consult specialist',
      treatmentCode: 'DBC-001',
      appointmentStartTime: '2026-05-01T09:00:00Z',
      appointmentEndTime: '2026-05-01T09:30:00Z',
      submittedAmount: 150,
      reimbursedAmount: null,
      status: ClaimLineStatus.Pending,
      rejectionReason: null,
      canBeCorrected: false,
      canPreparePatientInvoice: false,
      submissionCount: 0,
      submittedAt: null,
    },
  ],
}

describe('ClaimDetailsDialog', () => {
  beforeEach(() => {
    vi.mocked(claimService.getClaimDetails).mockResolvedValue(structuredClone(mockClaim))

    HTMLDialogElement.prototype.showModal = vi.fn<() => void>(function (this: HTMLDialogElement) {
      this.setAttribute('open', '')
    })
    HTMLDialogElement.prototype.close = vi.fn<() => void>(function (this: HTMLDialogElement) {
      this.removeAttribute('open')
    })
  })

  afterEach(() => {
    vi.clearAllMocks()
    document.body.innerHTML = ''
  })

  it('only prepares an eligible patient invoice after confirming the displayed amount', async () => {
    const claim = structuredClone(mockClaim)
    claim.status = ClaimStatus.Processed
    const [line] = claim.claimLines
    if (!line) throw new Error('Expected a claim line in the fixture.')
    claim.claimLines.push({
      ...line,
      id: 102,
      status: ClaimLineStatus.Rejected,
      reimbursedAmount: 0,
      rejectionReason: 'Polisvoorwaarde',
      canPreparePatientInvoice: true,
    })
    vi.mocked(claimService.getClaimDetails).mockResolvedValue(claim)
    vi.mocked(claimService.preparePatientInvoice).mockResolvedValue(undefined)
    const wrapper = mount(ClaimDetailsDialog, { props: { claimId: 42 }, attachTo: document.body })
    await flushPromises()

    expect(wrapper.find('[data-testid="claim-details-prepare-invoice-101"]').exists()).toBe(false)
    const button = wrapper.get('[data-testid="claim-details-prepare-invoice-102"]')
    await button.trigger('click')
    expect(wrapper.get('[data-testid="claim-invoice-confirm"]').text()).toContain('150,00')
    await wrapper.get('[data-testid="claim-invoice-confirm-cancel"]').trigger('click')
    expect(claimService.preparePatientInvoice).not.toHaveBeenCalled()

    await button.trigger('click')
    await wrapper.get('[data-testid="claim-invoice-confirm-confirm"]').trigger('click')
    await flushPromises()
    expect(claimService.preparePatientInvoice).toHaveBeenCalledExactlyOnceWith(102, 150)
    expect(wrapper.find('[data-testid="claim-details-prepare-invoice-102"]').exists()).toBe(false)
    expect(wrapper.text()).toContain('Conceptnota staat klaar bij Patiëntnota’s.')
    wrapper.unmount()
  })

  it('opens native dialog with showModal and closes on Escape', async () => {
    const wrapper = mount(ClaimDetailsDialog, {
      props: { claimId: 42 },
      attachTo: document.body,
    })

    await flushPromises()

    const dialog = wrapper.find<HTMLDialogElement>('[data-testid="claim-details-dialog"]')
    expect(dialog.element.tagName).toBe('DIALOG')
    expect(HTMLDialogElement.prototype.showModal).toHaveBeenCalledTimes(1)
    expect(dialog.element.hasAttribute('open')).toBe(true)

    await dialog.trigger('cancel')
    await flushPromises()

    expect(HTMLDialogElement.prototype.close).toHaveBeenCalledTimes(1)
    expect(wrapper.emitted('close')).toBeTruthy()
    wrapper.unmount()
  })

  it('keeps Tab focus inside the dialog when tabbing past the last control', async () => {
    const wrapper = mount(ClaimDetailsDialog, {
      props: { claimId: 42 },
      attachTo: document.body,
    })

    await flushPromises()

    const dialog = wrapper.find<HTMLDialogElement>('[data-testid="claim-details-dialog"]')
    const closeBtn = wrapper.find<HTMLButtonElement>('[data-testid="claim-dialog-close"]').element
    const footerCloseBtn = wrapper.find<HTMLButtonElement>(
      '[data-testid="claim-details-footer-close"]',
    ).element

    footerCloseBtn.focus()
    expect(document.activeElement).toBe(footerCloseBtn)

    await dialog.trigger('keydown', { key: 'Tab' })
    expect(document.activeElement).toBe(closeBtn)

    wrapper.unmount()
  })

  it('returns focus to the triggering claim line button after closing', async () => {
    const Host = defineComponent({
      components: { ClaimDetailsDialog },
      setup() {
        const isOpen = ref(false)
        return { isOpen }
      },
      template: `
        <div>
          <button
            type="button"
            data-testid="trigger-claim-line-101"
            @click="isOpen = true"
          >
            Open declaratie #42
          </button>
          <ClaimDetailsDialog
            v-if="isOpen"
            :claim-id="42"
            @close="isOpen = false"
          />
        </div>
      `,
    })

    const wrapper = mount(Host, { attachTo: document.body })
    const triggerBtn = wrapper.find<HTMLButtonElement>(
      '[data-testid="trigger-claim-line-101"]',
    ).element

    triggerBtn.focus()
    triggerBtn.click()
    await flushPromises()

    const closeBtn = wrapper.find<HTMLButtonElement>('[data-testid="claim-dialog-close"]')
    expect(document.activeElement).toBe(closeBtn.element)

    await closeBtn.trigger('click')
    await flushPromises()

    expect(wrapper.find('[data-testid="claim-details-dialog"]').exists()).toBe(false)
    expect(document.activeElement).toBe(triggerBtn)

    wrapper.unmount()
  })

  describe('rejected claim (DEC-02)', () => {
    const rejectedClaim = (overrides: Partial<ClaimDetails> = {}): ClaimDetails => {
      const claim = structuredClone(mockClaim)
      claim.status = ClaimStatus.Processed
      claim.submittedAt = '2026-05-02T10:00:00Z'
      claim.canResubmit = true
      claim.canHandleManually = true
      claim.claimLines[0] = {
        ...claim.claimLines[0]!,
        status: ClaimLineStatus.Rejected,
        reimbursedAmount: 0,
        rejectionReason: 'Het polisnummer is ongeldig of onbekend bij de zorgverzekeraar.',
        canBeCorrected: true,
        submissionCount: 1,
      }
      return { ...claim, ...overrides }
    }

    beforeEach(() => {
      features[Feature.ClaimsSubmit] = true
    })

    afterEach(() => {
      features[Feature.ClaimsSubmit] = false
    })

    it('shows the reason in plain text with the submitted and reimbursed amount (AC-DEC-02_1)', async () => {
      vi.mocked(claimService.getClaimDetails).mockResolvedValue(rejectedClaim())

      const wrapper = mount(ClaimDetailsDialog, { props: { claimId: 42 }, attachTo: document.body })
      await flushPromises()

      expect(wrapper.find('[data-testid="claim-details-rejection-reason-101"]').text()).toBe(
        'Het polisnummer is ongeldig of onbekend bij de zorgverzekeraar.',
      )
      expect(wrapper.find('[data-testid="claim-details-submitted-amount-101"]').text()).toContain(
        '150',
      )
      expect(wrapper.find('[data-testid="claim-details-reimbursed-amount-101"]').text()).toContain(
        '0',
      )
      wrapper.unmount()
    })

    it('shows what the insurer did with the lines in one sentence', async () => {
      vi.mocked(claimService.getClaimDetails).mockResolvedValue(
        rejectedClaim({ outcomeSummary: '0 van 1 behandeling volledig vergoed, 1 afgewezen' }),
      )

      const wrapper = mount(ClaimDetailsDialog, { props: { claimId: 42 }, attachTo: document.body })
      await flushPromises()

      expect(wrapper.find('[data-testid="claim-details-outcome-summary"]').text()).toBe(
        '0 van 1 behandeling volledig vergoed, 1 afgewezen',
      )
      wrapper.unmount()
    })

    it('shows the reason of a partly reimbursed line too', async () => {
      const claim = rejectedClaim()
      claim.claimLines[0]!.status = ClaimLineStatus.PartiallyReimbursed
      claim.claimLines[0]!.reimbursedAmount = 100
      vi.mocked(claimService.getClaimDetails).mockResolvedValue(claim)

      const wrapper = mount(ClaimDetailsDialog, { props: { claimId: 42 }, attachTo: document.body })
      await flushPromises()

      expect(wrapper.find('[data-testid="claim-details-rejection-reason-101"]').exists()).toBe(true)
      wrapper.unmount()
    })

    it('sends the claim again with the corrected policy number (AC-DEC-02_2)', async () => {
      vi.mocked(claimService.getClaimDetails)
        .mockResolvedValueOnce(rejectedClaim())
        .mockResolvedValueOnce({
          ...rejectedClaim(),
          status: ClaimStatus.Submitted,
          canResubmit: false,
          canHandleManually: false,
        })
      vi.mocked(claimService.resubmit).mockResolvedValue()

      const wrapper = mount(ClaimDetailsDialog, { props: { claimId: 42 }, attachTo: document.body })
      await flushPromises()

      await wrapper
        .find('[data-testid="claim-details-policy-number-input"] input')
        .setValue(' POL-OK ')
      await wrapper.find('[data-testid="claim-details-resubmit"]').trigger('click')
      await flushPromises()

      expect(claimService.resubmit).toHaveBeenCalledWith(42, 'POL-OK')
      expect(wrapper.emitted('changed')).toBeTruthy()
      expect(wrapper.find('[data-testid="claim-details-correction"]').exists()).toBe(false)
      expect(wrapper.find('[data-testid="claim-details-status"]').text()).toContain('Ingediend')
      wrapper.unmount()
    })

    it('does not send an empty policy number', async () => {
      vi.mocked(claimService.getClaimDetails).mockResolvedValue(rejectedClaim())

      const wrapper = mount(ClaimDetailsDialog, { props: { claimId: 42 }, attachTo: document.body })
      await flushPromises()

      await wrapper.find('[data-testid="claim-details-resubmit"]').trigger('click')
      await flushPromises()

      expect(claimService.resubmit).not.toHaveBeenCalled()
      expect(wrapper.text()).toContain('Vul het verbeterde polisnummer in.')
      wrapper.unmount()
    })

    it('offers only manual handling when the claim cannot be sent again (AC-DEC-02_3)', async () => {
      vi.mocked(claimService.getClaimDetails)
        .mockResolvedValueOnce(rejectedClaim({ canResubmit: false }))
        .mockResolvedValueOnce({
          ...rejectedClaim({ canResubmit: false }),
          status: ClaimStatus.HandledManually,
          canHandleManually: false,
        })
      vi.mocked(claimService.handleManually).mockResolvedValue()

      const wrapper = mount(ClaimDetailsDialog, { props: { claimId: 42 }, attachTo: document.body })
      await flushPromises()

      expect(wrapper.find('[data-testid="claim-details-resubmit"]').exists()).toBe(false)
      expect(wrapper.find('[data-testid="claim-details-not-correctable"]').exists()).toBe(true)

      await wrapper.find('[data-testid="claim-details-handle-manually"]').trigger('click')
      await flushPromises()

      expect(claimService.handleManually).toHaveBeenCalledWith(42)
      expect(wrapper.emitted('changed')).toBeTruthy()
      expect(wrapper.find('[data-testid="claim-details-status"]').text()).toContain('Handmatig')
      wrapper.unmount()
    })
  })
})
