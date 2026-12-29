<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import PaginationControls from '@/components/elements/PaginationControls.vue'
import ResetFiltersButton from '@/components/elements/ResetFiltersButton.vue'
import StatusBadge from '@/components/elements/StatusBadge.vue'
import SearchField from '@/components/elements/SearchField.vue'
import SortableColumnHeader from '@/components/elements/SortableColumnHeader.vue'
import BaseButton from '@/components/elements/BaseButton.vue'
import SelectField from '@/components/forms/SelectField.vue'
import { usePageShortcuts } from '@/composables/general/usePageShortcuts'
import { Feature, isFeatureEnabled } from '@/features'
import type { UserRole } from '@/types/authentication'
import type { AppointmentOverviewItem, AppointmentStatus } from '@/types/appointmentOverview'
import {
  APPOINTMENT_STATUS_LABELS,
  appointmentDescription,
  counterpartColumns,
  formatAppointmentDate,
  formatAppointmentTime,
  statusBadgeClass,
  statusLabel,
} from '@/utils/appointmentFormat'

// Overview of the appointments of the last 30 and next 90 days (AFS-04a/b), with search, status
// filter, sorting and paging. A patient gets all their own appointments (PAT-02b).
// The parent loads the appointments and handles cancel/reschedule.

// Cancelling (AFS-04a) and rescheduling (AFS-04b) each have their own flag.
const cancelEnabled = isFeatureEnabled(Feature.AppointmentCancel)
const rescheduleEnabled = isFeatureEnabled(Feature.AppointmentReschedule)

const props = defineProps<{
  appointments: AppointmentOverviewItem[]
  role?: UserRole
  loading?: boolean
}>()

const emit = defineEmits<{
  cancel: [item: AppointmentOverviewItem]
  reschedule: [item: AppointmentOverviewItem]
}>()

const columns = computed(() => counterpartColumns(props.role))
const isPatient = computed(() => props.role === 'Patient')

/**
 * On small screens every row is shown as a card: the cells are stacked and each one gets its
 * column name in front of it (from data-label), because the table headers are hidden there.
 * From md up it is a normal table again.
 */
const cellClass =
  'flex gap-3 py-1 before:w-28 before:shrink-0 before:font-semibold before:content-[attr(data-label)] md:table-cell md:px-4 md:py-3 md:before:content-none'

// ----- Search, status filter, sort and paging -----
// Same controls as the claims overview, but done here: the API returns the whole period at once.
const PAGE_SIZE = 20
type SortField = 'startTime' | 'patientName' | 'specialistName' | 'specialism' | 'status'

const search = ref('')
/** Only appointments with this status; '' shows all appointments. A patient starts with all of them. */
const defaultStatus = computed<AppointmentStatus | ''>(() => (isPatient.value ? '' : 'Ingepland'))
const statusFilter = ref<AppointmentStatus | ''>(defaultStatus.value)
/**
 * Without a sort column: by status (most important first), then by date as the server sends it.
 * For a patient: what is still to come first, then the rest with the newest on top.
 */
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

const isUpcoming = (item: AppointmentOverviewItem) =>
  item.status === 'Ingepland' && new Date(item.startTime).getTime() > Date.now()

function byUpcoming(a: AppointmentOverviewItem, b: AppointmentOverviewItem) {
  if (isUpcoming(a) !== isUpcoming(b)) return isUpcoming(a) ? -1 : 1
  const byDate = a.startTime.localeCompare(b.startTime)
  return isUpcoming(a) ? byDate : -byDate
}

// For a patient "Geannuleerd" also covers "Te laat geannuleerd", so that one is not a separate option.
const statusOptions = computed(() =>
  Object.entries(APPOINTMENT_STATUS_LABELS)
    .map(([value, label]) => ({ value: value as AppointmentStatus, label }))
    .filter((option) => !isPatient.value || option.value !== 'TeLaatGeannuleerd'),
)

function matchesStatus(status: AppointmentStatus) {
  if (statusFilter.value === '' || status === statusFilter.value) return true
  return isPatient.value && statusFilter.value === 'Geannuleerd' && status === 'TeLaatGeannuleerd'
}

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
  const rows = props.appointments.filter(
    (item) =>
      matchesStatus(item.status) &&
      [
        ...columns.value.map((column) =>
          column === 'patient' ? item.patientName : item.specialistName,
        ),
        item.specialism,
        formatAppointmentDate(item.startTime),
      ].some((value) => value.toLowerCase().includes(term)),
  )

  const field = sortBy.value
  if (!field) return rows.sort(isPatient.value ? byUpcoming : byStatus)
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
    search.value.trim() !== '' ||
    statusFilter.value !== defaultStatus.value ||
    sortBy.value !== null,
)

function resetFilters() {
  search.value = ''
  statusFilter.value = defaultStatus.value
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
</script>

<template>
  <div>
    <div
      v-if="appointments.length > 0"
      class="mb-4 flex w-full max-w-3xl flex-wrap items-end gap-2"
    >
      <div class="min-w-0 basis-full sm:flex-1">
        <SearchField
          id="appointments-search"
          v-model="search"
          :placeholder="role === 'Specialist' ? 'Patiënt of datum' : 'Naam of datum'"
          data-testid="appointments-search"
        />
      </div>
      <div class="min-w-0 flex-1 sm:w-56 sm:flex-none">
        <SelectField
          id="appointments-status-filter"
          v-model="statusFilter"
          label="Status"
          :options="statusOptions"
          empty-label="Alle statussen"
          data-testid="appointments-status-filter"
        />
      </div>
      <ResetFiltersButton
        :disabled="!hasFilters"
        label="Zoeken, statusfilter en sortering wissen"
        data-testid="appointments-reset-filters"
        @click="resetFilters"
      />
    </div>

    <p v-if="appointments.length === 0" data-testid="appointments-empty">
      {{ isPatient ? 'U heeft nog geen afspraken.' : 'Er zijn geen afspraken in deze periode.' }}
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
              <th v-if="isPatient" scope="col" class="px-4 py-3 font-semibold">Locatie</th>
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
                <StatusBadge
                  :data-testid="`appointment-status-${item.id}`"
                  :tone="statusBadgeClass(item.status)"
                >
                  {{ statusLabel(item.status) }}
                </StatusBadge>
                <span
                  v-if="isPatient && isUpcoming(item)"
                  :data-testid="`appointment-upcoming-${item.id}`"
                  class="ml-2 text-xs font-medium whitespace-nowrap text-blue-900"
                >
                  Komt nog
                </span>
              </td>
              <td v-if="isPatient" :class="cellClass" data-label="Locatie">{{ item.location }}</td>
              <td class="block pt-3 md:table-cell md:px-4 md:py-3">
                <div class="flex flex-wrap gap-2 md:flex-nowrap">
                  <BaseButton
                    v-if="rescheduleEnabled && item.canReschedule"
                    variant="secondary"
                    :data-testid="`appointment-reschedule-${item.id}`"
                    :aria-label="`Afspraak op ${appointmentDescription(item)} verzetten`"
                    @click="emit('reschedule', item)"
                  >
                    Verzetten
                  </BaseButton>
                  <BaseButton
                    v-if="cancelEnabled && item.canCancel"
                    variant="danger"
                    :data-testid="`appointment-cancel-${item.id}`"
                    :aria-label="`Afspraak op ${appointmentDescription(item)} annuleren`"
                    @click="emit('cancel', item)"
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
  </div>
</template>
