<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import ContentCard from '@/components/Layout/ContentCard.vue'
import FormMessage from '@/components/forms/FormMessage.vue'
import ConfirmDialog from '@/components/elements/ConfirmDialog.vue'
import BaseButton from '@/components/elements/BaseButton.vue'
import BaseInput from '@/components/elements/BaseInput.vue'
import SelectField from '@/components/forms/SelectField.vue'
import { useAuthStore } from '@/stores/auth'
import { useFormMessage } from '@/composables/forms/useFormMessage'
import { useCancelAppointment } from '@/composables/appointments/useCancelAppointment'
import { useRescheduleAppointment } from '@/composables/appointments/useRescheduleAppointment'
import { useDateNavigation } from '@/composables/general/useDateNavigation'
import { appointmentService } from '@/services/appointmentService'
import { messageOf } from '@/composables/api/types'
import { AppointmentStatus, type Appointment } from '@/types/appointment'
import type {
  AppointmentOverviewItem,
  CancelAppointmentResult,
  RescheduleAppointmentResult,
} from '@/types/appointmentOverview'
import {
  appointmentDescription,
  counterpartColumns,
  formatAppointmentDate,
  formatAppointmentTime,
  slotLabel,
  statusBadgeClass,
  statusLabel,
} from '@/utils/appointmentFormat'
import { formatDate, formatTime } from '@/utils/dateFormat'

type ViewMode = 'period' | 'day'

const authStore = useAuthStore()
const role = computed(() => authStore.user?.role)
const columns = computed(() => counterpartColumns(role.value))

const viewMode = ref<ViewMode>('period')
const periodAppointments = ref<AppointmentOverviewItem[]>([])
const dayAppointments = ref<Appointment[]>([])
const loading = ref(false)
const loadError = ref<string | null>(null)

const { message, clear: clearMessage, error: showError, success, fail } = useFormMessage()
const { selectedDate, isValidDate, changeDay } = useDateNavigation()

const cellClass =
  'flex gap-3 py-1 before:w-28 before:shrink-0 before:font-semibold before:content-[attr(data-label)] md:table-cell md:py-3 md:pr-4 md:before:content-none'

const description = computed(() => {
  if (viewMode.value === 'day') {
    return 'Bekijk de afspraken van een geselecteerde dag.'
  }
  return role.value === 'Ziekenhuismedewerker'
    ? 'Alle afspraken van de afgelopen 30 en de komende 90 dagen.'
    : 'Uw afspraken van de afgelopen 30 en de komende 90 dagen.'
})

