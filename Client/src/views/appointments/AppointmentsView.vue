<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import ContentCard from '@/components/Layout/ContentCard.vue'
import FormMessage from '@/components/forms/FormMessage.vue'
import ConfirmDialog from '@/components/elements/ConfirmDialog.vue'
import { useAuthStore } from '@/stores/auth'
import { useFormMessage } from '@/composables/forms/useFormMessage'
import SelectField from '@/components/forms/SelectField.vue'
import { useCancelAppointment } from '@/composables/appointments/useCancelAppointment'
import { useRescheduleAppointment } from '@/composables/appointments/useRescheduleAppointment'
import { getAppointments } from '@/services/appointmentService'
import { messageOf } from '@/composables/api/types'
import {
  appointmentDescription,
  counterpartColumns,
  formatAppointmentDate,
  formatAppointmentTime,
  slotLabel,
  statusBadgeClass,
  statusLabel,
} from '@/utils/appointmentFormat'
import type {
  AppointmentOverviewItem,
  CancelAppointmentResult,
  RescheduleAppointmentResult,
} from '@/types/appointmentOverview'

// Afsprakenoverzicht (AFS-04a): patiënt en specialist zien hun eigen afspraken, een
// ziekenhuismedewerker ziet alle afspraken. Geplande afspraken in de toekomst kunnen hier worden geannuleerd.

const authStore = useAuthStore()
const role = computed(() => authStore.user?.role)
const columns = computed(() => counterpartColumns(role.value))

const description = computed(() =>
  role.value === 'Ziekenhuismedewerker'
    ? 'Alle afspraken van de afgelopen 30 en de komende 90 dagen.'
    : 'Uw afspraken van de afgelopen 30 en de komende 90 dagen.',
)

const appointments = ref<AppointmentOverviewItem[]>([])
const loading = ref(false)
const loadError = ref<string | null>(null)

const { message, success } = useFormMessage()

async function loadAppointments() {
  loading.value = true
  loadError.value = null
  try {
    appointments.value = await getAppointments()
  } catch (err) {
    loadError.value = messageOf(err)
  } finally {
    loading.value = false
  }
}

async function onCancelled(result: CancelAppointmentResult) {
  success(
    result.costsForPatient
      ? 'De afspraak is geannuleerd. Omdat dit binnen 24 uur voor de afspraak was, komen de kosten voor uw eigen rekening.'
      : 'De afspraak is geannuleerd.',
  )
  await loadAppointments()
}

const cancellation = useCancelAppointment(onCancelled)

async function onRescheduled(result: RescheduleAppointmentResult) {
  success(`De afspraak is verzet naar ${slotLabel(result)}.`)
  await loadAppointments()
}

// AFS-04b: een ziekenhuismedewerker (alle afspraken) of specialist (eigen afspraken) verzet een afspraak.
const reschedule = useRescheduleAppointment(onRescheduled)

onMounted(loadAppointments)
</script>

