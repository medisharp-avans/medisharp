<script setup lang="ts">
import { computed, reactive, ref } from 'vue'
import { useFetch } from '@/composables/api/useFetch'
import ContentCard from '@/components/Layout/ContentCard.vue'
import BaseButton from '@/components/elements/BaseButton.vue'
import PrimaryButton from '@/components/elements/PrimaryButton.vue'
import BaseInput from '@/components/elements/BaseInput.vue'
import FormMessage from '@/components/forms/FormMessage.vue'
import SelectField from '@/components/forms/SelectField.vue'
import type { FormMessageData } from '@/composables/forms/useFormMessage'
import { ROLE_LABELS } from '@/stores/auth'
import {
  AUDIT_ACTIONS,
  type AuditAction,
  type AuditLogPage,
  type AuditLogQuery,
} from '@/types/auditLog'

const PAGE_SIZE = 50

const COLUMNS = ['Moment', 'Gebruiker', 'Rol', 'Actie', 'Gegeven', 'Patiënt', 'Details'] as const

const CELL = 'grid grid-cols-[6.5rem_1fr] gap-2 py-1 @3xl:table-cell @3xl:py-2 @3xl:pr-4'

const LABEL = 'font-medium text-gray-700 @3xl:hidden'

const form = reactive({
  patient: '',
  user: '',
  action: '' as AuditAction | '',
  from: '',
  to: '',
})

const query = ref<AuditLogQuery>({ page: 1, pageSize: PAGE_SIZE })

const { data, loading, error } = useFetch<AuditLogPage>('auditlogs', () => ({ ...query.value }))

const actionOptions: { value: AuditAction | ''; label: string }[] = [
  { value: '', label: 'Alle acties' },
  ...AUDIT_ACTIONS.map((action) => ({ value: action, label: action })),
]

const errorMessage = computed<FormMessageData | null>(() =>
  error.value
    ? { type: 'error', text: `De audit trail kon niet worden geladen. ${error.value}` }
    : null,
)

const totalPages = computed(() =>
  data.value ? Math.max(1, Math.ceil(data.value.totalCount / data.value.pageSize)) : 1,
)

function toText(value: string): string | undefined {
  return value.trim() || undefined
}

/** Een datum (jjjj-mm-dd) als begin van die dag in lokale tijd, als UTC-moment. */
function startOfDay(date: string, addDays = 0): string | undefined {
  if (!date) return undefined
  const [year, month, day] = date.split('-').map(Number)
  return new Date(year!, month! - 1, day! + addDays).toISOString()
}

function search(): void {
  query.value = {
    patient: toText(form.patient),
    user: toText(form.user),
    action: form.action || undefined,
    from: startOfDay(form.from),
    // De einddatum telt mee: zoek tot het begin van de dag erna
    to: startOfDay(form.to, 1),
    page: 1,
    pageSize: PAGE_SIZE,
  }
}

function goToPage(page: number): void {
  query.value = { ...query.value, page }
}

const dateTimeFormat = new Intl.DateTimeFormat('nl-NL', { dateStyle: 'short', timeStyle: 'medium' })

function formatMoment(timestamp: string): string {
  return dateTimeFormat.format(new Date(timestamp))
}

function roleLabel(role: string): string {
  return ROLE_LABELS[role as keyof typeof ROLE_LABELS] ?? role
}
</script>

