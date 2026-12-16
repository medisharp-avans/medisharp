<script setup lang="ts">
import { computed } from 'vue'
import { type UserRole } from '@/types/authentication'
import BaseButton from '@/components/elements/BaseButton.vue'
import { Feature, isFeatureEnabled } from '@/features'
import type { AppointmentOverviewItem } from '@/types/appointmentOverview'
import {
  appointmentDescription,
  counterpartColumns,
  formatAppointmentDate,
  formatAppointmentTime,
  statusBadgeClass,
  statusLabel,
} from '@/utils/appointmentFormat'

// Cancelling (AFS-04a) and rescheduling (AFS-04b) each have their own flag.
const cancelEnabled = isFeatureEnabled(Feature.AppointmentCancel)
const rescheduleEnabled = isFeatureEnabled(Feature.AppointmentReschedule)

const props = defineProps<{
  appointments: AppointmentOverviewItem[]
  role?: UserRole
}>()

const emit = defineEmits<{
  cancel: [item: AppointmentOverviewItem]
  reschedule: [item: AppointmentOverviewItem]
}>()

const columns = computed(() => counterpartColumns(props.role))

const cellClass =
  'flex gap-3 py-1 before:w-28 before:shrink-0 before:font-semibold before:content-[attr(data-label)] md:table-cell md:py-3 md:pr-4 md:before:content-none'
</script>

<template>
  <p v-if="appointments.length === 0" data-testid="appointments-empty">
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
          <th v-if="columns.includes('specialist')" scope="col" class="py-2 pr-4 font-semibold">
            Specialist
          </th>
          <th scope="col" class="py-2 pr-4 font-semibold">Specialisme</th>
          <th scope="col" class="py-2 pr-4 font-semibold">Status</th>
          <th scope="col" class="py-2 font-semibold">Acties</th>
        </tr>
      </thead>
      <tbody class="block space-y-3 md:table-row-group">
        <tr
          v-for="item in appointments"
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
          <td v-if="columns.includes('specialist')" :class="cellClass" data-label="Specialist">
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
                v-if="cancelEnabled && item.canCancel"
                variant="danger"
                :data-testid="`appointment-cancel-${item.id}`"
                :aria-label="`Afspraak op ${appointmentDescription(item)} annuleren`"
                @click="emit('cancel', item)"
              >
                Annuleren
              </BaseButton>
              <BaseButton
                v-if="rescheduleEnabled && item.canReschedule"
                variant="secondary"
                :data-testid="`appointment-reschedule-${item.id}`"
                :aria-label="`Afspraak op ${appointmentDescription(item)} verzetten`"
                @click="emit('reschedule', item)"
              >
                Verzetten
              </BaseButton>
              <span
                v-if="
                  !(cancelEnabled && item.canCancel) && !(rescheduleEnabled && item.canReschedule)
                "
                class="sr-only"
              >
                Geen acties mogelijk
              </span>
            </div>
          </td>
        </tr>
      </tbody>
    </table>
  </div>
</template>
