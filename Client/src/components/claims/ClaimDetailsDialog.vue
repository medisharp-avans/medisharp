<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch, nextTick } from 'vue'
import { messageOf } from '@/composables/api/types'
import { useToastOnChange } from '@/composables/general/useToastOnChange'
import { Feature, isFeatureEnabled } from '@/features'
import { claimService } from '@/services/claimService'
import { formatTime, formatDate, formatDateTime } from '@/utils/dateFormat'
import {
  ClaimStatus,
  claimLineStatusLabels,
  claimLineStatusClasses,
  type ClaimDetails,
  type ClaimLineDetails,
} from '@/types/claim'
import BaseButton from '../elements/BaseButton.vue'
import BaseInput from '../elements/BaseInput.vue'
import ConfirmDialog from '../elements/ConfirmDialog.vue'
import ClaimStatusBadge from '@/components/claims/ClaimStatusBadge.vue'
import { formatAmount } from '@/utils/numberformat'
import { HugeiconsIcon } from '@hugeicons/vue'
import { Cancel01Icon, PencilEdit01Icon } from '@hugeicons/core-free-icons'

const props = defineProps<{
  claimId: number
}>()

const emit = defineEmits<{
  close: []
  'update:status': [claimId: number, status: ClaimStatus, reviewedByName?: string]
  'update:amount': [claimId: number, amount: number]
  /** The claim was sent again or handled by hand, so the overview has to be reloaded. */
  changed: []
}>()

const dialogRef = ref<HTMLDialogElement | null>(null)
const closeButtonRef = ref<HTMLButtonElement | null>(null)
// Kept outside the template ref system: a ref inside v-for would become an array
let amountInput: HTMLInputElement | null = null
function setAmountInput(el: unknown) {
  amountInput = el as HTMLInputElement | null
}
const amountButtonRefs = new Map<number, HTMLButtonElement>()
const previousActiveElement = ref<HTMLElement | null>(null)

const claim = ref<ClaimDetails | null>(null)
const loading = ref(true)
const error = ref(false)
useToastOnChange(
  () =>
    error.value
      ? 'De declaratiegegevens konden niet worden geladen. Probeer het later opnieuw.'
      : null,
  'error',
  { testId: 'claim-details-error' },
)

const updatingStatus = ref(false)
const statusUpdateError = ref('')
useToastOnChange(statusUpdateError, 'error', { testId: 'claim-details-update-error' })

// Correct the policy number and send a rejected claim again, or handle it by hand.
const canResubmitClaims = isFeatureEnabled(Feature.ClaimsSubmit)
const correctedPolicyNumber = ref('')
const policyNumberError = ref('')
const resubmitting = ref(false)
const handlingManually = ref(false)
const correctionError = ref('')
useToastOnChange(correctionError, 'error', { testId: 'claim-details-correction-error' })

const amountUpdateError = ref('')
const updatingAmount = ref(false)

const editingAmountLineId = ref<number | null>(null)
const editedAmount = ref<number | null>(null)
const invoiceLine = ref<ClaimLineDetails | null>(null)
const preparingInvoice = ref(false)
const invoiceError = ref('')
const preparedInvoiceLineIds = ref(new Set<number>())

function openInvoiceConfirmation(line: ClaimLineDetails) {
  invoiceError.value = ''
  invoiceLine.value = line
}

async function preparePatientInvoice() {
  const line = invoiceLine.value
  if (!line || preparingInvoice.value) return

  preparingInvoice.value = true
  invoiceError.value = ''
  try {
    await claimService.preparePatientInvoice(line.id, line.submittedAmount)
  } catch (error) {
    invoiceError.value = messageOf(error)
    return
  } finally {
    preparingInvoice.value = false
  }

  preparedInvoiceLineIds.value.add(line.id)
  invoiceLine.value = null
  await nextTick()
  await nextTick()
  closeButtonRef.value?.focus()
}

const nextStatus = computed<ClaimStatus | null>(() => {
  if (claim.value?.status === ClaimStatus.ToReview) {
    return ClaimStatus.ReadyToSend
  }

  if (claim.value?.status === ClaimStatus.ReadyToSend) {
    return ClaimStatus.ToReview
  }

  return null
})

