<script setup lang="ts">
// The audit trail (PRI-02). Search, sort and paging happen on the server, like the claims overview.
// There is no automatic refresh: every time the page is loaded the server logs that the audit trail was viewed.
import { computed, ref, watch } from 'vue'
import axios from 'axios'
import { HugeiconsIcon } from '@hugeicons/vue'
import { FilterRemoveIcon } from '@hugeicons/core-free-icons'
import PaginationControls from '@/components/elements/PaginationControls.vue'
import SearchField from '@/components/elements/SearchField.vue'
import SortableColumnHeader from '@/components/elements/SortableColumnHeader.vue'
import BaseInput from '@/components/elements/BaseInput.vue'
import FormMessage from '@/components/forms/FormMessage.vue'
import SelectField from '@/components/forms/SelectField.vue'
import { useFormMessage } from '@/composables/forms/useFormMessage'
import { usePageShortcuts } from '@/composables/general/usePageShortcuts'
import { auditService } from '@/services/auditService'
import { ROLE_LABELS } from '@/stores/auth'
import {
  AUDIT_ACTIONS,
  auditActionClasses,
  auditRoleClasses,
  type AuditAction,
  type AuditLogEntry,
  type AuditLogQuery,
  type AuditSortField,
} from '@/types/auditLog'
import type { PagedResult } from '@/types/pagination'

const PAGE_SIZE = 20
const SEARCH_DELAY_MS = 300

const searchInput = ref('')
const patientInput = ref('')
const search = ref('')
const patient = ref('')
const action = ref<AuditAction | ''>('')
const fromDate = ref('')
const toDate = ref('')
// Newest first, like the server does without a sort column.
const sortBy = ref<AuditSortField | null>('Timestamp')
const sortDescending = ref(true)
const page = ref(1)

// ----- Loading the audit trail -----
const result = ref<PagedResult<AuditLogEntry> | null>(null)
const loading = ref(false)
const errorMessage = useFormMessage()

/** A date (yyyy-mm-dd) as the start of that day in local time, as a UTC moment. */
function startOfDay(date: string, addDays = 0): string | undefined {
  if (!date) return undefined
  const [year, month, day] = date.split('-').map(Number)
  return new Date(year!, month! - 1, day! + addDays).toISOString()
}

const query = computed<AuditLogQuery>(() => ({
  search: search.value || undefined,
  patient: patient.value || undefined,
  action: action.value || undefined,
  from: startOfDay(fromDate.value),
  // The end date counts too: search until the start of the next day.
  to: startOfDay(toDate.value, 1),
  sortBy: sortBy.value ?? undefined,
  sortDescending: sortBy.value ? sortDescending.value : undefined,
  page: page.value,
  pageSize: PAGE_SIZE,
}))

// Cancels the previous request, so a slow old answer never overwrites a newer one.
let controller: AbortController | null = null

async function loadLogs() {
  controller?.abort()
  controller = new AbortController()
  const signal = controller.signal

  loading.value = true
  errorMessage.clear()
  try {
    result.value = await auditService.getLogs(query.value, signal)
  } catch (err) {
    if (axios.isCancel(err)) return
    errorMessage.fail(err, 'De audit trail kon niet worden geladen. Probeer het later opnieuw.')
  } finally {
    if (!signal.aborted) loading.value = false
  }
}

watch(query, loadLogs, { immediate: true })

const entries = computed(() => result.value?.items ?? [])

// Wait until the user stops typing, so not every key press sends a request (and logs a view).
let searchTimer: ReturnType<typeof setTimeout> | undefined
// True while typed text has not been turned into a search yet (or the search is still running).
const searchPending = computed(
  () => searchInput.value.trim() !== search.value || patientInput.value.trim() !== patient.value,
)

watch([searchInput, patientInput], () => {
  clearTimeout(searchTimer)
  searchTimer = setTimeout(() => {
    search.value = searchInput.value.trim()
    patient.value = patientInput.value.trim()
  }, SEARCH_DELAY_MS)
})

// A new search, filter or sort starts at page 1 again.
watch([search, patient, action, fromDate, toDate, sortBy, sortDescending], () => {
  page.value = 1
})

