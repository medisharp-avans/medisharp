<script setup lang="ts">
// Overview of all claims (DEC-01). Search, sort and paging happen on the server.
// The table is always sorted on a visible column; the server has no hidden default order.
import { computed, onMounted, ref, watch } from 'vue'
import axios from 'axios'
import { HugeiconsIcon } from '@hugeicons/vue'
import { AlertCircleIcon, SentIcon } from '@hugeicons/core-free-icons'
import BaseButton from '@/components/elements/BaseButton.vue'
import PaginationControls from '@/components/elements/PaginationControls.vue'
import ResetFiltersButton from '@/components/elements/ResetFiltersButton.vue'
import BaseTooltip from '@/components/elements/BaseTooltip.vue'
import SearchField from '@/components/elements/SearchField.vue'
import SelectionBar from '@/components/elements/SelectionBar.vue'
import SortableColumnHeader from '@/components/elements/SortableColumnHeader.vue'
import ClaimStatusBadge from '@/components/claims/ClaimStatusBadge.vue'
import StatusBadge from '@/components/elements/StatusBadge.vue'
import ClaimDetailsDialog from '@/components/claims/ClaimDetailsDialog.vue'
import SelectField from '@/components/forms/SelectField.vue'
import PageHeader from '@/components/Layout/PageHeader.vue'
import { messageOf } from '@/composables/api/types'
import { useToastOnChange } from '@/composables/general/useToastOnChange'
import { usePageShortcuts } from '@/composables/general/usePageShortcuts'
import { usePolling } from '@/composables/general/usePolling'
import { Feature, isFeatureEnabled } from '@/features'
import { claimService } from '@/services/claimService'
import {
  ClaimStatus,
  claimOutcomeClasses,
  claimOutcomeLabels,
  claimOutcomeOptions,
  claimStatusOptions,
  claimSubmitBlockTexts,
  type ClaimOutcome,
  type ClaimOverview,
  type ClaimOverviewQuery,
  type ClaimSortField,
  type ClaimSubmitBlock,
} from '@/types/claim'
import type { PagedResult } from '@/types/pagination'
import { formatDate } from '@/utils/dateFormat'
import { formatAmount } from '@/utils/numberformat'
import { dismissNotification, notifyError, notifySuccess } from '@/utils/notify'

// DEC-01 (submitting a batch) has its own flag; the overview itself is behind the 'claims' flag.
const canSubmit = isFeatureEnabled(Feature.ClaimsSubmit)

const PAGE_SIZE = 20
const SEARCH_DELAY_MS = 300
/** The insurer handles submitted claims in the background; refresh this often to show their new status. */
const REFRESH_INTERVAL_MS = 15_000

const searchInput = ref('')
/** Only claims with this status; '' shows all claims. */
const statusFilter = ref<ClaimStatus | ''>('')
/** Only claims with this outcome; '' shows all claims. */
const outcomeFilter = ref<ClaimOutcome | ''>('')
const search = ref('')
// The table is always sorted on a column the user can see (the arrow in the header), never "invisibly" by the server.
// Without a chosen status it is sorted on status: claims to review first, then ready to send, and so on.
// With a status that has an outcome (processed or handled manually) it is sorted on outcome: claims that need action first.
const DEFAULT_SORT: ClaimSortField = 'Status'
const sortBy = ref<ClaimSortField | null>(DEFAULT_SORT)
const sortDescending = ref(false)
const page = ref(1)
const selectedClaimId = ref<number | null>(null)

function openClaim(claim: ClaimOverview) {
  selectedClaimId.value = claim.id
}

function closeClaimDetails() {
  selectedClaimId.value = null
}

function updateClaimStatus(claimId: number, status: ClaimStatus, reviewedByName = '') {
  if (!result.value) return

  result.value = {
    ...result.value,
    items: result.value.items.map((claim) =>
      claim.id === claimId
        ? {
            ...claim,
            status,
            reviewedByName,
            lastModifiedAt: new Date().toISOString(),
          }
        : claim,
    ),
  }
}

