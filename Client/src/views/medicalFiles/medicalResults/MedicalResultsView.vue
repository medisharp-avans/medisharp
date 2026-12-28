<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import axios from 'axios'
import BackLink from '@/components/elements/BackLink.vue'
import BaseButton from '@/components/elements/BaseButton.vue'
import ExpandableCard from '@/components/elements/ExpandableCard.vue'
import PaginationControls from '@/components/elements/PaginationControls.vue'
import ResetFiltersButton from '@/components/elements/ResetFiltersButton.vue'
import SearchField from '@/components/elements/SearchField.vue'
import StatusBadge from '@/components/elements/StatusBadge.vue'
import SelectField from '@/components/forms/SelectField.vue'
import PageHeader from '@/components/Layout/PageHeader.vue'
import { messageOf } from '@/composables/api/types'
import { useExpandable } from '@/composables/general/useExpandable'
import { useToastOnChange } from '@/composables/general/useToastOnChange'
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
import { deliverFile, openViewerTab } from '@/utils/fileDownload'
import { formatDate, formatSize } from '@/utils/formatters'
import ConfirmDialog from '@/components/elements/ConfirmDialog.vue'

const PAGE_SIZE = 10
const SEARCH_DELAY_MS = 300

const router = useRouter()
const authStore = useAuthStore()

const searchInput = ref('')
const search = ref('')
const sortBy = ref<ResearchResultSortField>('released_at')
const sortDescending = ref(false)
const page = ref(1)

const result = ref<PagedResult<ResearchResultItem> | null>(null)
const loading = ref(false)
const error = ref<string | null>(null)
useToastOnChange(error, 'error', { testId: 'research-results-error' })

const deletingId = ref<number | null>(null)
const actionError = ref<string | null>(null)
useToastOnChange(actionError, 'error', { testId: 'research-result-action-error' })

const statusFilter = ref<StatusFilter>('')

const results = computed(() => result.value?.items ?? [])
const totalCount = computed(() => result.value?.totalCount ?? 0)
const totalPages = computed(() => result.value?.totalPages ?? 0)

const isSpecialistView = computed(() => authStore.user?.role === 'Specialist')

const isGeneralPractitionerView = computed(
  () =>
    !isSpecialistView.value &&
    (authStore.user?.role === 'Huisarts' || results.value.some((item) => Boolean(item.patient))),
)

const canFilterByStatus = computed(() => isGeneralPractitionerView.value || isSpecialistView.value)

const backTarget = computed(() =>
  isSpecialistView.value ? { name: 'ResearchResults' } : { name: 'MedicalFile' },
)

const backLabel = computed(() =>
  isSpecialistView.value ? 'Terug naar onderzoeksresultaten' : 'Terug naar medisch dossier',
)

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
useToastOnChange(downloadError, 'error', { testId: 'attachment-download-error' })

