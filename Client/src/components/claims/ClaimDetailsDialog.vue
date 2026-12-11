<script setup lang="ts">
import { computed, onMounted, ref, watch, nextTick } from 'vue'
import { claimService } from '@/services/claimService'
import { formatTime, formatDate, formatDateTime } from '@/utils/dateFormat'
import {
    ClaimStatus,
    ClaimLineStatus,
    claimStatusLabels,
    claimStatusClasses,
    claimLineStatusLabels,
    claimLineStatusClasses,
    type ClaimDetails,
} from '@/types/claim'
import BaseButton from '../elements/BaseButton.vue';
import { formatAmount } from '@/utils/numberformat';
import { HugeiconsIcon } from '@hugeicons/vue'
import { PencilEdit01Icon } from '@hugeicons/core-free-icons'

const props = defineProps<{
    claimId: number
}>()

const emit = defineEmits<{
    close: []
    'update:status': [claimId: number, status: ClaimStatus]
    'update:amount': [claimId: number, amount: number]
}>()

const claim = ref<ClaimDetails | null>(null)
const loading = ref(true)
const error = ref(false)

const updatingStatus = ref(false)
const statusUpdateError = ref('')

const amountUpdateError = ref('')
const updatingAmount = ref(false)

const editingAmountLineId = ref<number | null>(null)
const editedAmount = ref<number | null>(null)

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
        return 'Markeer als versturen'
    }

    if (nextStatus.value === ClaimStatus.ToReview) {
        return 'Markeer als controleren'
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
        await claimService.updateClaimStatus(claimId, status)

        claim.value = {
            ...claim.value,
            status,
        }

        emit('update:status', claimId, status)
    } catch {
        statusUpdateError.value = 'De status kon niet worden bijgewerkt. Probeer het opnieuw.'
    } finally {
        updatingStatus.value = false
    }
}

function startEditingAmount(claimLineId: number) {
    if (updatingAmount.value) return

    if (!claim.value) return

    const claimLine = claim.value.claimLines.find(
        line => line.id === claimLineId
    )

    if (!claimLine) return

    editingAmountLineId.value = claimLineId
    editedAmount.value = claimLine.submittedAmount
    amountUpdateError.value = ''
}

function cancelEditingAmount() {
    if (updatingAmount.value) return

    editingAmountLineId.value = null
    editedAmount.value = null
    amountUpdateError.value = ''
}

async function updateAmount(claimLineId: number) {
    if (!claim.value || updatingAmount.value) return

    const claimLine = claim.value.claimLines.find(
        line => line.id === claimLineId
    )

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

        claim.value.lastModifiedAt = new Date().toISOString()
    } catch {
        amountUpdateError.value = 'Het bedrag kon niet worden bijgewerkt. Probeer het opnieuw.'
    } finally {
        updatingAmount.value = false
    }
}

function closeDialog() {
    emit('close')
    nextTick(() => {
        previousActiveElement.value?.focus()
    })
}

const closeButtonRef = ref<HTMLButtonElement | null>(null)
const previousActiveElement = ref<HTMLElement | null>(null)

watch(loading, async (isLoading) => {
    if (!isLoading && claim.value) {
        await nextTick()
        closeButtonRef.value?.focus()
    }
})

onMounted(() => {
    previousActiveElement.value = document.activeElement as HTMLElement | null
})

onMounted(async () => {
    try {
        claim.value = await claimService.getClaimDetails(props.claimId)
    } catch {
        error.value = true
    } finally {
        loading.value = false
    }
})
</script>