function updateClaimAmount(claimId: number, difference: number) {
  if (!result.value) return

  result.value = {
    ...result.value,
    items: result.value.items.map((claim) =>
      claim.id === claimId
        ? {
            ...claim,
            totalAmount: Number((claim.totalAmount + difference).toFixed(2)),
          }
        : claim,
    ),
  }
}

// ----- Loading the overview -----
const result = ref<PagedResult<ClaimOverview> | null>(null)
const loading = ref(false)
const error = ref<string | null>(null)
useToastOnChange(
  () =>
    error.value ? 'De declaraties konden niet worden geladen. Probeer het later opnieuw.' : null,
  'error',
  { testId: 'claims-error' },
)

const query = computed<ClaimOverviewQuery>(() => ({
  search: search.value || undefined,
  status: statusFilter.value === '' ? undefined : statusFilter.value,
  outcome: outcomeFilter.value === '' ? undefined : outcomeFilter.value,
  sortBy: sortBy.value ?? undefined,
  sortDescending: sortBy.value ? sortDescending.value : undefined,
  page: page.value,
  pageSize: PAGE_SIZE,
}))

// Cancels the previous request, so a slow old answer never overwrites a newer one.
let controller: AbortController | null = null

/**
 * A background refresh shows no loading state and keeps the current list when it fails,
 * so the table does not flicker or disappear while the user is working with it.
 */
async function loadClaims(background = false) {
  controller?.abort()
  controller = new AbortController()
  const signal = controller.signal

  if (!background) {
    loading.value = true
    error.value = null
  }
  try {
    result.value = await claimService.getOverview(query.value, signal)
    error.value = null
  } catch (err) {
    if (axios.isCancel(err) || background) return
    error.value = messageOf(err)
  } finally {
    if (!signal.aborted && !background) loading.value = false
  }
}

watch(query, () => loadClaims(), { immediate: true })

// Separate request: the banner counts all claims to review, not only the ones on this page.
const toReviewCount = ref<number | null>(null)

async function loadToReviewCount() {
  try {
    toReviewCount.value = await claimService.getToReviewCount()
  } catch {
    // Only the banner depends on this number; without it the page still works.
    toReviewCount.value = null
  }
}

onMounted(loadToReviewCount)

// The most claims per batch comes from the server. Without it the button does not check the size,
// and the server still refuses a batch that is too big.
const maxBatchSize = ref<number | null>(null)

onMounted(async () => {
  if (!canSubmit) return
  try {
    maxBatchSize.value = await claimService.getMaxBatchSize()
  } catch {
    maxBatchSize.value = null
  }
})

const claims = computed(() => result.value?.items ?? [])

// Wait until the user stops typing, so not every key press sends a request.
let searchTimer: ReturnType<typeof setTimeout> | undefined
watch(searchInput, (value) => {
  clearTimeout(searchTimer)
  searchTimer = setTimeout(() => {
    search.value = value.trim()
  }, SEARCH_DELAY_MS)
})

// Picking a status sorts on the column that tells most about it, with the same button the user can click.
watch(statusFilter, (status) => {
  sortBy.value =
    status === ClaimStatus.Processed || status === ClaimStatus.HandledManually
      ? 'Outcome'
      : DEFAULT_SORT
  sortDescending.value = false
})

// A new search or sort starts at page 1 again.
watch([search, statusFilter, outcomeFilter, sortBy, sortDescending], () => {
  page.value = 1
})

// ----- Sorting -----
const columns: { field: ClaimSortField; label: string; alignRight?: boolean }[] = [
  { field: 'Id', label: 'Nummer', alignRight: true },
  { field: 'Status', label: 'Status' },
  { field: 'Outcome', label: 'Uitkomst' },
  { field: 'Patient', label: 'Patiënt' },
  { field: 'PolicyNumber', label: 'Polisnummer' },
  { field: 'LineCount', label: 'Behandelingen', alignRight: true },
  { field: 'TotalAmount', label: 'Totaalbedrag', alignRight: true },
  { field: 'ReviewedBy', label: 'Gecontroleerd door' },
  { field: 'CreatedAt', label: 'Aangemaakt' },
  { field: 'SubmittedAt', label: 'Ingediend op' },
  { field: 'LastModifiedAt', label: 'Laatst gewijzigd' },
]