// ----- Sorting -----
const columns: { field: AuditSortField | null; label: string }[] = [
  { field: 'Timestamp', label: 'Moment' },
  { field: 'User', label: 'Gebruiker' },
  { field: 'Role', label: 'Rol' },
  { field: 'Action', label: 'Actie' },
  { field: 'Entity', label: 'Gegeven' },
  { field: 'Patient', label: 'Patiënt' },
  { field: null, label: 'Details' },
]

function toggleSort(field: AuditSortField) {
  if (sortBy.value === field) {
    sortDescending.value = !sortDescending.value
  } else {
    sortBy.value = field
    sortDescending.value = field === 'Timestamp'
  }
}

const actionOptions = AUDIT_ACTIONS.map((value) => ({ value, label: value }))

// ----- Reset search, filters and sort -----
const hasFilters = computed(
  () =>
    searchInput.value.trim() !== '' ||
    patientInput.value.trim() !== '' ||
    action.value !== '' ||
    fromDate.value !== '' ||
    toDate.value !== '' ||
    sortBy.value !== 'Timestamp' ||
    !sortDescending.value,
)

function resetFilters() {
  clearTimeout(searchTimer)
  searchInput.value = ''
  patientInput.value = ''
  search.value = ''
  patient.value = ''
  action.value = ''
  fromDate.value = ''
  toDate.value = ''
  sortBy.value = 'Timestamp'
  sortDescending.value = true
}

// ----- Shortcuts (Ctrl + key), listed in the help icon in the header -----
usePageShortcuts([
  {
    key: 'k',
    description: 'Zoeken',
    allowInInput: true,
    run: () => document.getElementById('audit-search')?.focus(),
  },
  { key: 'ArrowLeft', description: 'Vorige pagina', run: () => goToPage(page.value - 1) },
  { key: 'ArrowRight', description: 'Volgende pagina', run: () => goToPage(page.value + 1) },
])

function goToPage(target: number) {
  if (!loading.value && target >= 1 && target <= (result.value?.totalPages ?? 0))
    page.value = target
}

// ----- Formatting -----
const dateTimeFormat = new Intl.DateTimeFormat('nl-NL', { dateStyle: 'short', timeStyle: 'medium' })
const formatMoment = (timestamp: string) => dateTimeFormat.format(new Date(timestamp))
const BADGE =
  'inline-flex items-center px-2 py-1 rounded-full border text-xs font-semibold whitespace-nowrap'
const FALLBACK_BADGE = 'bg-gray-100 text-gray-800 border-gray-200'
const roleLabel = (role: string) => ROLE_LABELS[role as keyof typeof ROLE_LABELS] ?? role

const hasActiveSearch = computed(
  () =>
    search.value !== '' ||
    patient.value !== '' ||
    action.value !== '' ||
    fromDate.value !== '' ||
    toDate.value !== '',
)
</script>

