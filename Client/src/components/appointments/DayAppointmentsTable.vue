<script setup lang="ts">
import BaseButton from '@/components/elements/BaseButton.vue'
import StatusBadge from '@/components/elements/StatusBadge.vue'
import { AppointmentStatus, type Appointment } from '@/types/appointment'
import { formatTime } from '@/utils/dateFormat'
import { statusBadgeClass } from '@/utils/appointmentFormat'
import type { AppointmentStatus as StatusName } from '@/types/appointmentOverview'

defineProps<{
  appointments: Appointment[]
}>()

const emit = defineEmits<{
  complete: [appointmentId: number]
}>()

// On a phone every row is a card with the column name before each value; from md up it is a table.
const cellClass =
  'flex gap-3 py-1 before:w-28 before:shrink-0 before:font-semibold before:content-[attr(data-label)] md:table-cell md:px-4 md:py-3 md:before:content-none'

function getDayStatusLabel(status: AppointmentStatus): StatusName {
  const statuses: Record<AppointmentStatus, StatusName> = {
    [AppointmentStatus.Ingepland]: 'Ingepland',
    [AppointmentStatus.Geannuleerd]: 'Geannuleerd',
    [AppointmentStatus.Voltooid]: 'Voltooid',
  }
  return statuses[status]
}
</script>

<template>
  <p v-if="appointments.length === 0" role="status" data-testid="appointments-empty">
    Er zijn geen afspraken gevonden op deze datum.
  </p>

  <div
    v-else
    class="md:overflow-x-auto md:rounded-2xl md:border md:border-gray-200 md:bg-white md:shadow-sm"
  >
    <table class="block w-full text-left text-sm md:table" data-testid="appointments-table">
      <caption class="sr-only">
        Afspraken op de geselecteerde datum
      </caption>
      <thead class="hidden bg-gray-50 text-gray-700 md:table-header-group">
        <tr>
          <th scope="col" class="px-4 py-3 font-semibold">Afspraaknummer</th>
          <th scope="col" class="px-4 py-3 font-semibold">Patiënt</th>
          <th scope="col" class="px-4 py-3 font-semibold">Begintijd</th>
          <th scope="col" class="px-4 py-3 font-semibold">Eindtijd</th>
          <th scope="col" class="px-4 py-3 font-semibold">Status</th>
          <th scope="col" class="px-4 py-3 font-semibold">Acties</th>
        </tr>
      </thead>
      <tbody class="block space-y-3 md:table-row-group">
        <tr
          v-for="appointment in appointments"
          :key="appointment.id"
          :data-testid="`appointment-row-${appointment.id}`"
          class="block rounded-2xl border border-gray-200 bg-white p-3 align-middle hover:bg-gray-100 md:table-row md:rounded-none md:border-0 md:border-t md:p-0"
        >
          <td :class="cellClass" data-label="Afspraaknummer">{{ appointment.id }}</td>
          <td :class="cellClass" data-label="Patiënt" data-testid="appointment-patient">
            {{ appointment.patientFullName ?? appointment.patientId }}
          </td>
          <td
            :class="cellClass"
            class="whitespace-nowrap tabular-nums"
            data-label="Begintijd"
            data-testid="appointment-time"
          >
            {{ formatTime(appointment.startTime) }}
          </td>
          <td :class="cellClass" class="whitespace-nowrap tabular-nums" data-label="Eindtijd">
            {{ formatTime(appointment.endTime) }}
          </td>
          <td :class="cellClass" data-label="Status">
            <StatusBadge
              data-testid="appointment-status"
              :tone="statusBadgeClass(getDayStatusLabel(appointment.status))"
            >
              {{ getDayStatusLabel(appointment.status) }}
            </StatusBadge>
          </td>
          <td class="block pt-3 md:table-cell md:px-4 md:py-3">
            <BaseButton
              variant="secondary"
              :disabled="appointment.status !== AppointmentStatus.Ingepland"
              :data-testid="`appointment-complete-${appointment.id}`"
              @click="emit('complete', appointment.id)"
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
