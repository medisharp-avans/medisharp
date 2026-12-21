<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import ContentCard from '@/components/Layout/ContentCard.vue'
import FormMessage from '@/components/forms/FormMessage.vue'
import ConfirmDialog from '@/components/elements/ConfirmDialog.vue'
import BaseButton from '@/components/elements/BaseButton.vue'
import PaginationControls from '@/components/elements/PaginationControls.vue'
import { useAuthStore } from '@/stores/auth'
import { useFormMessage } from '@/composables/forms/useFormMessage'
import SelectField from '@/components/forms/SelectField.vue'
import { useCancelAppointment } from '@/composables/appointments/useCancelAppointment'
import { useRescheduleAppointment } from '@/composables/appointments/useRescheduleAppointment'
import { Feature, isFeatureEnabled } from '@/features'
import { appointmentService } from '@/services/appointmentService'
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
import type { OverdueReferralAppointment } from '@/types/appointment'
import type { PagedResult } from '@/types/pagination'
import type {
  AppointmentOverviewItem,
  CancelAppointmentResult,
  RescheduleAppointmentResult,
} from '@/types/appointmentOverview'

// Afsprakenoverzicht (AFS-04a): patiënt en specialist zien hun eigen afspraken, een
// ziekenhuismedewerker ziet alle afspraken. Geplande afspraken in de toekomst kunnen hier worden geannuleerd.

// Cancelling (AFS-04a) and rescheduling (AFS-04b) each have their own flag.
const cancelEnabled = isFeatureEnabled(Feature.AppointmentCancel)
const rescheduleEnabled = isFeatureEnabled(Feature.AppointmentReschedule)

const authStore = useAuthStore()
const role = computed(() => authStore.user?.role)
const columns = computed(() => counterpartColumns(role.value))
const canSeeOverdueNotices = computed(
  () =>
    role.value === 'Ziekenhuismedewerker' && isFeatureEnabled(Feature.AppointmentAutoScheduling),
)

/**
 * On small screens every row is shown as a card: the cells are stacked and each one gets its
 * column name in front of it (from data-label), because the table headers are hidden there.
 * From md up it is a normal table again.
 */
const cellClass =
  'flex gap-3 py-1 before:w-28 before:shrink-0 before:font-semibold before:content-[attr(data-label)] md:table-cell md:py-3 md:pr-4 md:before:content-none'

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
    appointments.value = await appointmentService.getAppointments()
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

// AFS-04b: een ziekenhuismedewerker (alle afspraken) of specialist (eigen afspraken) verzet een afspraak.
const reschedule = useRescheduleAppointment(onRescheduled)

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
  <ContentCard max-width="7xl">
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
                    @click="cancellation.start(item)"
                  >
                    Annuleren
                  </BaseButton>
                  <BaseButton
                    v-if="rescheduleEnabled && item.canReschedule"
                    variant="secondary"
                    :data-testid="`appointment-reschedule-${item.id}`"
                    :aria-label="`Afspraak op ${appointmentDescription(item)} verzetten`"
                    @click="reschedule.start(item)"
                  >
                    Verzetten
                  </BaseButton>
                  <span
                    v-if="
                      !(cancelEnabled && item.canCancel) &&
                      !(rescheduleEnabled && item.canReschedule)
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
      <div v-else class="overflow-x-auto rounded-xl border border-gray-200">
        <table class="w-full text-left text-sm">
          <caption class="sr-only">
            Afspraken buiten de streeftermijn
          </caption>
          <thead class="bg-gray-50">
            <tr>
              <th scope="col" class="p-3">Patiënt</th>
              <th scope="col" class="p-3">Specialisme</th>
              <th scope="col" class="p-3">Afspraak</th>
            </tr>
          </thead>
          <tbody class="divide-y divide-gray-200">
            <tr v-for="item in overdue.items" :key="item.referralId">
              <td class="p-3">{{ item.patientName || 'Naam onbekend' }}</td>
              <td class="p-3">{{ item.specialism }}</td>
              <td class="p-3">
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
