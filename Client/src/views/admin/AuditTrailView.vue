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
  <ContentCard max-width="4xl">
    <template #title>Audit trail</template>
    <template #description>
      Wie heeft wanneer welk gegeven ingezien, toegevoegd, gewijzigd of verwijderd. Regels kunnen
      niet worden aangepast. Het bekijken van deze pagina wordt ook vastgelegd.
    </template>

    <form
      class="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-3"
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
        <PrimaryButton data-testid="audit-search" :loading="loading" loading-label="Zoeken...">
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

    <div v-else-if="data" class="mt-6 overflow-x-auto">
      <table class="w-full text-left text-sm" data-testid="audit-table">
        <caption class="sr-only">
          Regels van de audit trail, nieuwste eerst
        </caption>
        <thead class="border-b border-gray-300 text-gray-700">
          <tr>
            <th scope="col" class="py-2 pr-4 font-medium">Moment</th>
            <th scope="col" class="py-2 pr-4 font-medium">Gebruiker</th>
            <th scope="col" class="py-2 pr-4 font-medium">Rol</th>
            <th scope="col" class="py-2 pr-4 font-medium">Actie</th>
            <th scope="col" class="py-2 pr-4 font-medium">Gegeven</th>
            <th scope="col" class="py-2 pr-4 font-medium">Patiënt</th>
            <th scope="col" class="py-2 font-medium">Details</th>
          </tr>
        </thead>
        <tbody>
          <tr
            v-for="entry in data.items"
            :key="entry.id"
            class="border-b border-gray-200 align-top"
            data-testid="audit-row"
          >
            <td class="py-2 pr-4 whitespace-nowrap">{{ formatMoment(entry.timestamp) }}</td>
            <td class="py-2 pr-4">
              {{ entry.userEmail }} <span class="text-gray-600">(#{{ entry.userId }})</span>
            </td>
            <td class="py-2 pr-4">{{ roleLabel(entry.userRole) }}</td>
            <td class="py-2 pr-4">{{ entry.action }}</td>
            <td class="py-2 pr-4">
              {{ entry.entityType
              }}<template v-if="entry.entityId"> #{{ entry.entityId }}</template>
            </td>
            <td class="py-2 pr-4">{{ entry.patientId ?? '—' }}</td>
            <td class="py-2 text-gray-700">{{ entry.details ?? '' }}</td>
          </tr>
        </tbody>
      </table>

      <nav
        aria-label="Paginering audit trail"
        class="mt-4 flex items-center justify-between gap-4 text-sm"
      >
        <BaseButton
          variant="secondary"
          :disabled="data.page <= 1 || loading"
          data-testid="audit-previous"
          @click="goToPage(data.page - 1)"
        >
          Vorige
        </BaseButton>
        <span data-testid="audit-page">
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
  </ContentCard>
</template>