const nextStatusLabel = computed(() => {
  if (nextStatus.value === ClaimStatus.ReadyToSend) {
    return 'Klaarzetten om te versturen'
  }

  if (nextStatus.value === ClaimStatus.ToReview) {
    return 'Terugzetten naar te controleren'
  }

  return ''
})

async function updateStatus() {
  if (!claim.value || nextStatus.value === null || updatingStatus.value) {
    return
  }

  const claimId = claim.value.id
  const status = nextStatus.value

  updatingStatus.value = true
  statusUpdateError.value = ''

  try {
    const updatedBy = await claimService.updateClaimStatus(claimId, status)

    const isToReview = status === ClaimStatus.ToReview

    claim.value = {
      ...claim.value,
      status,
      reviewedByName: isToReview ? 'Nog niet gecontroleerd' : updatedBy,
      lastModifiedAt: new Date().toISOString(),
    }

    emit('update:status', claimId, status, isToReview ? '' : updatedBy)
  } catch {
    statusUpdateError.value = 'De status kon niet worden bijgewerkt. Probeer het opnieuw.'
  } finally {
    updatingStatus.value = false
  }
}

async function resubmit() {
  if (!claim.value || resubmitting.value || handlingManually.value) return

  const policyNumber = correctedPolicyNumber.value.trim()
  if (!policyNumber) {
    policyNumberError.value = 'Vul het verbeterde polisnummer in.'
    return
  }

  resubmitting.value = true
  policyNumberError.value = ''
  correctionError.value = ''

  try {
    await claimService.resubmit(claim.value.id, policyNumber)
    correctedPolicyNumber.value = ''
    claim.value = await claimService.getClaimDetails(claim.value.id)
    emit('changed')
  } catch (err) {
    correctionError.value = messageOf(err)
  } finally {
    resubmitting.value = false
  }
}

async function handleManually() {
  if (!claim.value || resubmitting.value || handlingManually.value) return

  handlingManually.value = true
  correctionError.value = ''

  try {
    await claimService.handleManually(claim.value.id)
    claim.value = await claimService.getClaimDetails(claim.value.id)
    emit('changed')
  } catch (err) {
    correctionError.value = messageOf(err)
  } finally {
    handlingManually.value = false
  }
}

function startEditingAmount(claimLineId: number) {
  if (updatingAmount.value || !claim.value) return

  const claimLine = claim.value.claimLines.find((line) => line.id === claimLineId)
  if (!claimLine) return

  editingAmountLineId.value = claimLineId
  editedAmount.value = claimLine.submittedAmount
  amountUpdateError.value = ''

  nextTick(() => {
    amountInput?.focus()
    amountInput?.select()
  })
}

/** Puts the focus back on the amount after editing, so keyboard users do not lose their place. */
function focusAmountButton(claimLineId: number) {
  nextTick(() => amountButtonRefs.get(claimLineId)?.focus())
}

function cancelEditingAmount() {
  if (updatingAmount.value || editingAmountLineId.value === null) return

  const claimLineId = editingAmountLineId.value
  editingAmountLineId.value = null
  editedAmount.value = null
  amountUpdateError.value = ''
  focusAmountButton(claimLineId)
}

/** Leaving the field saves a changed amount and silently drops an unchanged one. */
function handleAmountBlur(claimLineId: number) {
  if (updatingAmount.value || editingAmountLineId.value !== claimLineId) return

  const claimLine = claim.value?.claimLines.find((line) => line.id === claimLineId)
  if (claimLine && editedAmount.value === claimLine.submittedAmount) {
    cancelEditingAmount()
    return
  }

  updateAmount(claimLineId)
}