function toggleSort(field: ClaimSortField) {
  if (sortBy.value === field) {
    sortDescending.value = !sortDescending.value
  } else {
    sortBy.value = field
    sortDescending.value = false
  }
}

// ----- Reset search, status filter and sort -----
const hasFilters = computed(
  () =>
    searchInput.value.trim() !== '' ||
    statusFilter.value !== '' ||
    outcomeFilter.value !== '' ||
    sortBy.value !== DEFAULT_SORT ||
    sortDescending.value,
)

function resetFilters() {
  clearTimeout(searchTimer)
  searchInput.value = ''
  statusFilter.value = ''
  outcomeFilter.value = ''
  search.value = ''
  sortBy.value = DEFAULT_SORT
  sortDescending.value = false
}

// ----- Selection (for adding claims to a batch, AC-DEC-01_5) -----
// Keyed by id, with the row itself, so the status of a selection on another page is still known.
const selectedClaims = ref<Map<number, ClaimOverview>>(new Map())

// Only claims that are ready to send can be added to a batch. Claims to review, submitted, processed
// or handled manually get no checkbox.
const isSelectable = (claim: ClaimOverview) => claim.status === ClaimStatus.ReadyToSend

const selectableOnPage = computed(() => claims.value.filter(isSelectable))

// A batch holds at most maxBatchSize claims, so no more can be selected than that (set by the server).
const selectionFull = computed(
  () => maxBatchSize.value !== null && selectedClaims.value.size >= maxBatchSize.value,
)

const anyOnPageSelected = computed(() =>
  selectableOnPage.value.some((c) => selectedClaims.value.has(c.id)),
)

// "All" is checked when every claim on the page is selected, or when the batch is full and the page has a selection:
// the select-all button then fills the batch as far as it goes.
const allOnPageSelected = computed(
  () =>
    selectableOnPage.value.length > 0 &&
    (selectableOnPage.value.every((c) => selectedClaims.value.has(c.id)) ||
      (selectionFull.value && anyOnPageSelected.value)),
)

/** A claim that is not selected yet cannot be selected once the batch is full. */
const isSelectDisabled = (claim: ClaimOverview) =>
  selectionFull.value && !selectedClaims.value.has(claim.id)

function toggleSelected(claim: ClaimOverview) {
  const next = new Map(selectedClaims.value)
  if (next.has(claim.id)) next.delete(claim.id)
  else if (!isSelectDisabled(claim)) next.set(claim.id, claim)
  selectedClaims.value = next
}

function toggleAllOnPage() {
  const next = new Map(selectedClaims.value)
  if (allOnPageSelected.value) {
    selectableOnPage.value.forEach((c) => next.delete(c.id))
  } else {
    // Select from the top of the page until the batch is full.
    for (const claim of selectableOnPage.value) {
      if (maxBatchSize.value !== null && next.size >= maxBatchSize.value) break
      next.set(claim.id, claim)
    }
  }
  selectedClaims.value = next
}

function clearSelection() {
  selectedClaims.value = new Map()
}

// A reloaded page has the latest status, so update the selected rows that are on it.
watch(claims, (rows) => {
  const next = new Map(selectedClaims.value)
  let changed = false
  for (const row of rows) {
    if (next.has(row.id)) {
      next.set(row.id, row)
      changed = true
    }
  }
  if (changed) selectedClaims.value = next
})

// ----- Why the selection cannot be submitted (shown as a tooltip on the disabled button) -----
// The server decides per claim whether it may be submitted (submitBlock); here it is only put into words.
const numbers = (list: ClaimOverview[]) => {
  const ids = list.map((c) => c.id)
  return ids.length === 1 ? `${ids[0]}` : `${ids.slice(0, -1).join(', ')} en ${ids[ids.length - 1]}`
}

