<script setup lang="ts">
// Open referrals (verwijsbrieven) waiting for an appointment. Search, sort and paging happen on the server.
// Hospital staff see all open referrals, a GP only their own.
import { computed, ref, watch } from 'vue'
import axios from 'axios'
import { HugeiconsIcon } from '@hugeicons/vue'
import { FilterRemoveIcon } from '@hugeicons/core-free-icons'
import BackLink from '@/components/elements/BackLink.vue'
import PaginationControls from '@/components/elements/PaginationControls.vue'
import SearchField from '@/components/elements/SearchField.vue'
import SortableColumnHeader from '@/components/elements/SortableColumnHeader.vue'
import FormMessage from '@/components/forms/FormMessage.vue'
import SearchableSelect from '@/components/forms/SearchableSelect.vue'
import { useFormMessage } from '@/composables/forms/useFormMessage'
import { usePageShortcuts } from '@/composables/general/usePageShortcuts'
import { Feature, isFeatureEnabled } from '@/features'
import { getOpenReferrals } from '@/services/referrals'
import { useAuthStore } from '@/stores/auth'
import type { PagedResult } from '@/types/pagination'
import {
  referralUrgencies,
  referralUrgencyClasses,
  type OpenReferral,
  type OpenReferralQuery,
  type OpenReferralSortField,
  type ReferralUrgency,
} from '@/types/referrals'

const PAGE_SIZE = 20
const SEARCH_DELAY_MS = 300

const auth = useAuthStore()
const canSeePlanning = computed(
  () =>
    auth.user?.role === 'Ziekenhuismedewerker' &&
    isFeatureEnabled(Feature.AppointmentAutoScheduling),
)

const searchInput = ref('')
/** Only referrals with this urgency; '' shows all. */
const urgencyFilter = ref<ReferralUrgency | ''>('')
/** The text in the urgency select; the filter only changes when it is exactly one option. */
const urgencyText = ref('')
const search = ref('')
// No sort column: the server shows the oldest referral first.
const sortBy = ref<OpenReferralSortField | null>(null)
const sortDescending = ref(false)
const page = ref(1)

// ----- Loading the open referrals -----
const result = ref<PagedResult<OpenReferral> | null>(null)
const loading = ref(false)
const errorMessage = useFormMessage()

const query = computed<OpenReferralQuery>(() => ({
  search: search.value || undefined,
  urgency: urgencyFilter.value || undefined,
  sortBy: sortBy.value ?? undefined,
  sortDescending: sortBy.value ? sortDescending.value : undefined,
  page: page.value,
  pageSize: PAGE_SIZE,
}))

// Cancels the previous request, so a slow old answer never overwrites a newer one.
let controller: AbortController | null = null

async function loadReferrals() {
  controller?.abort()
  controller = new AbortController()
  const signal = controller.signal

  loading.value = true
  errorMessage.clear()
  try {
    result.value = await getOpenReferrals(query.value, signal)
  } catch (error) {
    if (axios.isCancel(error)) return
    result.value = null
    errorMessage.error(error instanceof Error ? error.message : 'Ophalen is mislukt.')
  } finally {
    if (!signal.aborted) loading.value = false
  }
}

watch(query, loadReferrals, { immediate: true })

const referrals = computed(() => result.value?.items ?? [])

// Wait until the user stops typing, so not every key press sends a request.
let searchTimer: ReturnType<typeof setTimeout> | undefined
watch(searchInput, (value) => {
  clearTimeout(searchTimer)
  searchTimer = setTimeout(() => {
    search.value = value.trim()
  }, SEARCH_DELAY_MS)
})

// A new search, filter or sort starts at page 1 again.
watch([search, urgencyFilter, sortBy, sortDescending], () => {
  page.value = 1
})

// ----- Sorting -----
const columns: { field: OpenReferralSortField; label: string }[] = [
  { field: 'Specialism', label: 'Specialisme' },
  { field: 'TreatmentCode', label: 'Behandelcode' },
  { field: 'Patient', label: 'Naam patiënt' },
  { field: 'Bsn', label: 'BSN' },
  { field: 'Urgency', label: 'Urgentie' },
]

function toggleSort(field: OpenReferralSortField) {
  if (sortBy.value === field) {
    sortDescending.value = !sortDescending.value
  } else {
    sortBy.value = field
    sortDescending.value = false
  }
}

const urgencyOptions = referralUrgencies.map((value) => ({ key: value, value }))
watch(urgencyText, (text) => {
  urgencyFilter.value = referralUrgencies.find((urgency) => urgency === text) ?? ''
})

// ----- Reset search, urgency filter and sort -----
const hasFilters = computed(
  () => searchInput.value.trim() !== '' || urgencyFilter.value !== '' || sortBy.value !== null,
)

function resetFilters() {
  clearTimeout(searchTimer)
  searchInput.value = ''
  search.value = ''
  urgencyText.value = ''
  urgencyFilter.value = ''
  sortBy.value = null
  sortDescending.value = false
}

// ----- Shortcuts (Ctrl + key), listed in the help icon in the header -----
usePageShortcuts([
  {
    key: 'k',
    description: 'Zoeken',
    allowInInput: true,
    run: () => document.getElementById('open-referrals-search')?.focus(),
  },
  { key: 'ArrowLeft', description: 'Vorige pagina', run: () => goToPage(page.value - 1) },
  { key: 'ArrowRight', description: 'Volgende pagina', run: () => goToPage(page.value + 1) },
])

