<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import axios from 'axios'
import BackLink from '@/components/elements/BackLink.vue'
import PaginationControls from '@/components/elements/PaginationControls.vue'
import ResetFiltersButton from '@/components/elements/ResetFiltersButton.vue'
import SearchField from '@/components/elements/SearchField.vue'
import SortableColumnHeader from '@/components/elements/SortableColumnHeader.vue'
import SelectField from '@/components/forms/SelectField.vue'
import PageHeader from '@/components/Layout/PageHeader.vue'
import { useToastOnChange } from '@/composables/general/useToastOnChange'
import { prescriptionService } from '@/services/prescriptionService'
import type { PagedResult } from '@/types/pagination'
import type {
  Prescription,
  PrescriptionQuery,
  PrescriptionSortField,
  PrescriptionStatusFilter,
} from '@/types/prescription'

// PAT-02a: de patiënt ziet al zijn voorschrijvingen, ook van lang geleden.
// Zonder gekozen sortering geeft de server de lopende voorschrijvingen eerst, daarna de nieuwste.
const PAGE_SIZE = 20
const SEARCH_DELAY_MS = 300

const searchInput = ref('')
const search = ref('')
const statusFilter = ref<PrescriptionStatusFilter | ''>('')
const sortBy = ref<PrescriptionSortField | null>(null)
const sortDescending = ref(false)
const page = ref(1)

const result = ref<PagedResult<Prescription> | null>(null)
const loading = ref(false)
const loadError = ref<string | null>(null)
useToastOnChange(loadError, 'error', { testId: 'prescriptions-error' })

const query = computed<PrescriptionQuery>(() => ({
  search: search.value || undefined,
  status: statusFilter.value || undefined,
  sortBy: sortBy.value ?? undefined,
  sortDescending: sortBy.value ? sortDescending.value : undefined,
  page: page.value,
  pageSize: PAGE_SIZE,
}))

// Het vorige verzoek annuleren, zodat een traag oud antwoord nooit een nieuwer antwoord overschrijft
let controller: AbortController | null = null

async function load() {
  controller?.abort()
  controller = new AbortController()
  const signal = controller.signal

  loading.value = true
  loadError.value = null
  try {
    result.value = await prescriptionService.getMine(query.value, signal)
  } catch (err) {
    if (axios.isCancel(err)) return
    loadError.value = 'Uw voorschrijvingen konden niet worden geladen. Probeer het later opnieuw.'
  } finally {
    if (!signal.aborted) loading.value = false
  }
}

watch(query, load, { immediate: true })

const prescriptions = computed(() => result.value?.items ?? [])

// Pas zoeken als de gebruiker stopt met typen
let searchTimer: ReturnType<typeof setTimeout> | undefined
watch(searchInput, (value) => {
  clearTimeout(searchTimer)
  searchTimer = setTimeout(() => {
    search.value = value.trim()
  }, SEARCH_DELAY_MS)
})

// Nieuwe zoekterm, filter of sortering begint weer op pagina 1
watch([search, statusFilter, sortBy, sortDescending], () => {
  page.value = 1
})

// Vaste kolommen, zodat elk gegeven altijd onder dezelfde kop staat. Kolommen met een field zijn sorteerbaar.
const columns: { label: string; field?: PrescriptionSortField; alignRight?: boolean }[] = [
  { label: 'Status', field: 'Status' },
  { label: 'Medicijn', field: 'Medication' },
  { label: 'Dosering', field: 'Dosage' },
  { label: 'Hoe vaak', field: 'Frequency' },
  { label: 'Aantal doses', field: 'NumberOfDoses', alignRight: true },
  { label: 'Periode', field: 'StartDate' },
  { label: 'Voorgeschreven door', field: 'Specialist' },
]

const statusOptions: { value: PrescriptionStatusFilter; label: string }[] = [
  { value: 'Running', label: 'Lopend' },
  { value: 'Ended', label: 'Afgelopen' },
]

const hasFilters = computed(
  () => searchInput.value.trim() !== '' || statusFilter.value !== '' || sortBy.value !== null,
)

function resetFilters() {
  clearTimeout(searchTimer)
  searchInput.value = ''
  search.value = ''
  statusFilter.value = ''
  sortBy.value = null
  sortDescending.value = false
}

function toggleSort(field: PrescriptionSortField) {
  if (sortBy.value === field) {
    sortDescending.value = !sortDescending.value
  } else {
    sortBy.value = field
    sortDescending.value = false
  }
}

// 'yyyy-MM-dd' zelf uit elkaar halen, dan schuift de datum niet door een tijdzone
function formatDate(value: string): string {
  const [year, month, day] = value.split('-').map(Number)
  return `${day}-${month}-${year}`
}

function period(prescription: Prescription): string {
  const start = formatDate(prescription.startDate)
  return prescription.endDate
    ? `${start} t/m ${formatDate(prescription.endDate)}`
    : `vanaf ${start}`
}