const submitBlockedReason = computed<string | null>(() => {
  const selection = [...selectedClaims.value.values()]
  if (selection.length === 0) return 'Selecteer eerst declaraties die klaar zijn om te versturen.'

  const tooMany =
    maxBatchSize.value !== null && selection.length > maxBatchSize.value
      ? [
          `Een batch mag maximaal ${maxBatchSize.value} declaraties bevatten; er zijn er ${selection.length} geselecteerd.`,
        ]
      : []

  const blocks = (Object.keys(claimSubmitBlockTexts) as ClaimSubmitBlock[]).flatMap((block) => {
    const blocked = selection.filter((c) => c.submitBlock === block)
    if (blocked.length === 0) return []
    const { one, many } = claimSubmitBlockTexts[block]
    return blocked.length === 1
      ? [`Declaratie ${numbers(blocked)} ${one}.`]
      : [`Declaraties ${numbers(blocked)} ${many}.`]
  })

  const reasons = [...tooMany, ...blocks]
  return reasons.length > 0 ? reasons.join(' ') : null
})

// ----- Submitting the selection to the insurer as one batch (AC-DEC-01_5) -----
const submitting = ref(false)
const submitToast = { testId: 'claims-submit-message' }

async function submitSelection() {
  dismissNotification()
  submitting.value = true
  try {
    const batch = await claimService.submitBatch([...selectedClaims.value.keys()])
    const count = batch.claims.length
    notifySuccess(
      `Batch ${batch.batchId} met ${count} ${count === 1 ? 'declaratie' : 'declaraties'} ingediend bij de verzekeraar.`,
      submitToast,
    )
    clearSelection()
    // Back to page 1 to see the result; changing the page reloads the list through the query watcher.
    if (page.value !== 1) page.value = 1
    else await loadClaims()
    await loadToReviewCount()
  } catch (err) {
    // The server explains why, e.g. "Declaratie 4 is nog niet klaar om te versturen."
    notifyError(messageOf(err), submitToast)
  } finally {
    submitting.value = false
  }
}

// ----- Shortcuts (Ctrl + key), listed in the help icon in the header -----
usePageShortcuts([
  {
    key: 'k',
    description: 'Zoeken',
    allowInInput: true,
    run: () => document.getElementById('claims-search')?.focus(),
  },
  ...(canSubmit
    ? [
        { key: 'a', description: 'Alles op deze pagina selecteren', run: toggleAllOnPage },
        { key: 'd', description: 'Selectie wissen', run: clearSelection },
        {
          key: 'Enter',
          description: 'Batch indienen',
          allowInInput: true,
          run: () => {
            if (submitBlockedReason.value === null && !submitting.value) void submitSelection()
          },
        },
      ]
    : []),
  { key: 'ArrowLeft', description: 'Vorige pagina', run: () => goToPage(page.value - 1) },
  { key: 'ArrowRight', description: 'Volgende pagina', run: () => goToPage(page.value + 1) },
])

function goToPage(target: number) {
  if (!loading.value && target >= 1 && target <= (result.value?.totalPages ?? 0))
    page.value = target
}

// Skipped while the user's own request is still running, so a refresh never cancels it.
usePolling(() => {
  if (loading.value || submitting.value) return
  return Promise.all([loadClaims(true), loadToReviewCount()])
}, REFRESH_INTERVAL_MS)

// ----- Formatting -----
// Weekday, date and time, e.g. "do 3 dec 2026, 11:15".
const formatDateTime = (value: string) =>
  new Date(value).toLocaleString('nl-NL', {
    weekday: 'short',
    day: 'numeric',
    month: 'short',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  })

const isToReview = (claim: ClaimOverview) => claim.status === ClaimStatus.ToReview
</script>