async function updateAmount(claimLineId: number) {
  if (!claim.value || updatingAmount.value || editingAmountLineId.value !== claimLineId) return

  const claimLine = claim.value.claimLines.find((line) => line.id === claimLineId)
  const newAmount = editedAmount.value

  if (!claimLine || newAmount === null || !Number.isFinite(newAmount) || newAmount <= 0) {
    amountUpdateError.value = 'Vul een geldig bedrag in.'
    return
  }

  const oldAmount = claimLine.submittedAmount
  const difference = Number((newAmount - oldAmount).toFixed(2))

  if (difference === 0) {
    cancelEditingAmount()
    return
  }

  updatingAmount.value = true
  amountUpdateError.value = ''

  try {
    await claimService.updateAmount(claimLineId, newAmount)

    claimLine.submittedAmount = newAmount

    emit('update:amount', claim.value.id, difference)

    editingAmountLineId.value = null
    editedAmount.value = null
    focusAmountButton(claimLineId)

    claim.value.lastModifiedAt = new Date().toISOString()
  } catch {
    amountUpdateError.value = 'Het bedrag kon niet worden bijgewerkt. Probeer het opnieuw.'
  } finally {
    updatingAmount.value = false
  }
}

function openNativeModal() {
  const dialog = dialogRef.value
  if (dialog && !dialog.open && typeof dialog.showModal === 'function') {
    dialog.showModal()
  }
}

function closeNativeModal() {
  const dialog = dialogRef.value
  if (dialog?.open && typeof dialog.close === 'function') {
    dialog.close()
  }
}

/** Escape cancels a running amount edit first; only without an edit it closes the dialog. */
function handleDialogCancel() {
  if (editingAmountLineId.value !== null) {
    cancelEditingAmount()
    return
  }
  closeDialog()
}

function closeDialog() {
  closeNativeModal()
  emit('close')
  nextTick(() => {
    previousActiveElement.value?.focus()
  })
}

function handleDialogClick(event: MouseEvent) {
  if (event.target === dialogRef.value) {
    closeDialog()
  }
}

function isFocusableVisible(el: HTMLElement): boolean {
  if (el.closest('[hidden], [inert]')) return false
  const style = window.getComputedStyle(el)
  return style.display !== 'none' && style.visibility !== 'hidden'
}

function handleDialogKeydown(event: KeyboardEvent) {
  if (event.key !== 'Tab' || !dialogRef.value) return

  const focusable = Array.from(
    dialogRef.value.querySelectorAll<HTMLElement>(
      'button:not([disabled]), [href], input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])',
    ),
  ).filter(isFocusableVisible)

  if (focusable.length === 0) return

  const first = focusable[0]
  const last = focusable[focusable.length - 1]
  const active = document.activeElement as HTMLElement | null

  if (!first || !last) return

  if (event.shiftKey && (!active || active === first || !dialogRef.value.contains(active))) {
    event.preventDefault()
    last.focus()
  } else if (!event.shiftKey && (!active || active === last || !dialogRef.value.contains(active))) {
    event.preventDefault()
    first.focus()
  }
}

watch(loading, async (isLoading) => {
  if (!isLoading && claim.value) {
    await nextTick()
    closeButtonRef.value?.focus()
  }
})

onMounted(async () => {
  previousActiveElement.value = document.activeElement as HTMLElement | null
  openNativeModal()

  try {
    claim.value = await claimService.getClaimDetails(props.claimId)
  } catch {
    error.value = true
  } finally {
    loading.value = false
  }
})

onBeforeUnmount(() => {
  closeNativeModal()
})
</script>