<template>
    <div class="fixed inset-0 z-100 backdrop-blur-sm" @click.self="closeDialog" data-testid="claim-details-backdrop">
        <div class="flex min-h-full items-center justify-center p-4">
            <section role="dialog" aria-modal="true" :aria-labelledby="`claim-dialog-title-${claimId}`" class="relative w-full max-w-4xl rounded-2xl bg-white shadow-xl" data-testid="claim-details-dialog">
                <header class="flex items-center justify-between border-b border-gray-200 px-6 py-4">
                    <h2 :id="`claim-dialog-title-${claimId}`" class="text-xl font-bold text-gray-900">
                        Declaratie #{{ claimId }}
                    </h2>
                    <button type="button" class="rounded-lg px-3 py-2 text-gray-500 hover:bg-gray-100 hover:text-gray-900 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600" aria-label="Declaratie sluiten" data-testid="claim-dialog-close" @click="closeDialog" ref="closeButtonRef">
                        ✕
                    </button>
                </header>

                <div class="overflow-y-auto p-6">
                    <p v-if="loading" class="py-8 text-center text-gray-600" data-testid="claim-details-loading">
                        Declaratiegegevens worden geladen...
                    </p>

                    <p v-else-if="error" role="alert" class="py-8 text-center text-red-700" data-testid="claim-details-error">
                        De declaratiegegevens konden niet worden geladen. Probeer het later opnieuw.
                    </p>

                    <template v-else-if="claim">
                        <div class="grid grid-cols-1 gap-6 sm:grid-cols-2 lg:grid-cols-3">
                            <div>
                                <p class="text-sm text-gray-500">Patiënt</p>
                                <p class="font-semibold text-gray-900" data-testid="claim-details-patient-name">{{ claim.patientName }}</p>
                            </div>
                            <div>
                                <p class="text-sm text-gray-500">Polisnummer</p>
                                <p class="font-semibold text-gray-900" data-testid="claim-details-policy-number">{{ claim.policyNumber }}</p>
                            </div>

                            <div>
                                <p class="text-sm text-gray-500">Status</p>
                                <div class="mt-1 flex flex-wrap items-center gap-3">
                                    <span :class="claimStatusClasses[claim.status]" class="rounded-full border px-3 py-1 text-sm font-medium" data-testid="claim-details-status">
                                        {{ claimStatusLabels[claim.status] }}
                                    </span>
                                    <BaseButton
                                    v-if="nextStatus !== null"
                                    variant="secondary"
                                    :disabled="updatingStatus"
                                    @click="updateStatus">
                                        {{ updatingStatus ? 'Bezig...' : nextStatusLabel }}
                                    </BaseButton>
                                </div>
                                <p v-if="statusUpdateError" role="alert" class="mt-2 text-sm text-red-600" data-testid="claim-details-update-error">
                                    {{ statusUpdateError }}
                                </p>
                            </div>
                            <div>
                                <p class="text-sm text-gray-500">Aangemaakt op</p>
                                <p class="font-medium">{{ formatDateTime(claim.createdAt) }}</p>
                            </div>
                            <div>
                                <p class="text-sm text-gray-500">Verzonden op</p>
                                <p class="font-medium" data-testid="claim-details-submitted-at">{{ formatDate(claim.submittedAt ?? '') }}</p>
                            </div>
                            <div>
                                <p class="text-sm text-gray-500">Laatst gewijzigd</p>
                                <p class="font-medium" data-testid="claim-details-last-modified-at">{{ formatDateTime(claim.lastModifiedAt) }}</p>
                            </div>

                            <div class="sm:col-span-2 lg:col-span-3">
                                <p class="text-sm text-gray-500">Gecontroleerd door</p>
                                <p class="font-medium" data-testid="claim-details-reviewed-by">{{ claim.reviewedByName ?? 'Nog niet gecontroleerd' }}</p>
                            </div>
                        </div>

                        <div class="mt-8">
                            <h3 class="mb-4 text-lg font-semibold text-gray-900" data-testid="claim-details-count-lines">
                                Behandelingen ({{ claim.claimLines.length }})
                            </h3>
                            <div v-if="claim.claimLines.length === 0" class="rounded-xl bg-gray-50 p-6 text-center text-gray-600" data-testid="claim-details-empty-lines">
                                Deze declaratie bevat nog geen behandelingen.
                            </div>
                            <div v-else class="overflow-x-auto rounded-xl border border-gray-200">
                                <table class="w-full min-w-212.5 text-left text-sm" data-testid="claim-details-lines-table">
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
                                            v-for="(line) in claim.claimLines"
                                            :key="line.id"
                                            :data-testid="`claim-details-line-${line.id}`"
                                            class="border-t border-gray-200">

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
                                                <div v-if="editingAmountLineId === line.id" class="flex flex-col items-end gap-2">
                                                    <input
                                                        v-model.number="editedAmount"
                                                        type="number"
                                                        min="0.01"
                                                        step="0.01"
                                                        aria-label="Nieuw ingediend bedrag"
                                                        :data-testid="`claim-details-amount-input-${line.id}`"
                                                        class="w-28 rounded-lg border border-gray-300 px-2 py-1 text-right focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600"
                                                        :disabled="updatingAmount"
                                                        @keyup.enter="updateAmount(line.id)"
                                                        @keyup.esc="cancelEditingAmount"
                                                    />

                                                    <div class="flex gap-2">
                                                        <button
                                                            type="button"
                                                            class="text-xs font-medium text-blue-700 hover:text-blue-900 disabled:opacity-50"
                                                            :disabled="updatingAmount"
                                                            :data-testid="`claim-details-amount-save-${line.id}`"
                                                            @click="updateAmount(line.id)"
                                                        >
                                                            {{ updatingAmount ? 'Opslaan...' : 'Opslaan' }}
                                                        </button>

                                                        <button
                                                            type="button"
                                                            class="text-xs font-medium text-gray-600 hover:text-gray-900"
                                                            :disabled="updatingAmount"
                                                            :data-testid="`claim-details-amount-cancel-${line.id}`"
                                                            @click="cancelEditingAmount"
                                                        >
                                                            Annuleren
                                                        </button>
                                                    </div>

                                                    <p v-if="amountUpdateError" role="alert" class="max-w-40 text-xs text-red-600">
                                                        {{ amountUpdateError }}
                                                    </p>
                                                </div>

                                                <div v-else class="flex items-center justify-end gap-2">
                                                    <span :data-testid="`claim-details-submitted-amount-${line.id}`">{{ formatAmount(line.submittedAmount) }}</span>

                                                    <button
                                                        type="button"
                                                        class="rounded p-1 text-gray-500 hover:bg-gray-100 hover:text-blue-700 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600"
                                                        :aria-label="`Bedrag aanpassen voor ${line.treatmentDescription}`"
                                                        :data-testid="`claim-details-amount-edit-${line.id}`"
                                                        title="Bedrag aanpassen"
                                                        @click="startEditingAmount(line.id)"
                                                    >
                                                        <HugeiconsIcon :icon="PencilEdit01Icon" :size="16" />
                                                    </button>
                                                </div>
                                            </td>
                                            <td class="whitespace-nowrap px-4 py-3 text-right tabular-nums" :data-testid="`claim-details-reimbursed-amount-${line.id}`">
                                            {{ line.reimbursedAmount !== null
                                                ? formatAmount(line.reimbursedAmount)
                                                : '—' }}
                                            </td>
                                            <td class="px-4 py-3">
                                                <span
                                                    class="inline-flex whitespace-nowrap rounded-full border px-2.5 py-1 text-xs font-medium"
                                                    :class="claimLineStatusClasses[line.status]"
                                                    :data-testid="`claim-details-line-status-${line.id}`"
                                                >
                                                    {{ claimLineStatusLabels[line.status] }}
                                                </span>

                                                <p v-if="line.status === ClaimLineStatus.Rejected && line.rejectionReason" class="mt-1 max-w-52 text-xs text-red-700" :data-testid="`claim-details-rejection-reason-${line.id}`">
                                                    {{ line.rejectionReason }}
                                                </p>
                                            </td>
                                        </tr>
                                    </tbody>
                                </table>
                            </div>
                        </div>
                    </template>
                </div>
                <footer class="flex justify-end border-t border-gray-200 px-6 py-4">
                    <BaseButton variant="secondary" @click="closeDialog" data-testid="claim-details-footer-close">
                        Sluiten
                    </BaseButton>
                </footer>
            </section>
        </div>
    </div>
</template>
