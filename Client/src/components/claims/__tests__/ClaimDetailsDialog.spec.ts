import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest'
import { mount, flushPromises } from '@vue/test-utils'
import { defineComponent, ref } from 'vue'
import ClaimDetailsDialog from '@/components/claims/ClaimDetailsDialog.vue'
import { claimService } from '@/services/claimService'
import { ClaimStatus, ClaimLineStatus, type ClaimDetails } from '@/types/claim'

vi.mock('@/services/claimService', () => ({
  claimService: {
    getClaimDetails: vi.fn<(id: number) => Promise<ClaimDetails>>(),
    updateClaimStatus: vi.fn<(id: number, status: ClaimStatus) => Promise<void>>(),
    updateAmount: vi.fn<(claimId: number, lineId: number, amount: number) => Promise<void>>(),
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
})