async function downloadAttachment(attachmentId: string, fileName: string, contentType: string) {
  downloadError.value = null
  downloadingId.value = attachmentId
  // A PDF opens in a new tab so the user can choose to save it; the tab is opened right away, from the click.
  const viewerTab = openViewerTab(contentType)

  try {
    const blob = await dossierService.downloadAttachment(attachmentId)
    deliverFile(blob, fileName, contentType, viewerTab)
  } catch (err) {
    viewerTab?.close()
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

function isDefinitief(status: ResearchResultStatus): boolean {
  return status === 'Definitief' || status === 1
}

function canModifyItem(item: ResearchResultItem): boolean {
  return isSpecialistView.value && !isDefinitief(item.status)
}

function editResult(item: ResearchResultItem) {
  if (!canModifyItem(item)) return
  // Pas de routenaam/params aan indien je een aparte Edit-route hebt gedefinieerd.
  void router.push({
    name: 'NewResearchResult',
    query: { editId: String(item.id) },
  })
}

const itemToDelete = ref<ResearchResultItem | null>(null)
const isDeleting = computed(() => deletingId.value !== null)

function requestDelete(item: ResearchResultItem) {
  if (!canModifyItem(item) || isDeleting.value) return
  actionError.value = null
  itemToDelete.value = item
}

function cancelDelete() {
  if (isDeleting.value) return
  itemToDelete.value = null
}

async function confirmDelete() {
  const target = itemToDelete.value
  if (!target || !canModifyItem(target) || isDeleting.value) return

  actionError.value = null
  deletingId.value = target.id

  try {
    await dossierService.deleteResearchResult(target.id)
    itemToDelete.value = null
    await loadResults()
  } catch (err) {
    if (axios.isCancel(err)) return
    actionError.value = messageOf(err)
  } finally {
    deletingId.value = null
  }
}

watch([query, activeStatus], () => void loadResults(), { immediate: true })

let searchTimer: ReturnType<typeof setTimeout> | undefined
watch(searchInput, (value) => {
  clearTimeout(searchTimer)
  searchTimer = setTimeout(() => {
    search.value = value.trim()
  }, SEARCH_DELAY_MS)
})

function setSort(field: ResearchResultSortField | '') {
  if (!field || sortBy.value === field) return
  sortBy.value = field
  sortDescending.value = false
}

const statusOptions: { value: Exclude<StatusFilter, ''>; label: string }[] = [
  { value: 'Definitief', label: 'Definitief' },
  { value: 'Concept', label: 'Concept' },
]

const sortOptions = computed<{ value: ResearchResultSortField; label: string }[]>(() => [
  { value: 'released_at', label: 'Vrijgegeven op' },
  { value: 'type', label: 'Onderzoekstype' },
  ...(canFilterByStatus.value ? [{ value: 'status' as const, label: 'Status' }] : []),
])

const hasFilters = computed(
  () =>
    searchInput.value !== '' ||
    search.value !== '' ||
    (canFilterByStatus.value && statusFilter.value !== '') ||
    sortBy.value !== 'released_at' ||
    sortDescending.value,
)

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

function formatStatus(status: ResearchResultStatus): string {
  if (status === 0) return 'Concept'
  if (status === 1) return 'Definitief'
  return status
}

const searchPlaceholder = computed(() =>
  isGeneralPractitionerView.value || isSpecialistView.value
    ? 'Zoek op type, uitslag, behandelaar, patiëntnaam, BSN of e-mail'
    : 'Zoek op type, uitslag, toelichting of behandelaar',
)
</script>

<template>
  <section class="p-2 sm:p-6 text-gray-900" aria-labelledby="research-results-title">
    <BackLink :to="backTarget" data-testid="back-to-medical-file-link">
      {{ backLabel }}
    </BackLink>

    <PageHeader
      class="mt-2 mb-6"
      title="Onderzoeksresultaten"
      title-id="research-results-title"
      :description="
        isSpecialistView
          ? 'Overzicht van uw aangemaakte onderzoeksresultaten. Klap een uitslag uit voor details en bijlagen, of bewerk en verwijder concepten.'
          : 'Overzicht van de onderzoeksuitslagen. Klap een uitslag uit om de details en bijlagen te bekijken.'
      "
    />

    <p data-testid="results-count" class="mb-3 text-sm font-medium text-gray-700">
      {{ totalCount }} {{ totalCount === 1 ? 'uitslag' : 'uitslagen' }}
    </p>

    <div class="mb-4 flex w-full flex-wrap items-end gap-2">
      <SearchField
        id="research-results-search"
        v-model="searchInput"
        :placeholder="searchPlaceholder"
        class="min-w-0 basis-full sm:basis-auto sm:flex-1"
        data-testid="research-results-search"
      />
      <div v-if="canFilterByStatus" class="min-w-0 flex-1 sm:w-48 sm:flex-none">
        <SelectField
          id="research-results-status"
          v-model="statusFilter"
          label="Status"
          :options="statusOptions"
          empty-label="Alle statussen"
          data-testid="research-results-status"
        />
      </div>
      <div class="min-w-0 flex-1 sm:w-48 sm:flex-none">
        <SelectField
          id="research-results-sort"
          :model-value="sortBy"
          label="Sorteren op"
          :options="sortOptions"
          data-testid="research-results-sort"
          @update:model-value="setSort"
        />
      </div>
      <BaseButton
        variant="secondary"
        data-testid="research-results-sort-direction"
        :aria-label="sortDescending ? 'Oplopend sorteren' : 'Aflopend sorteren'"
        @click="sortDescending = !sortDescending"
      >
        {{ sortDescending ? '↑ Oplopend' : '↓ Aflopend' }}
      </BaseButton>
      <ResetFiltersButton
        :disabled="!hasFilters"
        label="Zoek- en sorteerfilters wissen"
        data-testid="research-results-reset"
        @click="resetFilters"
      />
    </div>

    <p
      v-if="loading && !result"
      data-testid="research-results-loading"
      class="text-sm text-gray-700"
    >
      Onderzoeksresultaten worden geladen...
    </p>

    <!-- The error itself is shown as a toast. -->
    <template v-else-if="error"></template>

    <div
      v-else-if="results.length === 0"
      data-testid="empty-results-state"
      class="rounded-xl border border-gray-300 bg-white p-6 text-center text-gray-800"
    >
      {{
        search || (canFilterByStatus && statusFilter)
          ? 'Geen onderzoeksuitslagen gevonden voor de gekozen filters.'
          : isSpecialistView
            ? 'Je hebt nog geen onderzoeksresultaten aangemaakt.'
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
              <div class="flex items-center gap-1.5" @click.stop>
                <StatusBadge
                  :data-testid="`research-result-status-${item.id}`"
                  :tone="
                    isDefinitief(item.status)
                      ? 'border-emerald-700/30 bg-emerald-50 text-emerald-950'
                      : 'border-amber-700/30 bg-amber-50 text-amber-950'
                  "
                >
                  {{ formatStatus(item.status) }}
                </StatusBadge>

                <template v-if="canModifyItem(item)">
                  <button
                    type="button"
                    :data-testid="`edit-research-result-${item.id}`"
                    aria-label="Onderzoeksresultaat bewerken"
                    title="Bewerken"
                    class="inline-flex size-8 items-center justify-center rounded-lg border border-gray-300 bg-white text-gray-700 transition hover:bg-gray-50 hover:text-gray-900 focus:outline-none focus:ring-2 focus:ring-blue-500"
                    @click="editResult(item)"
                  >
                    <svg
                      viewBox="0 0 24 24"
                      fill="none"
                      stroke="currentColor"
                      stroke-width="2"
                      class="size-4"
                      aria-hidden="true"
                    >
                      <path
                        stroke-linecap="round"
                        stroke-linejoin="round"
                        d="M16.862 4.487l1.687-1.688a1.875 1.875 0 112.652 2.652L10.582 16.07a4.5 4.5 0 01-1.897 1.13L6 18l.8-2.685a4.5 4.5 0 011.13-1.897l8.932-8.931z"
                      />
                    </svg>
                  </button>

                  <button
                    type="button"
                    :data-testid="`delete-research-result-${item.id}`"
                    :disabled="isDeleting"
                    aria-label="Onderzoeksresultaat verwijderen"
                    title="Verwijderen"
                    class="inline-flex size-8 items-center justify-center rounded-lg border border-red-200 bg-white text-red-700 transition hover:bg-red-50 hover:text-red-800 focus:outline-none focus:ring-2 focus:ring-red-500 disabled:cursor-not-allowed disabled:opacity-50"
                    @click="requestDelete(item)"
                  >
                    <svg
                      viewBox="0 0 24 24"
                      fill="none"
                      stroke="currentColor"
                      stroke-width="2"
                      class="size-4"
                      aria-hidden="true"
                    >
                      <path
                        stroke-linecap="round"
                        stroke-linejoin="round"
                        d="M19 7l-.867 12.142A2 2 0 0116.138 21H7.862a2 2 0 01-1.995-1.858L5 7m5 4v6m4-6v6m1-10V4a1 1 0 00-1-1h-4a1 1 0 00-1 1v3M4 7h16"
                      />
                    </svg>
                  </button>
                </template>
              </div>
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

                    <BaseButton
                      variant="secondary"
                      size="sm"
                      :data-testid="`download-attachment-${file.id}`"
                      :disabled="downloadingId === file.id"
                      @click="downloadAttachment(file.id, file.fileName, file.contentType)"
                    >
                      {{ downloadingId === file.id ? 'Downloaden...' : 'Downloaden' }}
                    </BaseButton>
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
  </section>
  <ConfirmDialog
    :open="itemToDelete !== null"
    title="Concept verwijderen"
    confirm-label="Verwijderen"
    cancel-label="Terug"
    :loading="isDeleting"
    danger
    testid="delete-research-result-dialog"
    @confirm="confirmDelete"
    @cancel="cancelDelete"
  >
    <p v-if="itemToDelete">
      Weet je zeker dat je het concept
      <strong>{{ itemToDelete.type }} (#{{ itemToDelete.id }})</strong>
      wilt verwijderen? Bijbehorende bijlagen worden ook verwijderd. Deze actie kan niet ongedaan
      worden gemaakt.
    </p>
  </ConfirmDialog>
</template>