<template>
  <dialog
    ref="dialogRef"
    :aria-labelledby="`claim-dialog-title-${claimId}`"
    class="m-auto max-h-[95vh] w-full max-w-5xl rounded-xl border border-gray-300 bg-white p-0 text-gray-900 shadow-lg backdrop:bg-black/50"
    data-testid="claim-details-dialog"
    @cancel.prevent="handleDialogCancel"
    @click="handleDialogClick"
    @keydown="handleDialogKeydown"
  >
    <div class="flex max-h-[90vh] flex-col">
      <header class="flex items-center justify-between border-b border-gray-200 px-6 py-4">
        <h2 :id="`claim-dialog-title-${claimId}`" class="text-xl font-bold text-gray-900">
          Declaratie #{{ claimId }}
        </h2>
        <button
          ref="closeButtonRef"
          type="button"
          class="cursor-pointer rounded-lg p-2 text-gray-500 hover:bg-gray-100 hover:text-gray-900 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600"
          aria-label="Declaratie sluiten"
          data-testid="claim-dialog-close"
          @click="closeDialog"
        >
          <HugeiconsIcon :icon="Cancel01Icon" :size="20" aria-hidden="true" />
        </button>
      </header>

      <div class="overflow-y-auto p-6">
        <p
          v-if="loading"
          class="py-8 text-center text-gray-600"
          data-testid="claim-details-loading"
        >
          Declaratiegegevens worden geladen...
        </p>

        <!-- The error itself is shown as a toast. -->
        <template v-else-if="error"></template>

        <template v-else-if="claim">
          <div class="grid grid-cols-1 gap-6 sm:grid-cols-2 lg:grid-cols-3">
            <div>
              <p class="text-sm text-gray-500">Patiënt</p>
              <p class="font-semibold text-gray-900" data-testid="claim-details-patient-name">
                {{ claim.patientName }}
              </p>
            </div>
            <div>
              <p class="text-sm text-gray-500">Polisnummer</p>
              <p class="font-semibold text-gray-900" data-testid="claim-details-policy-number">
                {{ claim.policyNumber }}
              </p>
            </div>

            <div>
              <p class="text-sm text-gray-500">Status</p>
              <div class="mt-1 flex flex-wrap items-center gap-3">
                <ClaimStatusBadge :status="claim.status" data-testid="claim-details-status" />
                <BaseButton
                  v-if="nextStatus !== null"
                  variant="secondary"
                  :disabled="updatingStatus"
                  @click="updateStatus"
                >
                  {{ updatingStatus ? 'Bezig...' : nextStatusLabel }}
                </BaseButton>
              </div>
            </div>
            <div>
              <p class="text-sm text-gray-500">Aangemaakt op</p>
              <p class="font-medium">{{ formatDateTime(claim.createdAt) }}</p>
            </div>
            <div>
              <p class="text-sm text-gray-500">Verzonden op</p>
              <p class="font-medium" data-testid="claim-details-submitted-at">
                {{ formatDate(claim.submittedAt ?? '') }}
              </p>
            </div>
            <div>
              <p class="text-sm text-gray-500">Laatst gewijzigd</p>
              <p class="font-medium" data-testid="claim-details-last-modified-at">
                {{ formatDateTime(claim.lastModifiedAt) }}
              </p>
            </div>

            <div class="sm:col-span-2 lg:col-span-3">
              <p class="text-sm text-gray-500">Gecontroleerd door</p>
              <p class="font-medium" data-testid="claim-details-reviewed-by">
                {{ claim.reviewedByName ?? 'Nog niet gecontroleerd' }}
              </p>
            </div>
          </div>

          <p
            v-if="claim.outcomeSummary"
            class="mt-6 rounded-lg bg-gray-50 px-4 py-3 text-sm font-medium text-gray-900"
            data-testid="claim-details-outcome-summary"
          >
            {{ claim.outcomeSummary }}
          </p>

          <div class="mt-8">
            <h3
              class="mb-4 text-lg font-semibold text-gray-900"
              data-testid="claim-details-count-lines"
            >
              Behandelingen ({{ claim.claimLines.length }})
            </h3>
            <div
              v-if="claim.claimLines.length === 0"
              class="rounded-xl bg-gray-50 p-6 text-center text-gray-600"
              data-testid="claim-details-empty-lines"
            >
              Deze declaratie bevat nog geen behandelingen.
            </div>
            <div v-else class="overflow-x-auto rounded-xl border border-gray-200">
              <table
                class="w-full min-w-212.5 text-left text-sm"
                data-testid="claim-details-lines-table"
              >
                <thead class="bg-gray-50 text-gray-700">
                  <tr>
                    <th scope="col" class="px-4 py-3">Behandeling</th>
                    <th scope="col" class="px-4 py-3">Datum</th>
                    <th scope="col" class="px-4 py-3 text-right">Ingediend</th>
                    <th scope="col" class="px-4 py-3 text-right">Vergoed</th>
                    <th scope="col" class="px-4 py-3">Status</th>
                  </tr>
                </thead>
                <tbody>
                  <tr
                    v-for="line in claim.claimLines"
                    :key="line.id"
                    :data-testid="`claim-details-line-${line.id}`"
                    class="border-t border-gray-200"
                  >
                    <td class="px-4 py-3">
                      <p class="font-medium text-gray-900">
                        {{ line.treatmentDescription }}
                      </p>
                      <p class="text-xs text-gray-500">
                        {{ line.treatmentCode }}
                      </p>
                    </td>
                    <td class="whitespace-nowrap px-4 py-3">
                      {{ formatDate(line.appointmentStartTime) }}
                      <p class="text-xs text-gray-500">
                        {{ formatTime(line.appointmentStartTime) }} -
                        {{ formatTime(line.appointmentEndTime) }}
                      </p>
                    </td>
                    <td class="whitespace-nowrap px-4 py-3 text-right tabular-nums">
                      <!-- Fixed box: the amount, the button and the input are equally big, so nothing moves while editing -->
                      <div class="relative ml-auto h-9 w-32">
                        <input
                          v-if="editingAmountLineId === line.id"
                          :ref="setAmountInput"
                          v-model.number="editedAmount"
                          type="number"
                          min="0.01"
                          step="0.01"
                          inputmode="decimal"
                          enterkeyhint="done"
                          aria-label="Nieuw ingediend bedrag"
                          :data-testid="`claim-details-amount-input-${line.id}`"
                          class="h-9 w-full appearance-none rounded-lg border border-blue-600 bg-white px-2 text-right tabular-nums focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600 disabled:bg-gray-100 [&::-webkit-inner-spin-button]:appearance-none [&::-webkit-outer-spin-button]:appearance-none"
                          :disabled="updatingAmount"
                          @keydown.enter.prevent="updateAmount(line.id)"
                          @keydown.esc.prevent.stop="cancelEditingAmount"
                          @focus="($event.target as HTMLInputElement).select()"
                          @blur="handleAmountBlur(line.id)"
                        />

                        <button
                          v-else-if="
                            claim.status !== ClaimStatus.Processed &&
                            claim.status !== ClaimStatus.ReadyToSend
                          "
                          :ref="
                            (el) =>
                              el
                                ? amountButtonRefs.set(line.id, el as HTMLButtonElement)
                                : amountButtonRefs.delete(line.id)
                          "
                          type="button"
                          class="group flex h-9 w-full cursor-text items-center justify-end gap-2 rounded-lg border border-transparent px-2 hover:border-gray-300 hover:bg-gray-50 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600"
                          :aria-label="`${formatAmount(line.submittedAmount)}, bedrag aanpassen voor ${line.treatmentDescription}`"
                          :data-testid="`claim-details-amount-edit-${line.id}`"
                          title="Klik om het bedrag aan te passen"
                          @click="startEditingAmount(line.id)"
                        >
                          <HugeiconsIcon
                            :icon="PencilEdit01Icon"
                            :size="14"
                            class="text-gray-600 opacity-0 group-hover:opacity-100 group-focus-visible:opacity-100"
                            aria-hidden="true"
                          />
                          <span :data-testid="`claim-details-submitted-amount-${line.id}`">{{
                            formatAmount(line.submittedAmount)
                          }}</span>
                        </button>

                        <span
                          v-else
                          class="flex h-9 items-center justify-end px-2"
                          :data-testid="`claim-details-submitted-amount-${line.id}`"
                          >{{ formatAmount(line.submittedAmount) }}</span
                        >
                      </div>
                    </td>
                    <td
                      class="whitespace-nowrap px-4 py-3 text-right tabular-nums"
                      :data-testid="`claim-details-reimbursed-amount-${line.id}`"
                    >
                      {{
                        line.reimbursedAmount !== null ? formatAmount(line.reimbursedAmount) : '—'
                      }}
                    </td>
                    <td class="px-4 py-3">
                      <span
                        class="inline-flex whitespace-nowrap rounded-full border px-2.5 py-1 text-xs font-medium"
                        :class="claimLineStatusClasses[line.status]"
                        :data-testid="`claim-details-line-status-${line.id}`"
                      >
                        {{ claimLineStatusLabels[line.status] }}
                      </span>

                      <p
                        v-if="line.rejectionReason"
                        class="mt-1 max-w-64 text-xs text-red-700"
                        :data-testid="`claim-details-rejection-reason-${line.id}`"
                      >
                        {{ line.rejectionReason }}
                      </p>
                      <p
                        v-if="preparedInvoiceLineIds.has(line.id)"
                        role="status"
                        class="mt-2 text-sm text-green-800"
                      >
                        Conceptnota staat klaar bij Patiëntnota’s.
                      </p>
                      <BaseButton
                        v-else-if="line.canPreparePatientInvoice"
                        variant="secondary"
                        class="mt-2"
                        :disabled="updatingAmount || resubmitting || handlingManually"
                        :data-testid="`claim-details-prepare-invoice-${line.id}`"
                        @click="openInvoiceConfirmation(line)"
                      >
                        Patiëntnota klaarzetten
                      </BaseButton>
                    </td>
                  </tr>
                </tbody>
              </table>
            </div>
            <!-- What the server decided is possible for a claim the insurer did not (fully) reimburse. -->
            <section
              v-if="claim.canResubmit || claim.canHandleManually"
              class="mt-6 rounded-xl border border-gray-200 bg-gray-50 p-4"
              aria-labelledby="claim-correction-title"
              data-testid="claim-details-correction"
            >
              <h3 id="claim-correction-title" class="text-lg font-semibold text-gray-900">
                Declaratie niet (volledig) vergoed
              </h3>

              <div v-if="claim.canHandleManually" class="mt-3">
                <BaseButton
                  variant="secondary"
                  :disabled="resubmitting || handlingManually"
                  data-testid="claim-details-handle-manually"
                  @click="handleManually"
                >
                  {{ handlingManually ? 'Bezig...' : 'Handmatig afhandelen' }}
                </BaseButton>
              </div>

              <form
                v-if="claim.canResubmit && canResubmitClaims"
                class="mt-5 flex flex-col gap-3 sm:max-w-md"
                novalidate
                @submit.prevent="resubmit"
              >
                <BaseInput
                  v-model="correctedPolicyNumber"
                  label="Verbeterd polisnummer"
                  :hint="`Het afgewezen polisnummer was ${claim.policyNumber}.`"
                  :maxlength="100"
                  :error="policyNumberError"
                  :disabled="resubmitting"
                  data-testid="claim-details-policy-number-input"
                />
                <div>
                  <BaseButton
                    type="submit"
                    :disabled="resubmitting || handlingManually"
                    data-testid="claim-details-resubmit"
                  >
                    {{ resubmitting ? 'Bezig...' : 'Opnieuw indienen' }}
                  </BaseButton>
                </div>
              </form>

              <p
                v-else
                class="mt-4 text-sm text-gray-700"
                data-testid="claim-details-not-correctable"
              >
                Deze declaratie kan niet (meer) opnieuw worden ingediend, bijvoorbeeld omdat het
                maximum is bereikt, de polisvoorwaarden de behandeling niet dekken, of de declaratie
                al eerder opnieuw is ingediend.
              </p>
            </section>
            <!-- Reserved height, so the table does not jump when an error appears -->
            <div class="mt-2 min-h-6">
              <p
                v-if="amountUpdateError"
                role="alert"
                class="text-base text-red-700"
                data-testid="claim-details-amount-error"
              >
                {{ amountUpdateError }}
              </p>
            </div>
          </div>
        </template>
      </div>

      <footer class="flex justify-end border-t border-gray-200 px-6 py-4">
        <BaseButton
          variant="secondary"
          @click="closeDialog"
          data-testid="claim-details-footer-close"
        >
          Sluiten
        </BaseButton>
      </footer>
    </div>
  </dialog>

  <ConfirmDialog
    :open="invoiceLine !== null"
    title="Patiëntnota klaarzetten"
    confirm-label="Bedrag bevestigen"
    cancel-label="Annuleren"
    :loading="preparingInvoice"
    testid="claim-invoice-confirm"
    @confirm="preparePatientInvoice"
    @cancel="invoiceLine = null"
  >
    <p v-if="invoiceLine">
      Zet een conceptnota van <strong>{{ formatAmount(invoiceLine.submittedAmount) }}</strong> klaar
      voor {{ invoiceLine.treatmentDescription }}. Je kunt de nota daarna versturen vanuit
      Patiëntnota’s.
    </p>
    <p v-if="invoiceError" role="alert" class="text-red-700">{{ invoiceError }}</p>
  </ConfirmDialog>
</template>