<template>
  <section class="p-2 sm:p-6 text-gray-900" aria-labelledby="claims-title">
    <PageHeader class="mb-6" title="Declaraties" title-id="claims-title">
      <p
        v-if="toReviewCount"
        class="inline-flex items-center gap-2 text-amber-900"
        data-testid="claims-to-review-count"
      >
        <HugeiconsIcon :icon="AlertCircleIcon" class="w-5 h-5" aria-hidden="true" />
        {{ toReviewCount }}
        {{ toReviewCount === 1 ? 'declaratie moet' : 'declaraties moeten' }} nog gecontroleerd
        worden.
      </p>
    </PageHeader>

    <div class="mb-4 flex w-full max-w-3xl flex-wrap items-end gap-2">
      <SearchField
        id="claims-search"
        v-model="searchInput"
        placeholder="Nummer, patiënt, polisnummer of medewerker"
        class="min-w-0 basis-full sm:basis-auto sm:flex-1"
        data-testid="claims-search"
      />
      <div class="min-w-0 flex-1 sm:w-56 sm:flex-none">
        <SelectField
          id="claims-status-filter"
          v-model="statusFilter"
          label="Status"
          :options="claimStatusOptions"
          empty-label="Alle statussen"
          data-testid="claims-status-filter"
        />
      </div>
      <div class="min-w-0 flex-1 sm:w-56 sm:flex-none">
        <SelectField
          id="claims-outcome-filter"
          v-model="outcomeFilter"
          label="Uitkomst"
          :options="claimOutcomeOptions"
          empty-label="Alle uitkomsten"
          data-testid="claims-outcome-filter"
        />
      </div>
      <ResetFiltersButton
        :disabled="!hasFilters"
        label="Zoeken, filters en sortering wissen"
        data-testid="claims-reset-filters"
        @click="resetFilters"
      />
    </div>

    <p v-if="loading && !result" data-testid="claims-loading">Declaraties worden geladen...</p>
    <!-- The error itself is shown as a toast. -->
    <template v-else-if="error"></template>
    <p v-else-if="claims.length === 0" data-testid="claims-empty">
      {{
        search
          ? 'Geen declaraties gevonden voor deze zoekterm.'
          : statusFilter !== '' || outcomeFilter !== ''
            ? 'Geen declaraties met deze filters.'
            : 'Er zijn nog geen declaraties.'
      }}
    </p>

    <template v-else>
      <SelectionBar
        v-if="canSubmit"
        :count="selectedClaims.size"
        singular="declaratie"
        plural="declaraties"
        data-testid="claims-selection"
      >
        <BaseButton
          variant="secondary"
          :disabled="selectedClaims.size === 0"
          data-testid="claims-clear-selection"
          @click="clearSelection"
        >
          Selectie wissen
        </BaseButton>
        <BaseTooltip id="claims-submit-blocked" :text="submitBlockedReason">
          <BaseButton
            :disabled="submitBlockedReason !== null || submitting"
            data-testid="claims-submit-batch"
            @click="submitSelection"
          >
            <HugeiconsIcon :icon="SentIcon" class="w-5 h-5" aria-hidden="true" />
            {{ submitting ? 'Batch wordt ingediend...' : 'Batch indienen' }}
          </BaseButton>
        </BaseTooltip>
      </SelectionBar>

      <div class="overflow-x-auto bg-white rounded-2xl border border-gray-200 shadow-sm">
        <table class="w-full text-left text-sm" data-testid="claims-table" :aria-busy="loading">
          <caption class="sr-only">
            Declaraties. Klik op een kolomkop om te sorteren.
          </caption>
          <thead class="bg-gray-50 text-gray-700">
            <tr>
              <th v-if="canSubmit" scope="col" class="w-12 px-4 py-3">
                <input
                  type="checkbox"
                  class="h-5 w-5 cursor-pointer accent-blue-600"
                  name="claims-select-page"
                  :checked="allOnPageSelected"
                  :disabled="selectableOnPage.length === 0 || (selectionFull && !anyOnPageSelected)"
                  :title="
                    selectionFull && !anyOnPageSelected
                      ? `Een batch mag maximaal ${maxBatchSize} declaraties bevatten.`
                      : undefined
                  "
                  aria-label="Alle declaraties op deze pagina selecteren"
                  data-testid="claims-select-page"
                  @change="toggleAllOnPage"
                />
              </th>
              <SortableColumnHeader
                v-for="column in columns"
                :key="column.field"
                :label="column.label"
                :active="sortBy === column.field"
                :descending="sortDescending"
                :align-right="column.alignRight"
                :data-testid="`claims-sort-${column.field}`"
                @sort="toggleSort(column.field)"
              />
            </tr>
          </thead>
          <tbody>
            <tr
              v-for="claim in claims"
              :key="claim.id"
              class="border-t border-gray-200 cursor-pointer hover:bg-gray-100 focus:outline-none focus-visible:ring-2 focus-visible:ring-inset focus-visible:ring-blue-600"
              :class="[
                isToReview(claim) ? 'bg-amber-50 border-l-4 border-l-amber-500' : '',
                selectedClaims.has(claim.id) ? 'bg-blue-50!' : '',
              ]"
              tabindex="0"
              :data-testid="`claim-row-${claim.id}`"
              @click="openClaim(claim)"
              @keydown.enter="openClaim(claim)"
            >
              <td v-if="canSubmit" class="px-4 py-3" @click.stop>
                <input
                  v-if="isSelectable(claim)"
                  type="checkbox"
                  class="h-5 w-5 cursor-pointer accent-blue-600"
                  name="selected-claims"
                  :value="claim.id"
                  :checked="selectedClaims.has(claim.id)"
                  :disabled="isSelectDisabled(claim)"
                  :title="
                    isSelectDisabled(claim)
                      ? `Een batch mag maximaal ${maxBatchSize} declaraties bevatten.`
                      : undefined
                  "
                  :aria-label="`Declaratie ${claim.id} selecteren`"
                  :data-testid="`claim-select-${claim.id}`"
                  @change="toggleSelected(claim)"
                />
              </td>
              <td
                class="px-4 py-3 text-right tabular-nums"
                :data-testid="`claim-number-${claim.id}`"
              >
                {{ claim.id }}
              </td>
              <td class="px-4 py-3">
                <ClaimStatusBadge
                  :status="claim.status"
                  :data-testid="`claim-status-${claim.id}`"
                />
              </td>
              <td class="px-4 py-3">
                <StatusBadge
                  v-if="claim.outcome"
                  :tone="claimOutcomeClasses[claim.outcome]"
                  :data-testid="`claim-outcome-${claim.id}`"
                >
                  {{ claimOutcomeLabels[claim.outcome] }}
                </StatusBadge>
              </td>
              <td class="px-4 py-3">{{ claim.patientName }}</td>
              <td class="px-4 py-3">{{ claim.policyNumber }}</td>
              <td class="px-4 py-3 text-right tabular-nums">{{ claim.lineCount }}</td>
              <td
                class="px-4 py-3 text-right tabular-nums whitespace-nowrap"
                :data-testid="`claim-total-${claim.id}`"
              >
                {{ formatAmount(claim.totalAmount) }}
              </td>
              <td class="px-4 py-3" :data-testid="`claim-reviewed-by-${claim.id}`">
                {{ claim.reviewedByName ?? '' }}
              </td>
              <td class="px-4 py-3 whitespace-nowrap">{{ formatDate(claim.createdAt) }}</td>
              <td
                class="px-4 py-3 whitespace-nowrap"
                :data-testid="`claim-submitted-at-${claim.id}`"
              >
                {{ claim.submittedAt ? formatDateTime(claim.submittedAt) : '' }}
              </td>
              <td class="px-4 py-3 whitespace-nowrap">{{ formatDate(claim.lastModifiedAt) }}</td>
            </tr>
          </tbody>
        </table>
      </div>

      <PaginationControls
        v-model:page="page"
        :total-pages="result?.totalPages ?? 0"
        :loading="loading"
        label="Paginering declaraties"
      />
    </template>

    <ClaimDetailsDialog
      v-if="selectedClaimId !== null"
      :claim-id="selectedClaimId"
      @close="closeClaimDetails"
      @update:status="updateClaimStatus"
      @update:amount="updateClaimAmount"
      @changed="loadClaims(true)"
    />
  </section>
</template>