<template>
  <ContentCard max-width="7xl">
    <template #title>Audit trail</template>
    <template #description>
      Wie heeft wanneer welk gegeven ingezien, toegevoegd, gewijzigd of verwijderd. Regels kunnen
      niet worden aangepast. Het bekijken van deze pagina wordt ook vastgelegd.
    </template>

    <div class="@container">
      <form
        class="grid grid-cols-1 gap-4 @md:grid-cols-2 @2xl:grid-cols-3"
        data-testid="audit-filters"
        @submit.prevent="search"
      >
        <BaseInput
          v-model="form.patient"
          label="Patiënt"
          type="search"
          :maxlength="100"
          placeholder="Naam of e-mailadres"
          data-testid="audit-filter-patient"
        />
        <BaseInput
          v-model="form.user"
          label="Gebruiker"
          type="search"
          :maxlength="100"
          placeholder="Naam of e-mailadres"
          data-testid="audit-filter-user"
        />
        <SelectField
          id="audit-action"
          v-model="form.action"
          label="Actie"
          :options="actionOptions"
          data-testid="audit-filter-action"
        />
        <BaseInput v-model="form.from" label="Vanaf" type="date" data-testid="audit-filter-from" />
        <BaseInput v-model="form.to" label="Tot en met" type="date" data-testid="audit-filter-to" />
        <div class="flex items-end">
          <PrimaryButton
            class="w-full @md:w-auto"
            data-testid="audit-search"
            :loading="loading"
            loading-label="Zoeken..."
          >
            Zoeken
          </PrimaryButton>
        </div>
      </form>

      <div v-if="errorMessage" class="mt-6">
        <FormMessage :message="errorMessage" testid="audit-error" />
      </div>

      <p
        v-else-if="data && data.items.length === 0"
        data-testid="audit-empty"
        class="mt-6 text-sm text-gray-700"
      >
        Geen regels gevonden voor deze filters.
      </p>

      <div v-else-if="data" class="mt-6">
        <div class="@3xl:overflow-x-auto">
          <table
            role="table"
            class="block w-full text-left text-sm @3xl:table"
            data-testid="audit-table"
          >
            <caption class="sr-only">
              Regels van de audit trail, nieuwste eerst
            </caption>
            <thead
              role="rowgroup"
              class="sr-only border-b border-gray-300 text-gray-700 @3xl:not-sr-only @3xl:table-header-group"
            >
              <tr role="row">
                <th
                  v-for="column in COLUMNS"
                  :key="column"
                  role="columnheader"
                  scope="col"
                  class="py-2 pr-4 font-medium last:pr-0"
                >
                  {{ column }}
                </th>
              </tr>
            </thead>
            <tbody role="rowgroup" class="block space-y-3 @3xl:table-row-group @3xl:space-y-0">
              <tr
                v-for="entry in data.items"
                :key="entry.id"
                role="row"
                class="block rounded-md border border-gray-200 bg-white p-3 @3xl:table-row @3xl:rounded-none @3xl:border-x-0 @3xl:border-t-0 @3xl:bg-transparent @3xl:p-0 @3xl:align-top"
                data-testid="audit-row"
              >
                <td role="cell" :class="CELL">
                  <span :class="LABEL" aria-hidden="true">Moment</span>
                  <span class="@3xl:whitespace-nowrap">{{ formatMoment(entry.timestamp) }}</span>
                </td>
                <td role="cell" :class="CELL">
                  <span :class="LABEL" aria-hidden="true">Gebruiker</span>
                  <span class="wrap-anywhere">
                    {{ entry.userEmail }} <span class="text-gray-600">(#{{ entry.userId }})</span>
                  </span>
                </td>
                <td role="cell" :class="CELL">
                  <span :class="LABEL" aria-hidden="true">Rol</span>
                  <span>{{ roleLabel(entry.userRole) }}</span>
                </td>
                <td role="cell" :class="CELL">
                  <span :class="LABEL" aria-hidden="true">Actie</span>
                  <span>{{ entry.action }}</span>
                </td>
                <td role="cell" :class="CELL">
                  <span :class="LABEL" aria-hidden="true">Gegeven</span>
                  <span class="wrap-anywhere @3xl:whitespace-nowrap"
                    >{{ entry.entityType
                    }}<template v-if="entry.entityId"> #{{ entry.entityId }}</template></span
                  >
                </td>
                <td role="cell" :class="CELL">
                  <span :class="LABEL" aria-hidden="true">Patiënt</span>
                  <span>{{ entry.patientId ?? '—' }}</span>
                </td>
                <td
                  role="cell"
                  :class="[CELL, 'text-gray-700 @3xl:pr-0', { '@max-3xl:hidden': !entry.details }]"
                >
                  <span :class="LABEL" aria-hidden="true">Details</span>
                  <span class="wrap-anywhere">{{ entry.details ?? '' }}</span>
                </td>
              </tr>
            </tbody>
          </table>
        </div>

        <nav
          aria-label="Paginering audit trail"
          class="mt-4 grid grid-cols-2 gap-3 text-sm @lg:flex @lg:items-center @lg:justify-between"
        >
          <BaseButton
            variant="secondary"
            :disabled="data.page <= 1 || loading"
            data-testid="audit-previous"
            @click="goToPage(data.page - 1)"
          >
            Vorige
          </BaseButton>
          <span data-testid="audit-page" class="order-first col-span-2 text-center @lg:order-0">
            Pagina {{ data.page }} van {{ totalPages }} ({{ data.totalCount }} regels)
          </span>
          <BaseButton
            variant="secondary"
            :disabled="data.page >= totalPages || loading"
            data-testid="audit-next"
            @click="goToPage(data.page + 1)"
          >
            Volgende
          </BaseButton>
        </nav>
      </div>
    </div>
  </ContentCard>
</template>
