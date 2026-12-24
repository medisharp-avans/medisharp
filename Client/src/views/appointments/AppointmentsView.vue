<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import BackLink from '@/components/elements/BackLink.vue'
import BaseButton from '@/components/elements/BaseButton.vue'
import BaseInput from '@/components/elements/BaseInput.vue'
import ConfirmDialog from '@/components/elements/ConfirmDialog.vue'
import PaginationControls from '@/components/elements/PaginationControls.vue'
import FormMessage from '@/components/forms/FormMessage.vue'
import SelectField from '@/components/forms/SelectField.vue'
import DayAppointmentsTable from '@/components/appointments/DayAppointmentsTable.vue'
import PeriodAppointmentsTable from '@/components/appointments/PeriodAppointmentsTable.vue'
import { useCancelAppointment } from '@/composables/appointments/useCancelAppointment'
import { useRescheduleAppointment } from '@/composables/appointments/useRescheduleAppointment'
import { useFormMessage } from '@/composables/forms/useFormMessage'
import { useDateNavigation } from '@/composables/general/useDateNavigation'
import { messageOf } from '@/composables/api/types'
import { Feature, isFeatureEnabled } from '@/features'
import { appointmentService } from '@/services/appointmentService'
import { useAuthStore } from '@/stores/auth'
import {
  AppointmentStatus,
  type Appointment,
  type OverdueReferralAppointment,
} from '@/types/appointment'
import type {
  AppointmentOverviewItem,
  CancelAppointmentResult,
  RescheduleAppointmentResult,
} from '@/types/appointmentOverview'
import type { PagedResult } from '@/types/pagination'
import { appointmentDescription, slotLabel } from '@/utils/appointmentFormat'
import { formatDate } from '@/utils/dateFormat'

// Appointments overview: the last 30 / next 90 days (AFS-04a/b, patient, specialist and hospital
// staff) or, for a specialist, the appointments of one selected day (ZKH-03).

type ViewMode = 'period' | 'day'

const authStore = useAuthStore()
const role = computed(() => authStore.user?.role)
const canSeeOverdueNotices = computed(
  () =>
    role.value === 'Ziekenhuismedewerker' && isFeatureEnabled(Feature.AppointmentAutoScheduling),
)

const viewMode = ref<ViewMode>('period')
const periodAppointments = ref<AppointmentOverviewItem[]>([])
const dayAppointments = ref<Appointment[]>([])
const loading = ref(false)
const loadError = ref<string | null>(null)

const { message, clear: clearMessage, error: showError, success, fail } = useFormMessage()
const { selectedDate, isValidDate, changeDay } = useDateNavigation()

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
  await reloadAppointmentData()
}

const cancellation = useCancelAppointment(onCancelled)

async function onRescheduled(result: RescheduleAppointmentResult) {
  success(`De afspraak is verzet naar ${slotLabel(result)}.`)
  await reloadAppointmentData()
}

const reschedule = useRescheduleAppointment(onRescheduled)

async function completeAppointment(appointmentId: number): Promise<void> {
  clearMessage()
  try {
    const response = await appointmentService.updateAppointmentStatus(
      appointmentId,
      AppointmentStatus.Voltooid,
    )
    await reloadAppointmentData()
    success(response)
  } catch (err) {
    fail(err, 'Er is iets misgegaan bij het afronden van de afspraak.')
  }
}

async function changeSelectedDay(delta: number) {
  changeDay(delta)
  await loadAppointments()
}

/** The day of the first planned appointment that has not started yet, or null when there is none. */
function nextAppointmentDate(): string | null {
  const now = Date.now()
  const upcoming = periodAppointments.value
    .filter((item) => item.status === 'Ingepland' && new Date(item.startTime).getTime() >= now)
    .sort((a, b) => a.startTime.localeCompare(b.startTime))[0]
  return upcoming ? upcoming.startTime.slice(0, 10) : null
}

watch(viewMode, (mode) => {
  // The day table opens on the day of the next appointment instead of on today.
  if (mode === 'day') selectedDate.value = nextAppointmentDate() ?? selectedDate.value
  loadAppointments()
})

const overdue = ref<PagedResult<OverdueReferralAppointment> | null>(null)
const noticePage = ref(1)
const noticesLoading = ref(false)
const noticesError = ref('')
const dateFormat = new Intl.DateTimeFormat('nl-NL', { dateStyle: 'medium', timeStyle: 'short' })

async function loadNotices(target: number) {
  noticePage.value = target
  noticesLoading.value = true
  noticesError.value = ''
  try {
    const result = await appointmentService.getOverdueReferralAppointments(target)
    if (result.totalPages > 0 && target > result.totalPages) {
      noticePage.value = result.totalPages
      overdue.value = await appointmentService.getOverdueReferralAppointments(noticePage.value)
    } else {
      overdue.value = result
    }
  } catch {
    noticesError.value = 'De termijnmeldingen konden niet worden opgehaald.'
  } finally {
    noticesLoading.value = false
  }
}