<template>
  <section
    class="p-2 sm:p-6 text-gray-900"
    aria-labelledby="audit-title"
    :aria-busy="loading || searchPending"
    data-testid="audit-page"
  >
    <header class="mb-6">
      <h1 id="audit-title" class="text-2xl font-bold">Audit trail</h1>
      <p class="mt-2 max-w-3xl text-gray-700">
        Wie heeft wanneer welk gegeven ingezien, toegevoegd, gewijzigd of verwijderd. Regels kunnen
        niet worden aangepast. Het bekijken van deze pagina wordt ook vastgelegd.
      </p>
    </header>

    <div
      class="mb-4 flex w-full flex-wrap items-end gap-2 lg:flex-nowrap"
      data-testid="audit-filters"
    >
      <SearchField
        id="audit-search"
        v-model="searchInput"
        placeholder="Gebruiker, soort gegeven of details"
        class="min-w-0 basis-full sm:basis-auto sm:flex-1"
        data-testid="audit-search"
      />
      <SearchField
        id="audit-patient"
        v-model="patientInput"
        label="Patiënt"
        placeholder="Naam of e-mailadres"
        class="min-w-0 basis-full sm:basis-auto sm:flex-1"
        data-testid="audit-filter-patient"
      />
      <div class="min-w-36 flex-1 sm:w-44 sm:flex-none">
        <SelectField
          id="audit-action"
          v-model="action"
          label="Actie"
          :options="actionOptions"
          empty-label="Alle acties"
          data-testid="audit-filter-action"
        />
      </div>
      <BaseInput
        v-model="fromDate"
        label="Vanaf"
        type="date"
        class="min-w-36 flex-1 gap-1! sm:w-40 sm:flex-none [&_input]:h-10 [&_input]:border-gray-300 [&_input]:py-0"
        data-testid="audit-filter-from"
      />
      <BaseInput
        v-model="toDate"
        label="Tot en met"
        type="date"
        class="min-w-36 flex-1 gap-1! sm:w-40 sm:flex-none [&_input]:h-10 [&_input]:border-gray-300 [&_input]:py-0"
        data-testid="audit-filter-to"
      />
      <button
        type="button"
        :disabled="!hasFilters"
        class="inline-flex h-10 w-10 shrink-0 items-center justify-center rounded-xl border border-gray-300 bg-white text-gray-700 hover:bg-gray-100 cursor-pointer focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600 disabled:cursor-not-allowed disabled:opacity-40 disabled:hover:bg-white"
        title="Zoeken, filters en sortering wissen"
        aria-label="Zoeken, filters en sortering wissen"
        data-testid="audit-reset-filters"
        @click="resetFilters"
      >
        <HugeiconsIcon :icon="FilterRemoveIcon" class="w-5 h-5" aria-hidden="true" />
      </button>
    </div>

    <p v-if="loading && !result" data-testid="audit-loading">De audit trail wordt geladen...</p>
    <FormMessage
      v-else-if="errorMessage.message.value"
      :message="errorMessage.message.value"
      testid="audit-error"
    />
    <p v-else-if="entries.length === 0" data-testid="audit-empty">
      {{
        hasActiveSearch
          ? 'Geen regels gevonden voor deze zoekopdracht.'
          : 'Er zijn nog geen regels in de audit trail.'
      }}
    </p>

    <template v-else>
      <p class="mb-2 text-sm text-gray-700" data-testid="audit-count" aria-live="polite">
        {{ result?.totalCount }} {{ result?.totalCount === 1 ? 'regel' : 'regels' }}
      </p>

      <div class="overflow-x-auto bg-white rounded-2xl border border-gray-200 shadow-sm">
        <table
          class="w-full min-w-240 text-left text-sm"
          data-testid="audit-table"
          :aria-busy="loading"
        >
          <caption class="sr-only">
            Regels van de audit trail. Klik op een kolomkop om te sorteren.
          </caption>
          <thead class="bg-gray-50 text-gray-700">
            <tr>
              <template v-for="column in columns" :key="column.label">
                <SortableColumnHeader
                  v-if="column.field"
                  :label="column.label"
                  :active="sortBy === column.field"
                  :descending="sortDescending"
                  :data-testid="`audit-sort-${column.field}`"
                  @sort="toggleSort(column.field)"
                />
                <th v-else scope="col" class="min-w-72 px-4 py-3 font-semibold whitespace-nowrap">
                  {{ column.label }}
                </th>
              </template>
            </tr>
          </thead>
          <tbody>
            <tr
              v-for="entry in entries"
              :key="entry.id"
              class="border-t border-gray-200 align-top"
              data-testid="audit-row"
            >
              <td class="px-4 py-3 whitespace-nowrap">{{ formatMoment(entry.timestamp) }}</td>
              <td class="min-w-56 px-4 py-3 wrap-anywhere">
                {{ entry.userEmail }} <span class="text-gray-600">(#{{ entry.userId }})</span>
              </td>
              <td class="px-4 py-3">
                <span :class="[BADGE, auditRoleClasses[entry.userRole] ?? FALLBACK_BADGE]">{{
                  roleLabel(entry.userRole)
                }}</span>
              </td>
              <td class="px-4 py-3">
                <span :class="[BADGE, auditActionClasses[entry.action] ?? FALLBACK_BADGE]">{{
                  entry.action
                }}</span>
              </td>
              <td class="min-w-40 px-4 py-3 wrap-anywhere">
                {{ entry.entityType
                }}<template v-if="entry.entityId"> #{{ entry.entityId }}</template>
              </td>
              <td class="px-4 py-3">{{ entry.patientId ?? '—' }}</td>
              <td class="min-w-72 px-4 py-3 text-gray-700 wrap-anywhere">
                {{ entry.details ?? '' }}
              </td>
            </tr>
          </tbody>
        </table>
      </div>

      <PaginationControls
        v-model:page="page"
        :total-pages="result?.totalPages ?? 0"
        :loading="loading"
        label="Paginering audit trail"
      />
    </template>
  </section>
</template>