<template>
  <ContentCard max-width="4xl">
    <template #title>Afspraken</template>
    <template #description>{{ description }}</template>

    <div class="space-y-4">
      <FormMessage :message="message" testid="appointments-message" />

      <p
        v-if="loading && appointments.length === 0"
        role="status"
        data-testid="appointments-loading"
      >
        Afspraken worden geladen...
      </p>

      <p
        v-else-if="loadError"
        role="alert"
        data-testid="appointments-error"
        class="rounded-md bg-red-50 p-3 text-red-800"
      >
        De afspraken konden niet worden geladen. {{ loadError }}
      </p>

      <p v-else-if="appointments.length === 0" data-testid="appointments-empty">
        Er zijn geen afspraken in deze periode.
      </p>

      <div v-else class="overflow-x-auto">
        <table
          class="w-full min-w-xl border-collapse text-left text-sm"
          data-testid="appointments-table"
        >
          <caption class="sr-only">
            Afspraken, gesorteerd op datum
          </caption>
          <thead>
            <tr class="border-b border-gray-300">
              <th scope="col" class="py-2 pr-4 font-semibold">Datum</th>
              <th scope="col" class="py-2 pr-4 font-semibold">Tijd</th>
              <th v-if="columns.includes('patient')" scope="col" class="py-2 pr-4 font-semibold">
                Patiënt
              </th>
              <th v-if="columns.includes('specialist')" scope="col" class="py-2 pr-4 font-semibold">
                Specialist
              </th>
              <th scope="col" class="py-2 pr-4 font-semibold">Specialisme</th>
              <th scope="col" class="py-2 pr-4 font-semibold">Status</th>
              <th scope="col" class="py-2 font-semibold">Acties</th>
            </tr>
          </thead>
          <tbody>
            <tr
              v-for="item in appointments"
              :key="item.id"
              :data-testid="`appointment-row-${item.id}`"
              class="border-b border-gray-200 align-middle"
            >
              <td class="py-3 pr-4">{{ formatAppointmentDate(item.startTime) }}</td>
              <td class="py-3 pr-4 whitespace-nowrap">
                {{ formatAppointmentTime(item.startTime, item.endTime) }}
              </td>
              <td v-if="columns.includes('patient')" class="py-3 pr-4">{{ item.patientName }}</td>
              <td v-if="columns.includes('specialist')" class="py-3 pr-4">
                {{ item.specialistName }}
              </td>
              <td class="py-3 pr-4">{{ item.specialism }}</td>
              <td class="py-3 pr-4">
                <span
                  :data-testid="`appointment-status-${item.id}`"
                  class="inline-block rounded-full px-2.5 py-0.5 text-xs font-medium whitespace-nowrap"
                  :class="statusBadgeClass(item.status)"
                >
                  {{ statusLabel(item.status) }}
                </span>
              </td>
              <td class="py-3">
                <div class="flex flex-wrap gap-2">
                  <button
                    v-if="item.canCancel"
                    type="button"
                    :data-testid="`appointment-cancel-${item.id}`"
                    :aria-label="`Afspraak op ${appointmentDescription(item)} annuleren`"
                    class="inline-flex min-h-11 items-center rounded-md border border-red-700 px-3 py-2 text-sm font-medium text-red-800 hover:bg-red-50 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-red-700"
                    @click="cancellation.start(item)"
                  >
                    Annuleren
                  </button>
                  <button
                    v-if="item.canReschedule"
                    type="button"
                    :data-testid="`appointment-reschedule-${item.id}`"
                    :aria-label="`Afspraak op ${appointmentDescription(item)} verzetten`"
                    class="inline-flex min-h-11 items-center rounded-md border border-blue-700 px-3 py-2 text-sm font-medium text-blue-800 hover:bg-blue-50 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-blue-700"
                    @click="reschedule.start(item)"
                  >
                    Verzetten
                  </button>
                  <span v-if="!item.canCancel && !item.canReschedule" class="sr-only">
                    Geen acties mogelijk
                  </span>
                </div>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
    </div>
  </ContentCard>

  <ConfirmDialog
    :open="cancellation.isOpen.value"
    :title="cancellation.isLate.value ? 'Let op: kosten bij annuleren' : 'Afspraak annuleren'"
    :confirm-label="cancellation.isLate.value ? 'Toch annuleren' : 'Afspraak annuleren'"
    cancel-label="Terug"
    :loading="cancellation.loading.value"
    danger
    testid="cancel-dialog"
    @confirm="cancellation.confirm"
    @cancel="cancellation.close"
  >
    <p v-if="cancellation.target.value">
      Weet u zeker dat u de afspraak op
      <strong>{{ appointmentDescription(cancellation.target.value) }}</strong>
      wilt annuleren?
    </p>
    <p
      v-if="cancellation.isLate.value"
      data-testid="cancel-dialog-late-warning"
      class="rounded-md bg-amber-50 p-3 text-amber-900"
    >
      Deze afspraak begint binnen 24 uur. Als u nu annuleert, komen de kosten van de afspraak voor
      uw eigen rekening.
    </p>
    <p
      v-if="cancellation.error.value"
      role="alert"
      data-testid="cancel-dialog-error"
      class="rounded-md bg-red-50 p-3 text-red-800"
    >
      {{ cancellation.error.value }}
    </p>
  </ConfirmDialog>

  <ConfirmDialog
    :open="reschedule.isOpen.value"
    title="Afspraak verzetten"
    confirm-label="Afspraak verzetten"
    cancel-label="Terug"
    :loading="reschedule.saving.value"
    testid="reschedule-dialog"
    @confirm="reschedule.confirm"
    @cancel="reschedule.close"
  >
    <p v-if="reschedule.target.value">
      Kies een nieuw tijdslot voor de afspraak op
      <strong>{{ appointmentDescription(reschedule.target.value) }}</strong
      >. Alleen vrije tijdsloten van dezelfde specialist worden getoond.
    </p>
    <p v-if="reschedule.loadingSlots.value" role="status">Vrije tijdsloten worden geladen...</p>
    <p
      v-else-if="reschedule.slotOptions.value.length === 0 && !reschedule.error.value"
      data-testid="reschedule-dialog-no-slots"
    >
      Er zijn de komende twee weken geen vrije tijdsloten bij deze specialist.
    </p>
    <SelectField
      v-else-if="reschedule.slotOptions.value.length > 0"
      id="reschedule-slot"
      v-model="reschedule.selectedStart.value"
      label="Nieuw tijdslot"
      placeholder="Kies een tijdslot"
      :options="reschedule.slotOptions.value"
      data-testid="reschedule-slot"
      required
    />
    <p
      v-if="reschedule.error.value"
      role="alert"
      data-testid="reschedule-dialog-error"
      class="rounded-md bg-red-50 p-3 text-red-800"
    >
      {{ reschedule.error.value }}
    </p>
  </ConfirmDialog>
</template>
