<script setup lang="ts">
import BaseButton from '@/components/elements/BaseButton.vue'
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
  <p
    v-if="appointments.length === 0"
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
          v-for="(appointment, index) in appointments"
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
          <td class="whitespace-nowrap px-5 py-4 text-gray-700" data-testid="appointment-patient">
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
          <td class="whitespace-nowrap px-5 py-4">
            <span
              data-testid="appointment-status"
              class="inline-flex items-center rounded-full border px-2 py-1 text-xs font-semibold whitespace-nowrap"
              :class="statusBadgeClass(getDayStatusLabel(appointment.status))"
            >
              {{ getDayStatusLabel(appointment.status) }}
            </span>
          </td>
          <td class="whitespace-nowrap px-5 py-3 text-right">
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