async function loadAppointments() {
  loading.value = true
  loadError.value = null

  try {
    if (viewMode.value === 'period') {
      periodAppointments.value = await appointmentService.getAppointments()
    } else {
      clearMessage()
      if (!isValidDate(selectedDate.value)) {
        showError('Vul een geldige datum in.')
        dayAppointments.value = []
        return
      }
      dayAppointments.value = await appointmentService.getAppointmentsToday(selectedDate.value)
    }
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

const reschedule = useRescheduleAppointment(onRescheduled)

async function completeAppointment(appointmentId: number): Promise<void> {
  clearMessage()
  try {
    const response = await appointmentService.updateAppointmentStatus(
      appointmentId,
      AppointmentStatus.Voltooid,
    )
    await loadAppointments()
    success(response)
  } catch (err) {
    fail(err, 'Er is iets misgegaan bij het afronden van de afspraak.')
  }
}

function getDayStatusLabel(status: AppointmentStatus): string {
  const statuses: Record<AppointmentStatus, string> = {
    [AppointmentStatus.Ingepland]: 'Ingepland',
    [AppointmentStatus.Geannuleerd]: 'Geannuleerd',
    [AppointmentStatus.Voltooid]: 'Voltooid',
  }
  return statuses[status]
}

async function changeSelectedDay(delta: number) {
  changeDay(delta)
  await loadAppointments()
}

watch(viewMode, () => {
  loadAppointments()
})

onMounted(loadAppointments)
</script>

<template>
  <ContentCard max-width="7xl">
    <template #title>Afspraken</template>
    <template #description>{{ description }}</template>

    <div class="space-y-4">
      <FormMessage :message="message" testid="appointments-message" />

      <!-- Moduskeuze: Periode-overzicht (-30/+90 dagen) of Dagoverzicht -->
      <div class="flex flex-wrap items-center justify-between gap-3">
        <div class="inline-flex rounded-lg border border-gray-200 p-1">
          <button
            type="button"
            class="rounded-md px-3 py-1.5 text-sm font-medium"
            :class="viewMode === 'period' ? 'bg-blue-600 text-white' : 'text-gray-700'"
            @click="viewMode = 'period'"
          >
            Overzicht (-30 / +90 dagen)
          </button>
          <button
            type="button"
            class="rounded-md px-3 py-1.5 text-sm font-medium"
            :class="viewMode === 'day' ? 'bg-blue-600 text-white' : 'text-gray-700'"
            @click="viewMode = 'day'"
          >
            Per dag
          </button>
        </div>
      </div>

      <!-- Dagnavigatie alleen bij dagoverzicht -->
      <div v-if="viewMode === 'day'" class="space-y-3">
        <div class="mx-auto grid max-w-xl grid-cols-[auto_minmax(0,1fr)_auto] items-end gap-3">
          <BaseButton
            variant="secondary"
            aria-label="Vorige dag"
            class="min-h-11 min-w-11 px-3"
            data-testid="appointments-previous-day"
            @click="changeSelectedDay(-1)"
          >
            &larr;
          </BaseButton>

          <BaseInput
            v-model="selectedDate"
            label="Datum"
            type="date"
            data-testid="appointments-date"
            required
            @change="loadAppointments"
          />

          <BaseButton
            variant="secondary"
            aria-label="Volgende dag"
            class="min-h-11 min-w-11 px-3"
            data-testid="appointments-next-day"
            @click="changeSelectedDay(1)"
          >
            &rarr;
          </BaseButton>
        </div>

        <p class="text-sm text-gray-700">
          Afspraken op
          <time :datetime="selectedDate" data-testid="appointments-selected-date">
            {{ formatDate(selectedDate) }}
          </time>
        </p>
      </div>

      <p
        v-if="
          loading &&
          ((viewMode === 'period' && periodAppointments.length === 0) ||
            (viewMode === 'day' && dayAppointments.length === 0))
        "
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

      <!-- Periode-tabel (AFS-04a & AFS-04b) -->
      <template v-else-if="viewMode === 'period'">
        <p v-if="periodAppointments.length === 0" data-testid="appointments-empty">
          Er zijn geen afspraken in deze periode.
        </p>

        <div v-else class="md:overflow-x-auto">
          <table
            class="block w-full border-collapse text-left text-sm md:table md:min-w-xl"
            data-testid="appointments-table"
          >
            <caption class="sr-only">
              Afspraken, gesorteerd op datum
            </caption>
            <thead class="hidden md:table-header-group">
              <tr class="border-b border-gray-300">
                <th scope="col" class="py-2 pr-4 font-semibold">Datum</th>
                <th scope="col" class="py-2 pr-4 font-semibold">Tijd</th>
                <th v-if="columns.includes('patient')" scope="col" class="py-2 pr-4 font-semibold">
                  Patiënt
                </th>
                <th
                  v-if="columns.includes('specialist')"
                  scope="col"
                  class="py-2 pr-4 font-semibold"
                >
                  Specialist
                </th>
                <th scope="col" class="py-2 pr-4 font-semibold">Specialisme</th>
                <th scope="col" class="py-2 pr-4 font-semibold">Status</th>
                <th scope="col" class="py-2 font-semibold">Acties</th>
              </tr>
            </thead>
            <tbody class="block space-y-3 md:table-row-group">
              <tr
                v-for="item in periodAppointments"
                :key="item.id"
                :data-testid="`appointment-row-${item.id}`"
                class="block rounded-lg border border-gray-200 p-3 align-middle md:table-row md:rounded-none md:border-0 md:border-b md:p-0"
              >
                <td :class="cellClass" data-label="Datum">
                  {{ formatAppointmentDate(item.startTime) }}
                </td>
                <td :class="cellClass" class="whitespace-nowrap" data-label="Tijd">
                  {{ formatAppointmentTime(item.startTime, item.endTime) }}
                </td>
                <td v-if="columns.includes('patient')" :class="cellClass" data-label="Patiënt">
                  {{ item.patientName }}
                </td>
                <td
                  v-if="columns.includes('specialist')"
                  :class="cellClass"
                  data-label="Specialist"
                >
                  {{ item.specialistName }}
                </td>
                <td :class="cellClass" data-label="Specialisme">{{ item.specialism }}</td>
                <td :class="cellClass" data-label="Status">
                  <span
                    :data-testid="`appointment-status-${item.id}`"
                    class="inline-block rounded-full px-2.5 py-0.5 text-xs font-medium whitespace-nowrap"
                    :class="statusBadgeClass(item.status)"
                  >
                    {{ statusLabel(item.status) }}
                  </span>
                </td>
                <td class="block pt-3 md:table-cell md:py-3">
                  <div class="flex flex-wrap gap-2">
                    <BaseButton
                      v-if="item.canCancel"
                      variant="danger"
                      :data-testid="`appointment-cancel-${item.id}`"
                      :aria-label="`Afspraak op ${appointmentDescription(item)} annuleren`"
                      @click="cancellation.start(item)"
                    >
                      Annuleren
                    </BaseButton>
                    <BaseButton
                      v-if="item.canReschedule"
                      variant="secondary"
                      :data-testid="`appointment-reschedule-${item.id}`"
                      :aria-label="`Afspraak op ${appointmentDescription(item)} verzetten`"
                      @click="reschedule.start(item)"
                    >
                      Verzetten
                    </BaseButton>
                    <span v-if="!item.canCancel && !item.canReschedule" class="sr-only">
                      Geen acties mogelijk
                    </span>
                  </div>
                </td>
              </tr>
            </tbody>
          </table>
        </div>
      </template>

      <!-- Dag-tabel (met afronden) -->
      <template v-else>
        <p
          v-if="dayAppointments.length === 0"
          role="status"
          class="py-6 text-center text-sm text-gray-700"
          data-testid="appointments-empty"
        >
          Er zijn geen afspraken gevonden op deze datum.
        </p>

        <div v-else class="overflow-x-auto rounded-xl border border-gray-200 bg-white shadow-sm">
          <table class="w-full min-w-150 border-collapse text-left text-sm">
            <caption class="sr-only">
              Afspraken op de geselecteerde datum
            </caption>
            <thead class="bg-gray-50 text-gray-900">
              <tr>
                <th scope="col" class="px-5 py-4 font-semibold">Afspraaknummer</th>
                <th scope="col" class="px-5 py-4 font-semibold">Patiënt</th>
                <th scope="col" class="px-5 py-4 font-semibold">Begintijd</th>
                <th scope="col" class="px-5 py-4 font-semibold">Eindtijd</th>
                <th scope="col" class="px-5 py-4 font-semibold">Status</th>
                <th scope="col" class="px-5 py-4 font-semibold text-right">Actie</th>
              </tr>
            </thead>
            <tbody class="divide-y divide-gray-100">
              <tr
                v-for="(appointment, index) in dayAppointments"
                :key="appointment.id"
                :data-testid="`appointment-row-${appointment.id}`"
                :class="[
                  'transition-colors hover:bg-blue-50',
                  index % 2 === 0 ? 'bg-white' : 'bg-gray-50/70',
                ]"
              >
                <td class="whitespace-nowrap px-5 py-4 font-medium text-gray-900">
                  {{ appointment.id }}
                </td>
                <td
                  class="whitespace-nowrap px-5 py-4 text-gray-700"
                  data-testid="appointment-patient"
                >
                  {{ appointment.patientFullName ?? appointment.patientId }}
                </td>
                <td
                  class="whitespace-nowrap px-5 py-4 text-gray-700 tabular-nums"
                  data-testid="appointment-time"
                >
                  {{ formatTime(appointment.startTime) }}
                </td>
                <td class="whitespace-nowrap px-5 py-4 text-gray-700 tabular-nums">
                  {{ formatTime(appointment.endTime) }}
                </td>
                <td
                  class="whitespace-nowrap px-5 py-4 text-gray-700"
                  data-testid="appointment-status"
                >
                  {{ getDayStatusLabel(appointment.status) }}
                </td>
                <td class="whitespace-nowrap px-5 py-3 text-right">
                  <BaseButton
                    variant="secondary"
                    :disabled="appointment.status !== AppointmentStatus.Ingepland"
                    :data-testid="`appointment-complete-${appointment.id}`"
                    @click="completeAppointment(appointment.id)"
                  >
                    {{
                      appointment.status === AppointmentStatus.Voltooid
                        ? 'Afgehandeld'
                        : appointment.status === AppointmentStatus.Geannuleerd
                          ? 'Geannuleerd'
                          : 'Afhandelen'
                    }}
                  </BaseButton>
                </td>
              </tr>
            </tbody>
          </table>
        </div>
      </template>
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
      Er zijn de komende drie weken geen vrije tijdsloten bij deze specialist.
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
