<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import axios from 'axios'
import ContentCard from '@/components/Layout/ContentCard.vue'
import ExpandableCard from '@/components/elements/ExpandableCard.vue'
import PaginationControls from '@/components/elements/PaginationControls.vue'
import { messageOf } from '@/composables/api/types'
import { useExpandable } from '@/composables/general/useExpandable'
import { dossierService } from '@/services/dossierService'
import { useAuthStore } from '@/stores/auth'
import type { PagedResult } from '@/types/pagination'
import type {
  ResearchResultItem,
  ResearchResultQuery,
  ResearchResultSortField,
  ResearchResultStatus,
  StatusFilter,
} from '@/types/patient'
import { formatDate, formatSize } from '@/utils/formatters'

const PAGE_SIZE = 10
const SEARCH_DELAY_MS = 300

const authStore = useAuthStore()

const searchInput = ref('')
const search = ref('')
const sortBy = ref<ResearchResultSortField>('released_at')
const sortDescending = ref(false)
const page = ref(1)

const result = ref<PagedResult<ResearchResultItem> | null>(null)
const loading = ref(false)
const error = ref<string | null>(null)

const statusFilter = ref<StatusFilter>('')

const results = computed(() => result.value?.items ?? [])
const totalCount = computed(() => result.value?.totalCount ?? 0)
const totalPages = computed(() => result.value?.totalPages ?? 0)

const isGeneralPractitionerView = computed(
  () => authStore.user?.role === 'Huisarts' || results.value.some((item) => Boolean(item.patient)),
)

const canFilterByStatus = computed(() => isGeneralPractitionerView.value)

const activeStatus = computed<StatusFilter | undefined>(() =>
  canFilterByStatus.value ? statusFilter.value || undefined : undefined,
)

watch(canFilterByStatus, (allowed) => {
  if (!allowed) {
    if (statusFilter.value) {
      statusFilter.value = ''
    }
    if (sortBy.value === 'status') {
      sortBy.value = 'released_at'
      sortDescending.value = false
    }
  }
})

const { isExpanded, toggle } = useExpandable()

const query = computed<ResearchResultQuery>(() => ({
  search: search.value || undefined,
  sortBy: sortBy.value,
  sortDescending: sortDescending.value,
  page: page.value,
  pageSize: PAGE_SIZE,
}))

let controller: AbortController | null = null

async function loadResults() {
  controller?.abort()
  controller = new AbortController()
  const signal = controller.signal

  loading.value = true
  error.value = null

  try {
    result.value = await dossierService.getResearchResults(query.value, activeStatus.value, signal)
    error.value = null
  } catch (err) {
    if (axios.isCancel(err)) return
    error.value = messageOf(err)
  } finally {
    if (!signal.aborted) loading.value = false
  }
}

const downloadingId = ref<string | null>(null)
const downloadError = ref<string | null>(null)

async function downloadAttachment(attachmentId: string, fileName: string) {
  downloadError.value = null
  downloadingId.value = attachmentId

  try {
    const blob = await dossierService.downloadAttachment(attachmentId)
    const objectUrl = URL.createObjectURL(blob)

    const link = document.createElement('a')
    link.href = objectUrl
    link.download = fileName
    document.body.appendChild(link)
    link.click()
    link.remove()

    URL.revokeObjectURL(objectUrl)
  } catch (err) {
    if (axios.isCancel(err)) return
    downloadError.value = await formatDownloadError(err)
  } finally {
    downloadingId.value = null
  }
}

async function formatDownloadError(err: unknown): Promise<string> {
  if (axios.isAxiosError(err) && err.response?.data instanceof Blob) {
    try {
      const text = await err.response.data.text()
      const parsed = JSON.parse(text) as { message?: string; title?: string }
      if (parsed.message) return parsed.message
      if (parsed.title) return parsed.title
    } catch {}
  }
  return messageOf(err)
}

watch([query, activeStatus], () => void loadResults(), { immediate: true })

let searchTimer: ReturnType<typeof setTimeout> | undefined
watch(searchInput, (value) => {
  clearTimeout(searchTimer)
  searchTimer = setTimeout(() => {
    search.value = value.trim()
  }, SEARCH_DELAY_MS)
})

function toggleSort(field: ResearchResultSortField) {
  if (sortBy.value === field) {
    sortDescending.value = !sortDescending.value
  } else {
    sortBy.value = field
    sortDescending.value = false
  }
}

