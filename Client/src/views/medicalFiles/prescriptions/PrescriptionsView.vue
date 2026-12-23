<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import axios from 'axios'
import ContentCard from '@/components/Layout/ContentCard.vue'
import PaginationControls from '@/components/elements/PaginationControls.vue'
import SearchField from '@/components/elements/SearchField.vue'
import SortableColumnHeader from '@/components/elements/SortableColumnHeader.vue'
import { prescriptionService } from '@/services/prescriptionService'
import type { PagedResult } from '@/types/pagination'
import type { Prescription, PrescriptionQuery, PrescriptionSortField } from '@/types/prescription'

// PAT-02a: de patiënt ziet al zijn voorschrijvingen, ook van lang geleden.
// Zonder gekozen sortering geeft de server de nieuwste eerst.
const PAGE_SIZE = 20
const SEARCH_DELAY_MS = 300

const searchInput = ref('')
const search = ref('')
const sortBy = ref<PrescriptionSortField | null>(null)
const sortDescending = ref(false)
const page = ref(1)

const result = ref<PagedResult<Prescription> | null>(null)
const loading = ref(false)
const failed = ref(false)

const query = computed<PrescriptionQuery>(() => ({
  search: search.value || undefined,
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
  failed.value = false
  try {
    result.value = await prescriptionService.getMine(query.value, signal)
  } catch (err) {
    if (axios.isCancel(err)) return
    failed.value = true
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

// Nieuwe zoekterm of sortering begint weer op pagina 1
watch([search, sortBy, sortDescending], () => {
  page.value = 1
})

// Vaste kolommen, zodat elk gegeven altijd onder dezelfde kop staat. Kolommen met een field zijn sorteerbaar.
const columns: { label: string; field?: PrescriptionSortField; alignRight?: boolean }[] = [
  { label: 'Status' },
  { label: 'Medicijn', field: 'Medication' },
  { label: 'Dosering' },
  { label: 'Hoe vaak' },
  { label: 'Aantal doses', alignRight: true },
  { label: 'Periode', field: 'StartDate' },
  { label: 'Voorgeschreven door', field: 'Specialist' },
]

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
  <ContentCard max-width="6xl">
    <template #title>Mijn voorschrijvingen</template>
    <template #description
      >Alle medicijnen die u voorgeschreven heeft gekregen, de nieuwste bovenaan.</template
    >

    <div class="mb-4">
      <RouterLink
        :to="{ name: 'MedicalFile' }"
        data-testid="back-to-medical-file-link"
        class="inline-flex min-h-11 items-center rounded-lg border border-gray-300 bg-white px-3.5 py-2 text-sm font-medium text-sky-900 transition-colors hover:border-sky-900 hover:bg-sky-50 focus:outline-none focus-visible:ring-2 focus-visible:ring-sky-800 focus-visible:ring-offset-2"
      >
        ← Terug naar medisch dossier
      </RouterLink>
    </div>

    <div class="mb-4 max-w-md">
      <SearchField
        id="prescriptions-search"
        v-model="searchInput"
        placeholder="Medicijn of arts"
        data-testid="prescriptions-search"
      />
    </div>

    <p v-if="loading && !result" class="text-sm text-gray-600">Voorschrijvingen laden...</p>

    <p v-else-if="failed" role="alert" class="text-red-700" data-testid="prescriptions-error">
      Uw voorschrijvingen konden niet worden geladen. Probeer het later opnieuw.
    </p>

    <p
      v-else-if="prescriptions.length === 0"
      data-testid="prescriptions-empty"
      class="text-sm text-gray-600"
    >
      {{
        search
          ? 'Geen voorschrijvingen gevonden voor deze zoekterm.'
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
  </ContentCard>
</template>