async function reloadAppointmentData() {
  await Promise.all([loadAppointments(), canSeeOverdueNotices.value ? loadNotices(1) : undefined])
}

onMounted(reloadAppointmentData)
</script>

<template>
  <section class="p-2 sm:p-6 text-gray-900" aria-labelledby="appointments-title">
    <BackLink v-if="role === 'Specialist'" :to="{ name: 'Appointments' }" class="mb-4">
      Terug naar afspraken
    </BackLink>
    <header class="mb-6">
      <h1 id="appointments-title" class="text-2xl font-bold">Afspraken</h1>
      <p class="mt-2 text-gray-600">{{ description }}</p>
    </header>

    <div class="space-y-4">
      <FormMessage :message="message" testid="appointments-message" />

      <!-- Full period table or the table of one day. Only a specialist has a day table (ZKH-03). -->
      <div
        v-if="role === 'Specialist'"
        class="inline-flex rounded-lg border border-gray-200 bg-white p-1"
      >
        <button
          type="button"
          data-testid="appointments-mode-period"
          class="cursor-pointer rounded-md px-3 py-1.5 text-sm font-medium"
          :class="viewMode === 'period' ? 'bg-blue-600 text-white' : 'text-gray-700'"
          @click="viewMode = 'period'"
        >
          Volledige tabel (-30 / +90 dagen)
        </button>
        <button
          type="button"
          data-testid="appointments-mode-day"
          class="cursor-pointer rounded-md px-3 py-1.5 text-sm font-medium"
          :class="viewMode === 'day' ? 'bg-blue-600 text-white' : 'text-gray-700'"
          @click="viewMode = 'day'"
        >
          Dagtabel
        </button>
      </div>

      <!-- Day navigation, only in the day table -->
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

      <p v-else-if="loadError" role="alert" data-testid="appointments-error" class="text-red-700">
        De afspraken konden niet worden geladen. {{ loadError }}
      </p>

      <PeriodAppointmentsTable
        v-else-if="viewMode === 'period'"
        :appointments="periodAppointments"
        :role="role"
        :loading="loading"
        @cancel="cancellation.start($event)"
        @reschedule="reschedule.start($event)"
      />

      <DayAppointmentsTable
        v-else
        :appointments="dayAppointments"
        @complete="completeAppointment($event)"
      />
    </div>

    <section
      v-if="canSeeOverdueNotices"
      class="mt-6 space-y-4 border-t border-gray-200 pt-6"
      aria-labelledby="overdue-referrals-title"
    >
      <h3 id="overdue-referrals-title" class="text-lg font-semibold">Streeftermijn overschreden</h3>
      <p class="text-gray-600">
        Afspraken die automatisch meer dan drie weken na ontvangst van de verwijzing zijn ingepland.
      </p>
      <p v-if="noticesLoading" role="status">Termijnmeldingen laden…</p>
      <div v-else-if="noticesError" class="space-y-2">
        <p role="alert">{{ noticesError }}</p>
        <BaseButton variant="secondary" @click="loadNotices(noticePage)"
          >Opnieuw proberen</BaseButton
        >
      </div>
      <p v-else-if="!overdue?.items.length" role="status">Geen termijnmeldingen op deze pagina.</p>
      <div v-else class="overflow-x-auto rounded-2xl border border-gray-200 bg-white shadow-sm">
        <table class="w-full text-left text-sm">
          <caption class="sr-only">
            Afspraken buiten de streeftermijn
          </caption>
          <thead class="bg-gray-50 text-gray-700">
            <tr>
              <th scope="col" class="px-4 py-3 font-semibold">Patiënt</th>
              <th scope="col" class="px-4 py-3 font-semibold">Specialisme</th>
              <th scope="col" class="px-4 py-3 font-semibold">Afspraak</th>
            </tr>
          </thead>
          <tbody class="divide-y divide-gray-200">
            <tr v-for="item in overdue.items" :key="item.referralId">
              <td class="px-4 py-3">{{ item.patientName || 'Naam onbekend' }}</td>
              <td class="px-4 py-3">{{ item.specialism }}</td>
              <td class="px-4 py-3">
                <time :datetime="item.startTime">{{
                  dateFormat.format(new Date(item.startTime))
                }}</time>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
      <PaginationControls
        v-if="overdue && !noticesError"
        :page="noticePage"
        :total-pages="overdue.totalPages"
        :loading="noticesLoading"
        label="Paginering termijnmeldingen"
        @update:page="loadNotices"
      />
    </section>
  </section>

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
