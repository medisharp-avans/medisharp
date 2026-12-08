<script setup lang="ts">
import ContentCard from '@/components/Layout/ContentCard.vue'
import FormMessage from '@/components/forms/FormMessage.vue'
import BaseInput from '@/components/elements/BaseInput.vue'
import BaseButton from '@/components/elements/BaseButton.vue'
import { useFormMessage } from '@/composables/forms/useFormMessage'
import { onMounted, ref } from 'vue'
import { appointmentService } from '@/services/appointmentService'
import { AppointmentStatus, type Appointment } from '@/types/appointment'
import { useDateNavigation } from '@/composables/general/useDateNavigation'
import { formatDate, formatTime } from '@/utils/dateFormat'

const appointments = ref<Appointment[]>([])
const loading = ref(false)

const { message, clear: clearMessage, error: showError, success, fail } = useFormMessage()

const { selectedDate, isValidDate, changeDay } = useDateNavigation()

async function loadAppointments() {
  clearMessage()

  if (!isValidDate(selectedDate.value)) {
    showError('Vul een geldige datum in.')
    return
  }

  loading.value = true

  try {
    appointments.value = await appointmentService.getAppointments(selectedDate.value)
  } catch (err) {
    fail(err, 'Er is iets misgegaan bij het ophalen van de afspraken.')
  } finally {
    loading.value = false
  }
}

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

function getStatusLabel(status: AppointmentStatus): string {
  const statuses: Record<AppointmentStatus, string> = {
    [AppointmentStatus.Ingepland]: 'Ingepland',
    [AppointmentStatus.Geannuleerd]: 'Geannuleerd',
    [AppointmentStatus.Voltooid]: 'Voltooid',
  }

  return statuses[status]
}

async function reLoadAppointments(day: number) {
    changeDay(day)
    loadAppointments()
}

onMounted(loadAppointments)
</script>

<template>
  <div class="mx-auto max-w-6xl p-4 sm:p-6">
    <ContentCard max-width="7xl">
      <template #title>Mijn afspraken</template>
      <template #description> Bekijk de afspraken van een geselecteerde dag. </template>

      <FormMessage :message="message" class="mb-6" />

      <!-- Date Selection -->
      <div class="mb-6 mx-auto grid max-w-xl grid-cols-[auto_minmax(0,1fr)_auto] items-end gap-3">
        <BaseButton
          variant="secondary"
          aria-label="Vorige dag"
          class="min-h-11 min-w-11 px-3"
          data-testid="appointments-previous-day"
          @click="reLoadAppointments(-1)"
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
          data-testid="appointments-next-day"
          class="min-h-11 min-w-11 px-3"
          @click="reLoadAppointments(1)"
        >
          &rarr;
        </BaseButton>
      </div>

      <!-- Selected Date -->
      <p class="mb-4 text-sm text-gray-700">
        Afspraken op
        <time :datetime="selectedDate" data-testid="appointments-selected-date">
          {{ formatDate(selectedDate) }}
        </time>
      </p>

      <!-- Load -->
      <p
        v-if="loading"
        role="status"
        aria-live="polite"
        class="py-6 text-center text-gray-700"
        data-testid="appointments-loading"
      >
        Afspraken worden geladen...
      </p>

      <!-- Table -->
      <div
        v-else-if="appointments.length > 0"
        class="overflow-x-auto rounded-xl border border-gray-200 bg-white shadow-sm"
      >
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
              <td class="whitespace-nowrap px-5 py-4 text-gray-900 font-medium">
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
                {{ getStatusLabel(appointment.status) }}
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

      <!-- No Appointments -->
      <p
        v-else
        role="status"
        class="py-6 text-center text-sm text-gray-700"
        data-testid="appointments-empty"
      >
        Er zijn geen afspraken gevonden op deze datum.
      </p>
    </ContentCard>
  </div>
</template>
