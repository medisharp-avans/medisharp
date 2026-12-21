<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { HugeiconsIcon } from '@hugeicons/vue'
import { FilterRemoveIcon } from '@hugeicons/core-free-icons'
import BackLink from '@/components/elements/BackLink.vue'
import PaginationControls from '@/components/elements/PaginationControls.vue'
import SearchField from '@/components/elements/SearchField.vue'
import SortableColumnHeader from '@/components/elements/SortableColumnHeader.vue'
import { usePageShortcuts } from '@/composables/general/usePageShortcuts'
import FormMessage from '@/components/forms/FormMessage.vue'
import ConfirmDialog from '@/components/elements/ConfirmDialog.vue'
import BaseButton from '@/components/elements/BaseButton.vue'
import { useAuthStore } from '@/stores/auth'
import { useFormMessage } from '@/composables/forms/useFormMessage'
import SelectField from '@/components/forms/SelectField.vue'
import { useCancelAppointment } from '@/composables/appointments/useCancelAppointment'
import { useRescheduleAppointment } from '@/composables/appointments/useRescheduleAppointment'
import { Feature, isFeatureEnabled } from '@/features'
import { appointmentService } from '@/services/appointmentService'
import { messageOf } from '@/composables/api/types'
import {
  APPOINTMENT_STATUS_LABELS,
  appointmentDescription,
  counterpartColumns,
  formatAppointmentDate,
  formatAppointmentTime,
  slotLabel,
  statusBadgeClass,
  statusLabel,
} from '@/utils/appointmentFormat'
import type { OverdueReferralAppointmentsPage } from '@/types/appointment'
import type {
  AppointmentOverviewItem,
  AppointmentStatus,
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
const isAdministration = computed(() => role.value === 'Ziekenhuismedewerker')

/**
 * On small screens every row is shown as a card: the cells are stacked and each one gets its
 * column name in front of it (from data-label), because the table headers are hidden there.
 * From md up it is a normal table again.
 */
const cellClass =
  'flex gap-3 py-1 before:w-28 before:shrink-0 before:font-semibold before:content-[attr(data-label)] md:table-cell md:px-4 md:py-3 md:before:content-none'

const description = computed(() =>
  role.value === 'Ziekenhuismedewerker'
    ? 'Alle afspraken van de afgelopen 30 en de komende 90 dagen.'
    : 'Uw afspraken van de afgelopen 30 en de komende 90 dagen.',
)

const appointments = ref<AppointmentOverviewItem[]>([])
const loading = ref(false)
const loadError = ref<string | null>(null)

const { message, success } = useFormMessage()

// ----- Search, status filter, sort and paging -----
// Same controls as the claims overview, but done here: the API returns the whole period at once.
const PAGE_SIZE = 20
type SortField = 'startTime' | 'patientName' | 'specialistName' | 'specialism' | 'status'

const search = ref('')
/** Only appointments with this status; '' shows all appointments. */
const DEFAULT_STATUS: AppointmentStatus = 'Ingepland'
const statusFilter = ref<AppointmentStatus | ''>(DEFAULT_STATUS)
/** Without a sort column: by status (most important first), then by date as the server sends it. */
const sortBy = ref<SortField | null>(null)
const sortDescending = ref(false)
const page = ref(1)

const STATUS_ORDER: AppointmentStatus[] = [
  'Ingepland',
  'Geannuleerd',
  'TeLaatGeannuleerd',
  'Voltooid',
]
const byStatus = (a: AppointmentOverviewItem, b: AppointmentOverviewItem) =>
  STATUS_ORDER.indexOf(a.status) - STATUS_ORDER.indexOf(b.status)

const statusOptions = Object.entries(APPOINTMENT_STATUS_LABELS).map(([value, label]) => ({
  value: value as AppointmentStatus,
  label,
}))

const sortColumns = computed(() => {
  const all: { field: SortField; label: string }[] = [
    { field: 'patientName', label: 'Patiënt' },
    { field: 'specialistName', label: 'Specialist' },
    { field: 'specialism', label: 'Specialisme' },
    { field: 'status', label: 'Status' },
  ]
  return all.filter(
    (column) =>
      (column.field !== 'patientName' || columns.value.includes('patient')) &&
      (column.field !== 'specialistName' || columns.value.includes('specialist')),
  )
})

const filtered = computed(() => {
  const term = search.value.trim().toLowerCase()
  const rows = appointments.value.filter(
    (item) =>
      (statusFilter.value === '' || item.status === statusFilter.value) &&
      [
        ...columns.value.map((column) =>
          column === 'patient' ? item.patientName : item.specialistName,
        ),
        item.specialism,
        formatAppointmentDate(item.startTime),
      ].some((value) => value.toLowerCase().includes(term)),
  )

  const field = sortBy.value
  if (!field) return rows.sort(byStatus)
  const direction = sortDescending.value ? -1 : 1
  return rows.sort(
    (a, b) =>
      direction * (field === 'status' ? byStatus(a, b) : a[field].localeCompare(b[field], 'nl')),
  )
})

const totalPages = computed(() => Math.ceil(filtered.value.length / PAGE_SIZE))
const visible = computed(() =>
  filtered.value.slice((page.value - 1) * PAGE_SIZE, page.value * PAGE_SIZE),
)

// A new search or sort starts at page 1 again; a shorter list must not leave an empty page.
watch([search, statusFilter, sortBy, sortDescending], () => {
  page.value = 1
})
watch(totalPages, (total) => {
  page.value = Math.min(page.value, Math.max(total, 1))
})

function toggleSort(field: SortField) {
  if (sortBy.value === field) {
    sortDescending.value = !sortDescending.value
  } else {
    sortBy.value = field
    sortDescending.value = false
  }
}

const hasFilters = computed(
  () =>
    search.value.trim() !== '' || statusFilter.value !== DEFAULT_STATUS || sortBy.value !== null,
)

function resetFilters() {
  search.value = ''
  statusFilter.value = DEFAULT_STATUS
  sortBy.value = null
  sortDescending.value = false
}

usePageShortcuts([
  {
    key: 'k',
    description: 'Zoeken',
    allowInInput: true,
    run: () => document.getElementById('appointments-search')?.focus(),
  },
  {
    key: 'ArrowLeft',
    description: 'Vorige pagina',
    run: () => {
      if (page.value > 1) page.value -= 1
    },
  },
  {
    key: 'ArrowRight',
    description: 'Volgende pagina',
    run: () => {
      if (page.value < totalPages.value) page.value += 1
    },
  },
])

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

const overdue = ref<OverdueReferralAppointmentsPage>({ items: [], hasNextPage: false })
const noticePage = ref(1)
const noticesLoading = ref(false)
const noticesError = ref('')
const dateFormat = new Intl.DateTimeFormat('nl-NL', { dateStyle: 'medium', timeStyle: 'short' })

async function loadNotices(target: number) {
  noticePage.value = target
  noticesLoading.value = true
  noticesError.value = ''
  try {
    overdue.value = await appointmentService.getOverdueReferralAppointments(target)
  } catch {
    noticesError.value = 'De termijnmeldingen konden niet worden opgehaald.'
  } finally {
    noticesLoading.value = false
  }
}

async function reloadAppointmentData() {
  await Promise.all([loadAppointments(), isAdministration.value ? loadNotices(1) : undefined])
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

    <div
      v-if="appointments.length > 0"
      class="mb-4 flex w-full max-w-3xl flex-wrap items-end gap-2"
    >
      <SearchField
        id="appointments-search"
        v-model="search"
        :placeholder="role === 'Specialist' ? 'Patiënt of datum' : 'Naam of datum'"
        class="min-w-0 basis-full sm:basis-auto sm:flex-1"
        data-testid="appointments-search"
      />
      <div class="min-w-0 flex-1 sm:w-56 sm:flex-none">
        <SelectField
          id="appointments-status-filter"
          v-model="statusFilter"
          label="Status"
          :options="statusOptions"
          empty-label="Alle statussen"
          class="h-10"
          data-testid="appointments-status-filter"
        />
      </div>
      <button
        type="button"
        :disabled="!hasFilters"
        class="inline-flex h-10 w-10 shrink-0 items-center justify-center rounded-xl border border-gray-300 bg-white text-gray-700 hover:bg-gray-100 cursor-pointer focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600 disabled:cursor-not-allowed disabled:opacity-40 disabled:hover:bg-white"
        title="Zoeken, statusfilter en sortering wissen"
        aria-label="Zoeken, statusfilter en sortering wissen"
        data-testid="appointments-reset-filters"
        @click="resetFilters"
      >
        <HugeiconsIcon :icon="FilterRemoveIcon" class="w-5 h-5" aria-hidden="true" />
      </button>
    </div>

    <FormMessage :message="message" testid="appointments-message" class="mb-3" />

    <p v-if="loading && appointments.length === 0" role="status" data-testid="appointments-loading">
      Afspraken worden geladen...
    </p>

    <p v-else-if="loadError" role="alert" data-testid="appointments-error" class="text-red-700">
      De afspraken konden niet worden geladen. {{ loadError }}
    </p>

    <p v-else-if="appointments.length === 0" data-testid="appointments-empty">
      Er zijn geen afspraken in deze periode.
    </p>

    <p v-else-if="filtered.length === 0" data-testid="appointments-no-results">
      Geen afspraken gevonden met deze zoekterm of status.
    </p>

    <template v-else>
      <div
        class="md:overflow-x-auto md:rounded-2xl md:border md:border-gray-200 md:bg-white md:shadow-sm"
      >
        <table
          class="block w-full text-left text-sm md:table"
          data-testid="appointments-table"
          :aria-busy="loading"
        >
          <caption class="sr-only">
            Afspraken. Klik op een kolomkop om te sorteren.
          </caption>
          <thead class="hidden bg-gray-50 text-gray-700 md:table-header-group">
            <tr>
              <SortableColumnHeader
                label="Datum"
                :active="sortBy === 'startTime'"
                :descending="sortDescending"
                data-testid="appointments-sort-startTime"
                @sort="toggleSort('startTime')"
              />
              <th scope="col" class="px-4 py-3 font-semibold">Tijd</th>
              <SortableColumnHeader
                v-for="column in sortColumns"
                :key="column.field"
                :label="column.label"
                :active="sortBy === column.field"
                :descending="sortDescending"
                :data-testid="`appointments-sort-${column.field}`"
                @sort="toggleSort(column.field)"
              />
              <th scope="col" class="px-4 py-3 font-semibold">Acties</th>
            </tr>
          </thead>
          <tbody class="block space-y-3 md:table-row-group">
            <tr
              v-for="item in visible"
              :key="item.id"
              :data-testid="`appointment-row-${item.id}`"
              class="block rounded-2xl border border-gray-200 bg-white p-3 align-middle hover:bg-gray-100 md:table-row md:rounded-none md:border-0 md:border-t md:p-0"
            >
              <td :class="cellClass" class="whitespace-nowrap" data-label="Datum">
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
                  class="inline-flex items-center rounded-full border px-2 py-1 text-xs font-semibold whitespace-nowrap"
                  :class="statusBadgeClass(item.status)"
                >
                  {{ statusLabel(item.status) }}
                </span>
              </td>
              <td class="block pt-3 md:table-cell md:px-4 md:py-3">
                <div class="flex flex-wrap gap-2 md:flex-nowrap">
                  <BaseButton
                    v-if="rescheduleEnabled && item.canReschedule"
                    variant="secondary"
                    :data-testid="`appointment-reschedule-${item.id}`"
                    :aria-label="`Afspraak op ${appointmentDescription(item)} verzetten`"
                    @click="reschedule.start(item)"
                  >
                    Verzetten
                  </BaseButton>
                  <BaseButton
                    v-if="cancelEnabled && item.canCancel"
                    variant="danger"
                    :data-testid="`appointment-cancel-${item.id}`"
                    :aria-label="`Afspraak op ${appointmentDescription(item)} annuleren`"
                    @click="cancellation.start(item)"
                  >
                    Annuleren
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

      <PaginationControls
        v-model:page="page"
        :total-pages="totalPages"
        label="Paginering afspraken"
      />
    </template>

    <section
      v-if="isAdministration"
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
      <p v-else-if="overdue.items.length === 0" role="status">
        Geen termijnmeldingen op deze pagina.
      </p>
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
      <nav
        v-if="!noticesLoading && !noticesError && (noticePage > 1 || overdue.hasNextPage)"
        aria-label="Paginering termijnmeldingen"
        class="flex flex-wrap items-center gap-3"
      >
        <BaseButton v-if="noticePage > 1" variant="secondary" @click="loadNotices(noticePage - 1)">
          Vorige pagina
        </BaseButton>
        <span aria-live="polite">Pagina {{ noticePage }}</span>
        <BaseButton
          v-if="overdue.hasNextPage"
          variant="secondary"
          @click="loadNotices(noticePage + 1)"
        >
          Volgende pagina
        </BaseButton>
      </nav>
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