function today(): string {
  const now = new Date()
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}`
}

/** Onderscheid tussen oude en huidige voorschrijvingen (feedback klant bij acceptatie). */
function isRunning(prescription: Prescription): boolean {
  return prescription.endDate === null || prescription.endDate >= today()
}
</script>

<template>
  <section
    class="p-2 sm:p-6 text-gray-900"
    aria-labelledby="prescriptions-title"
    :aria-busy="loading"
  >
    <BackLink :to="{ name: 'MedicalFile' }" data-testid="back-to-medical-file-link">
      Terug naar medisch dossier
    </BackLink>

    <PageHeader
      class="mt-2 mb-6"
      title="Mijn voorschrijvingen"
      title-id="prescriptions-title"
      description="Alle medicijnen die u voorgeschreven heeft gekregen: wat nog loopt eerst, daarna de nieuwste."
    />

    <div class="mb-4 flex w-full max-w-3xl flex-wrap items-end gap-2">
      <div class="min-w-0 basis-full sm:flex-1">
        <SearchField
          id="prescriptions-search"
          v-model="searchInput"
          placeholder="Medicijn of arts"
          data-testid="prescriptions-search"
        />
      </div>
      <div class="min-w-0 flex-1 sm:w-56 sm:flex-none">
        <SelectField
          id="prescriptions-status-filter"
          v-model="statusFilter"
          label="Status"
          :options="statusOptions"
          empty-label="Alle statussen"
          data-testid="prescriptions-status-filter"
        />
      </div>
      <ResetFiltersButton
        :disabled="!hasFilters"
        label="Zoeken, statusfilter en sortering wissen"
        data-testid="prescriptions-reset-filters"
        @click="resetFilters"
      />
    </div>

    <p v-if="loading && !result" class="text-gray-700">Voorschrijvingen laden...</p>

    <!-- The error itself is shown as a toast. -->
    <template v-else-if="loadError"></template>

    <p
      v-else-if="prescriptions.length === 0"
      data-testid="prescriptions-empty"
      class="text-gray-700"
    >
      {{
        search || statusFilter
          ? 'Geen voorschrijvingen gevonden met deze zoekterm of status.'
          : 'U heeft nog geen voorschrijvingen.'
      }}
    </p>

    <template v-else>
      <div class="overflow-x-auto rounded-2xl border border-gray-200 bg-white shadow-sm">
        <table class="w-full text-left text-sm" :aria-busy="loading">
          <caption class="sr-only">
            Uw voorschrijvingen. Klik op een kolomkop om te sorteren.
          </caption>
          <thead class="bg-gray-50 text-gray-700">
            <tr>
              <template v-for="column in columns" :key="column.label">
                <SortableColumnHeader
                  v-if="column.field"
                  :label="column.label"
                  :active="sortBy === column.field"
                  :descending="sortDescending"
                  :data-testid="`prescriptions-sort-${column.field}`"
                  @sort="toggleSort(column.field)"
                />
                <th
                  v-else
                  scope="col"
                  class="px-4 py-3"
                  :class="{ 'text-right': column.alignRight }"
                >
                  {{ column.label }}
                </th>
              </template>
            </tr>
          </thead>
          <tbody>
            <tr
              v-for="prescription in prescriptions"
              :key="prescription.id"
              class="border-t border-gray-200 align-top"
              :class="isRunning(prescription) ? '' : 'text-gray-600'"
              data-testid="prescription-row"
            >
              <td class="px-4 py-3">
                <span
                  class="inline-block rounded-full px-2 py-0.5 text-xs font-medium"
                  :class="
                    isRunning(prescription)
                      ? 'bg-green-100 text-green-800'
                      : 'bg-gray-100 text-gray-700'
                  "
                  data-testid="prescription-status"
                >
                  {{ isRunning(prescription) ? 'Lopend' : 'Afgelopen' }}
                </span>
              </td>
              <td class="px-4 py-3">
                <span class="font-semibold" data-testid="prescription-medication">{{
                  prescription.medication
                }}</span>
                <p v-if="prescription.instructions" class="mt-1 text-gray-600">
                  {{ prescription.instructions }}
                </p>
              </td>
              <td class="px-4 py-3 whitespace-nowrap" data-testid="prescription-dosage">
                {{ prescription.dosage ?? '' }}
              </td>
              <td class="px-4 py-3 whitespace-nowrap" data-testid="prescription-frequency">
                {{ prescription.frequency }}
              </td>
              <td class="px-4 py-3 text-right tabular-nums">{{ prescription.numberOfDoses }}</td>
              <td class="px-4 py-3 whitespace-nowrap" data-testid="prescription-period">
                {{ period(prescription) }}
              </td>
              <td class="px-4 py-3" data-testid="prescription-specialist">
                {{ prescription.specialistName }}
              </td>
            </tr>
          </tbody>
        </table>
      </div>

      <PaginationControls
        v-model:page="page"
        :total-pages="result?.totalPages ?? 0"
        :loading="loading"
        label="Paginering voorschrijvingen"
      />
    </template>
  </section>
</template>
