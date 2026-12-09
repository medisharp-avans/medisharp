<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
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

const props = defineProps<{
    claimId: number
}>()

const emit = defineEmits<{
    close: []
}>()

const claim = ref<ClaimDetails | null>(null)
const loading = ref(true)
const error = ref(false)

const updatingStatus = ref(false)
const statusUpdateError = ref('')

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

        if (claim.value) {
            claim.value = {
                ...claim.value,
                status,
            }
        }

        try {
            claim.value = await claimService.getClaimDetails(claimId)
        } catch {
        }
    } catch {
        statusUpdateError.value = 'De status kon niet worden bijgewerkt. Probeer het opnieuw.'
    } finally {
        updatingStatus.value = false
    }
}

function closeDialog() {
    emit('close')
}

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
    <div class="fixed inset-0 z-100 backdrop-blur-sm" @click.self="closeDialog">
        <div class="flex min-h-full items-center justify-center p-4">
            <section role="dialog" aria-modal="true" :aria-labelledby="`claim-dialog-title-${claimId}`" class="relative w-full max-w-4xl rounded-2xl bg-white shadow-xl">
                <header class="flex items-center justify-between border-b border-gray-200 px-6 py-4">
                    <h2 :id="`claim-dialog-title-${claimId}`" class="text-xl font-bold text-gray-900">
                        Declaratie #{{ claimId }}
                    </h2>
                    <button type="button" class="rounded-lg px-3 py-2 text-gray-500 hover:bg-gray-100 hover:text-gray-900 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600" aria-label="Declaratie sluiten" data-testid="claim-dialog-close" @click="closeDialog">
                        ✕
                    </button>
                </header>

                <div class="overflow-y-auto p-6">
                    <p v-if="loading" class="py-8 text-center text-gray-600">
                        Declaratiegegevens worden geladen...
                    </p>

                    <p v-else-if="error" role="alert" class="py-8 text-center text-red-700">
                        De declaratiegegevens konden niet worden geladen. Probeer het later opnieuw.
                    </p>

                    <template v-else-if="claim">
                        <div class="grid grid-cols-1 gap-6 sm:grid-cols-2 lg:grid-cols-3">
                            <div>
                                <p class="text-sm text-gray-500">Patiënt</p>
                                <p class="font-semibold text-gray-900">{{ claim.patientName }}</p>
                            </div>
                            <div>
                                <p class="text-sm text-gray-500">Polisnummer</p>
                                <p class="font-semibold text-gray-900">{{ claim.policyNumber }}</p>
                            </div>

                            <div>
                                <p class="text-sm text-gray-500">Status</p>
                                <div class="mt-1 flex flex-wrap items-center gap-3">
                                    <span :class="claimStatusClasses[claim.status]" class="rounded-full border px-3 py-1 text-sm font-medium">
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
                                <p v-if="statusUpdateError" class="mt-2 text-sm text-red-600">
                                    {{ statusUpdateError }}
                                </p>
                            </div>
                            <div>
                                <p class="text-sm text-gray-500">Aangemaakt op</p>
                                <p class="font-medium">{{ formatDateTime(claim.createdAt) }}</p>
                            </div>
                            <div>
                                <p class="text-sm text-gray-500">Verzonden op</p>
                                <p class="font-medium">{{ formatDate(claim.submittedAt ?? '') }}</p>
                            </div>
                            <div>
                                <p class="text-sm text-gray-500">Laatst gewijzigd</p>
                                <p class="font-medium">{{ formatDateTime(claim.lastModifiedAt) }}</p>
                            </div>

                            <div class="sm:col-span-2 lg:col-span-3">
                                <p class="text-sm text-gray-500">Gecontroleerd door</p>
                                <p class="font-medium">{{ claim.reviewedByName ?? 'Nog niet gecontroleerd' }}</p>
                            </div>
                        </div>

                        <div class="mt-8">
                            <h3 class="mb-4 text-lg font-semibold text-gray-900">
                                Behandelingen ({{ claim.claimLines.length }})
                            </h3>
                            <div v-if="claim.claimLines.length === 0" class="rounded-xl bg-gray-50 p-6 text-center text-gray-600">
                                Deze declaratie bevat nog geen behandelingen.
                            </div>
                            <div v-else class="overflow-x-auto rounded-xl border border-gray-200">
                                <table class="w-full min-w-212.5 text-left text-sm">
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
                                            v-for="(line, index) in claim.claimLines"
                                            :key="`${line.treatmentCode}-${line.appointmentStartTime}-${index}`"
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
                                            {{ formatAmount(line.submittedAmount) }}
                                            </td>
                                            <td class="whitespace-nowrap px-4 py-3 text-right tabular-nums">
                                            {{ line.reimbursedAmount !== null
                                                ? formatAmount(line.reimbursedAmount)
                                                : '—' }}
                                            </td>
                                            <td class="px-4 py-3">
                                                <span
                                                    class="inline-flex whitespace-nowrap rounded-full border px-2.5 py-1 text-xs font-medium"
                                                    :class="claimLineStatusClasses[line.status]"
                                                >
                                                    {{ claimLineStatusLabels[line.status] }}
                                                </span>

                                                <p v-if="line.status === ClaimLineStatus.Rejected && line.rejectionReason" class="mt-1 max-w-52 text-xs text-red-700">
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
                    <BaseButton variant="secondary" @click="closeDialog">
                        Sluiten
                    </BaseButton>
                </footer>
            </section>
        </div>
    </div>
</template>