function goToPage(target: number) {
  if (!loading.value && target >= 1 && target <= (result.value?.totalPages ?? 0))
    page.value = target
}

const BADGE =
  'inline-flex items-center px-2 py-1 rounded-full border text-xs font-semibold whitespace-nowrap'
const FALLBACK_BADGE = 'bg-gray-100 text-gray-800 border-gray-200'
</script>

<template>
  <section class="p-2 sm:p-6 text-gray-900" aria-labelledby="open-referrals-title">
    <BackLink :to="{ name: 'Referrals' }">Terug naar verwijsbrieven</BackLink>

    <header class="mt-2 mb-6">
      <h1 id="open-referrals-title" class="text-2xl font-bold">Open verwijzingen</h1>
      <p class="mt-2 max-w-3xl text-gray-700">
        Verwijzingen van huisartsen waarvoor nog geen afspraak is gepland.
      </p>
    </header>

    <div class="mb-4 flex w-full flex-wrap items-end gap-2 lg:flex-nowrap">
      <SearchField
        id="open-referrals-search"
        v-model="searchInput"
        placeholder="Patiënt, BSN, specialisme of behandelcode"
        class="min-w-0 basis-full sm:basis-auto sm:flex-1"
        data-testid="open-referrals-search"
      />
      <div class="min-w-36 flex-1 sm:w-56 sm:flex-none">
        <SearchableSelect
          id="open-referrals-urgency"
          v-model="urgencyText"
          label="Urgentie"
          :options="urgencyOptions"
          placeholder="Alle urgenties"
          allow-free-text
          class="h-10 rounded-xl! border-gray-300!"
          data-testid="open-referrals-urgency"
        />
      </div>
      <button
        type="button"
        :disabled="!hasFilters"
        class="inline-flex h-10 w-10 shrink-0 items-center justify-center rounded-xl border border-gray-300 bg-white text-gray-700 hover:bg-gray-100 cursor-pointer focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600 disabled:cursor-not-allowed disabled:opacity-40 disabled:hover:bg-white"
        title="Zoeken, urgentiefilter en sortering wissen"
        aria-label="Zoeken, urgentiefilter en sortering wissen"
        data-testid="open-referrals-reset-filters"
        @click="resetFilters"
      >
        <HugeiconsIcon :icon="FilterRemoveIcon" class="w-5 h-5" aria-hidden="true" />
      </button>
    </div>

    <p v-if="loading && !result" role="status" data-testid="open-referrals-loading">
      Verwijzingen laden…
    </p>
    <FormMessage
      v-else-if="errorMessage.message.value"
      :message="errorMessage.message.value"
      testid="open-referrals-error"
    />
    <p v-else-if="referrals.length === 0" data-testid="open-referrals-empty">
      {{
        search || urgencyFilter
          ? 'Geen open verwijzingen gevonden voor deze zoekopdracht.'
          : 'Geen open verwijzingen op deze pagina.'
      }}
    </p>

    <template v-else>
      <div class="overflow-x-auto bg-white rounded-2xl border border-gray-200 shadow-sm">
        <table
          class="w-full min-w-200 text-left text-sm"
          data-testid="open-referrals-table"
          :aria-busy="loading"
        >
          <caption class="sr-only">
            Open verwijzingen voor afspraakplanning. Klik op een kolomkop om te sorteren.
          </caption>
          <thead class="bg-gray-50 text-gray-700">
            <tr>
              <SortableColumnHeader
                v-for="column in columns"
                :key="column.field"
                :label="column.label"
                :active="sortBy === column.field"
                :descending="sortDescending"
                :data-testid="`open-referrals-sort-${column.field}`"
                @sort="toggleSort(column.field)"
              />
              <th v-if="canSeePlanning" scope="col" class="min-w-64 px-4 py-3 font-semibold">
                Planning
              </th>
            </tr>
          </thead>
          <tbody>
            <tr
              v-for="row in referrals"
              :key="row.id"
              class="border-t border-gray-200 hover:bg-gray-50"
            >
              <td class="px-4 py-3 font-medium whitespace-nowrap">{{ row.specialism }}</td>
              <td class="px-4 py-3 whitespace-nowrap">
                <span class="rounded-md bg-gray-100 px-2 py-0.5 font-mono text-sm text-gray-800">{{
                  row.treatmentCode
                }}</span>
              </td>
              <td class="min-w-48 px-4 py-3">{{ row.patientName }}</td>
              <td class="px-4 py-3 tabular-nums whitespace-nowrap text-gray-700">{{ row.bsn }}</td>
              <td class="px-4 py-3">
                <span :class="[BADGE, referralUrgencyClasses[row.urgency] ?? FALLBACK_BADGE]">{{
                  row.urgency
                }}</span>
              </td>
              <td v-if="canSeePlanning" class="min-w-64 px-4 py-3">
                <span
                  v-if="row.schedulingIssue === 'ExternalCalendarUnavailable'"
                  :class="[BADGE, 'bg-amber-100 text-amber-900 border-amber-300 whitespace-normal']"
                >
                  Externe agenda kon niet worden gecontroleerd.
                </span>
              </td>
            </tr>
          </tbody>
        </table>
      </div>

      <PaginationControls
        v-model:page="page"
        :total-pages="result?.totalPages ?? 0"
        :loading="loading"
        label="Paginering open verwijzingen"
      />
    </template>
  </section>
</template>