watch([search, statusFilter, sortBy, sortDescending], () => {
  page.value = 1
})

function resetFilters() {
  clearTimeout(searchTimer)
  searchInput.value = ''
  search.value = ''
  statusFilter.value = ''
  sortBy.value = 'released_at'
  sortDescending.value = false
}

function isDefinitief(status: ResearchResultStatus): boolean {
  return status === 'Definitief' || status === 1
}

function formatStatus(status: ResearchResultStatus): string {
  if (status === 0) return 'Concept'
  if (status === 1) return 'Definitief'
  return status
}

const searchPlaceholder = computed(() =>
  isGeneralPractitionerView.value
    ? 'Zoek op type, uitslag, behandelaar, patiëntnaam, BSN of e-mail'
    : 'Zoek op type, uitslag, toelichting of behandelaar',
)
</script>

<template>
  <ContentCard max-width="7xl">
    <template #title>Onderzoeksresultaten</template>
    <template #description>
      Overzicht van de onderzoeksuitslagen. Klap een uitslag uit om de details en bijlagen te
      bekijken.
    </template>

    <div class="mb-4 flex flex-wrap items-center justify-between gap-2">
      <RouterLink
        :to="{ name: 'MedicalFile' }"
        data-testid="back-to-medical-file-link"
        class="inline-flex min-h-11 items-center rounded-lg border border-gray-300 bg-white px-3.5 py-2 text-sm font-medium text-sky-900 transition-colors hover:border-sky-900 hover:bg-sky-50 focus:outline-none focus-visible:ring-2 focus-visible:ring-sky-800 focus-visible:ring-offset-2"
      >
        ← Terug naar medisch dossier
      </RouterLink>

      <span data-testid="results-count" class="text-sm font-medium text-gray-700">
        {{ totalCount }} {{ totalCount === 1 ? 'uitslag' : 'uitslagen' }}
      </span>
    </div>

    <div class="mb-4 flex flex-wrap items-end gap-2">
      <div class="min-w-0 flex-1">
        <label for="research-results-search" class="mb-1 block text-xs font-semibold text-gray-700">
          Zoeken
        </label>
        <input
          id="research-results-search"
          v-model="searchInput"
          type="search"
          :placeholder="searchPlaceholder"
          data-testid="research-results-search"
          class="min-h-11 w-full rounded-xl border border-gray-300 bg-white px-3.5 py-2 text-sm text-gray-900 shadow-xs focus:border-blue-600 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600"
        />
      </div>

      <div v-if="canFilterByStatus" class="w-full sm:w-44">
        <label for="research-results-status" class="mb-1 block text-xs font-semibold text-gray-700">
          Status
        </label>
        <select
          id="research-results-status"
          v-model="statusFilter"
          data-testid="research-results-status"
          class="min-h-11 w-full rounded-xl border border-gray-300 bg-white px-3 py-2 text-sm text-gray-900 shadow-xs focus:border-blue-600 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600"
        >
          <option value="">Alle statussen</option>
          <option value="Definitief">Definitief</option>
          <option value="Concept">Concept</option>
        </select>
      </div>

      <div class="w-full sm:w-48">
        <label for="research-results-sort" class="mb-1 block text-xs font-semibold text-gray-700">
          Sorteren op
        </label>
        <select
          id="research-results-sort"
          :value="sortBy"
          data-testid="research-results-sort"
          class="min-h-11 w-full rounded-xl border border-gray-300 bg-white px-3 py-2 text-sm text-gray-900 shadow-xs focus:border-blue-600 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600"
          @change="
            toggleSort(($event.target as HTMLSelectElement).value as ResearchResultSortField)
          "
        >
          <option value="released_at">Vrijgegeven op</option>
          <option value="type">Onderzoekstype</option>
          <option v-if="canFilterByStatus" value="status">Status</option>
        </select>
      </div>

      <button
        type="button"
        data-testid="research-results-sort-direction"
        :aria-label="sortDescending ? 'Oplopend sorteren' : 'Aflopend sorteren'"
        class="inline-flex min-h-11 items-center rounded-xl border border-gray-300 bg-white px-3.5 py-2 text-sm font-medium text-gray-900 shadow-xs hover:bg-gray-100 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600 focus-visible:ring-offset-2"
        @click="sortDescending = !sortDescending"
      >
        {{ sortDescending ? '↑ Oplopend' : '↓ Aflopend' }}
      </button>

      <button
        v-if="
          searchInput ||
          search ||
          (canFilterByStatus && statusFilter) ||
          sortBy !== 'released_at' ||
          sortDescending
        "
        type="button"
        data-testid="research-results-reset"
        class="inline-flex min-h-11 items-center rounded-xl border border-gray-300 bg-white px-3.5 py-2 text-sm font-medium text-gray-700 shadow-xs hover:bg-gray-100 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600 focus-visible:ring-offset-2"
        @click="resetFilters"
      >
        Wissen
      </button>
    </div>

    <p
      v-if="loading && !result"
      data-testid="research-results-loading"
      class="text-sm text-gray-700"
    >
      Onderzoeksresultaten worden geladen...
    </p>

    <p
      v-else-if="error"
      role="alert"
      data-testid="research-results-error"
      class="rounded-xl border border-red-300 bg-red-50 p-4 text-sm font-medium text-red-900"
    >
      {{ error }}
    </p>

    <div
      v-else-if="results.length === 0"
      data-testid="empty-results-state"
      class="rounded-xl border border-gray-300 bg-white p-6 text-center text-gray-800"
    >
      {{
        search || (canFilterByStatus && statusFilter)
          ? 'Geen onderzoeksuitslagen gevonden voor de gekozen filters.'
          : 'Er zijn nog geen onderzoeksuitslagen beschikbaar in je dossier.'
      }}
    </div>

    <template v-else>
      <ul data-testid="research-results-list" class="flex flex-col gap-3">
        <li v-for="item in results" :key="item.id" :data-testid="`research-result-item-${item.id}`">
          <ExpandableCard
            :item-key="item.id"
            :expanded="isExpanded(item.id)"
            :data-testid="`research-result-card-${item.id}`"
            expand-label="Bekijk uitslag"
            collapse-label="Verberg uitslag"
            @toggle="toggle"
          >
            <template #summary>
              <div class="flex flex-wrap items-center gap-2">
                <span
                  :data-testid="`research-result-type-${item.id}`"
                  class="text-base font-semibold text-gray-900"
                >
                  {{ item.type }}
                </span>
                <span
                  :data-testid="`research-result-id-${item.id}`"
                  class="text-xs font-medium text-gray-700"
                >
                  #{{ item.id }}
                </span>
              </div>
              <div
                class="mt-1 flex flex-col gap-0.5 text-sm text-gray-700 sm:flex-row sm:items-center sm:gap-3"
              >
                <span :data-testid="`research-result-released-at-${item.id}`">
                  Vrijgegeven: {{ formatDate(item.releasedAt) ?? 'Nog niet vrijgegeven' }}
                </span>
                <span class="hidden sm:inline" aria-hidden="true">•</span>
                <span
                  :data-testid="`research-result-value-${item.id}`"
                  class="font-medium text-gray-900"
                >
                  Uitslag: {{ item.value }}
                </span>
              </div>
            </template>

            <template #badge>
              <span
                :data-testid="`research-result-status-${item.id}`"
                class="inline-flex items-center rounded-full border px-2.5 py-1 text-xs font-semibold"
                :class="
                  isDefinitief(item.status)
                    ? 'border-emerald-700/30 bg-emerald-50 text-emerald-950'
                    : 'border-amber-700/30 bg-amber-50 text-amber-950'
                "
              >
                {{ formatStatus(item.status) }}
              </span>
            </template>

            <template #details>
              <dl
                :data-testid="`research-result-details-${item.id}`"
                class="grid grid-cols-1 gap-3 sm:grid-cols-2"
              >
                <div>
                  <dt class="font-semibold text-gray-700">Onderzoek-ID</dt>
                  <dd class="mt-0.5 text-gray-900">#{{ item.id }}</dd>
                </div>
                <div>
                  <dt class="font-semibold text-gray-700">Status</dt>
                  <dd class="mt-0.5 text-gray-900">{{ formatStatus(item.status) }}</dd>
                </div>
                <div>
                  <dt class="font-semibold text-gray-700">Ingevoerd door</dt>
                  <dd
                    :data-testid="`research-result-author-${item.id}`"
                    class="mt-0.5 text-gray-900"
                  >
                    {{ item.enteredByName || 'Niet vermeld' }}
                  </dd>
                </div>
                <div>
                  <dt class="font-semibold text-gray-700">Vrijgegeven op</dt>
                  <dd class="mt-0.5 text-gray-900">
                    {{ formatDate(item.releasedAt) ?? 'Nog niet vrijgegeven' }}
                  </dd>
                </div>
                <template v-if="item.patient">
                  <div>
                    <dt class="font-semibold text-gray-700">Patiënt</dt>
                    <dd
                      :data-testid="`research-result-patient-name-${item.id}`"
                      class="mt-0.5 text-gray-900"
                    >
                      {{ item.patient.name || 'Niet vermeld' }}
                    </dd>
                  </div>
                  <div>
                    <dt class="font-semibold text-gray-700">BSN en e-mail</dt>
                    <dd
                      :data-testid="`research-result-patient-contact-${item.id}`"
                      class="mt-0.5 text-gray-900"
                    >
                      {{ item.patient.bsn || 'Geen BSN' }} •
                      {{ item.patient.email || 'Geen e-mail' }}
                    </dd>
                  </div>
                </template>
                <div class="sm:col-span-2">
                  <dt class="font-semibold text-gray-700">Waarde / uitkomst</dt>
                  <dd class="mt-0.5 font-medium text-gray-900">{{ item.value }}</dd>
                </div>
                <div class="sm:col-span-2">
                  <dt class="font-semibold text-gray-700">Toelichting</dt>
                  <dd
                    :data-testid="`research-result-note-${item.id}`"
                    class="mt-0.5 whitespace-pre-line leading-relaxed text-gray-900"
                  >
                    {{ item.note || 'Geen extra toelichting toegevoegd.' }}
                  </dd>
                </div>
              </dl>

              <div
                :data-testid="`research-result-attachments-${item.id}`"
                class="mt-4 border-t border-gray-200 pt-3.5"
              >
                <h3 class="text-sm font-semibold text-gray-900">Bijlagen</h3>

                <p
                  v-if="downloadError"
                  role="alert"
                  data-testid="attachment-download-error"
                  class="mt-2 rounded-lg border border-red-300 bg-red-50 px-3 py-2 text-xs font-medium text-red-900"
                >
                  {{ downloadError }}
                </p>

                <p
                  v-if="!item.attachments || item.attachments.length === 0"
                  :data-testid="`research-result-no-attachments-${item.id}`"
                  class="mt-1 text-gray-700"
                >
                  Geen bijlagen bij dit onderzoek.
                </p>

                <ul v-else class="mt-2 flex flex-col gap-2">
                  <li
                    v-for="file in item.attachments"
                    :key="file.id"
                    :data-testid="`attachment-item-${file.id}`"
                    class="flex flex-col justify-between gap-2 rounded-lg border border-gray-300 bg-white px-3 py-2 sm:flex-row sm:items-center"
                  >
                    <div class="min-w-0">
                      <p class="font-medium text-gray-900 break-all">{{ file.fileName }}</p>
                      <p class="text-xs text-gray-700">
                        {{ file.contentType }} • {{ formatSize(file.sizeInBytes) }} •
                        {{ formatDate(file.uploadedAt) }}
                      </p>
                    </div>

                    <button
                      type="button"
                      :data-testid="`download-attachment-${file.id}`"
                      :disabled="downloadingId === file.id"
                      class="inline-flex min-h-9 shrink-0 items-center justify-center rounded-lg border border-gray-300 bg-white px-3 py-1.5 text-xs font-semibold text-sky-900 transition-colors hover:border-sky-900 hover:bg-sky-50 focus:outline-none focus-visible:ring-2 focus-visible:ring-sky-800 focus-visible:ring-offset-2 disabled:cursor-not-allowed disabled:opacity-60"
                      @click="downloadAttachment(file.id, file.fileName)"
                    >
                      {{ downloadingId === file.id ? 'Downloaden...' : 'Downloaden' }}
                    </button>
                  </li>
                </ul>
              </div>
            </template>
          </ExpandableCard>
        </li>
      </ul>

      <PaginationControls
        v-model:page="page"
        :total-pages="totalPages"
        :loading="loading"
        label="Paginering onderzoeksresultaten"
      />
    </template>
  </ContentCard>
</template>
