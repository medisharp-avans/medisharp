<script setup lang="ts">
import { ref } from 'vue'
import ContentCard from '@/components/Layout/ContentCard.vue'
import ExpandableCard from '@/components/elements/ExpandableCard.vue'
import { useExpandable } from '@/composables/general/useExpandable'

type ResearchResultStatus = 'Concept' | 'Definitief'

interface AttachmentItem {
  id: string
  fileName: string
  contentType: string
  sizeInBytes: number
  uploadedAt: string
}

interface EnteredByUser {
  firstName: string
  lastName: string
  fullName?: string
}

interface ResearchResultItem {
  id: number
  enteredBy?: EnteredByUser | null
  status: ResearchResultStatus
  type: string
  note: string
  value: string
  releasedAt: string
  attachments?: AttachmentItem[] | null
}

const results = ref<ResearchResultItem[]>([
  {
    id: 104,
    enteredBy: { firstName: 'Sanne', lastName: 'de Vries' },
    status: 'Definitief',
    type: 'Bloedonderzoek',
    value: 'HbA1c: 42 mmol/mol',
    note: 'Waarde valt binnen het verwachte bereik voor controle.',
    releasedAt: '2026-11-18T09:30:00Z',
    attachments: [
      {
        id: 'att-1',
        fileName: 'labuitslag-november.pdf',
        contentType: 'application/pdf',
        sizeInBytes: 245760,
        uploadedAt: '2026-11-18T09:35:00Z',
      },
    ],
  },
  {
    id: 105,
    enteredBy: { firstName: 'Pieter', lastName: 'Bakker' },
    status: 'Concept',
    type: 'Röntgenfoto thorax',
    value: 'Geen acute afwijkingen beschreven',
    note: 'Definitieve beoordeling volgt na overleg met de radioloog.',
    releasedAt: '2026-12-10T14:15:00Z',
    attachments: [],
  },
])

const { isExpanded, toggle } = useExpandable()

function formatDate(isoString: string) {
  return new Intl.DateTimeFormat('nl-NL', {
    dateStyle: 'medium',
    timeStyle: 'short',
  }).format(new Date(isoString))
}

function formatAuthor(user?: EnteredByUser | null) {
  if (!user) return 'Niet vermeld'
  if (user.fullName && user.fullName.trim().length > 0) return user.fullName
  return `${user.firstName} ${user.lastName}`.trim() || 'Niet vermeld'
}

function formatSize(bytes: number) {
  if (bytes < 1024) return `${bytes} B`
  const kb = bytes / 1024
  if (kb < 1024) return `${Math.round(kb)} KB`
  return `${(kb / 1024).toFixed(1)} MB`
}
</script>

<template>
  <ContentCard max-width="4xl">
    <template #title>Onderzoeksresultaten</template>
    <template #description>
      Overzicht van je onderzoeksuitslagen. Klap een uitslag uit om de details en bijlagen te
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
        {{ results.length }} {{ results.length === 1 ? 'uitslag' : 'uitslagen' }}
      </span>
    </div>

    <div
      v-if="results.length === 0"
      data-testid="empty-results-state"
      class="rounded-xl border border-gray-300 bg-white p-6 text-center text-gray-800"
    >
      Er zijn nog geen onderzoeksuitslagen beschikbaar in je dossier.
    </div>

    <ul v-else data-testid="research-results-list" class="flex flex-col gap-3">
      <li
        v-for="item in results"
        :key="item.id"
        :data-testid="`research-result-item-${item.id}`"
      >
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
            <div class="mt-1 flex flex-col gap-0.5 text-sm text-gray-700 sm:flex-row sm:items-center sm:gap-3">
              <span :data-testid="`research-result-released-at-${item.id}`">
                Vrijgegeven: {{ formatDate(item.releasedAt) }}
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
                item.status === 'Definitief'
                  ? 'border-emerald-700/30 bg-emerald-50 text-emerald-950'
                  : 'border-amber-700/30 bg-amber-50 text-amber-950'
              "
            >
              {{ item.status }}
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
                <dd class="mt-0.5 text-gray-900">{{ item.status }}</dd>
              </div>
              <div>
                <dt class="font-semibold text-gray-700">Ingevoerd door</dt>
                <dd :data-testid="`research-result-author-${item.id}`" class="mt-0.5 text-gray-900">
                  {{ formatAuthor(item.enteredBy) }}
                </dd>
              </div>
              <div>
                <dt class="font-semibold text-gray-700">Vrijgegeven op</dt>
                <dd class="mt-0.5 text-gray-900">{{ formatDate(item.releasedAt) }}</dd>
              </div>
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
                  class="flex flex-col justify-between gap-1 rounded-lg border border-gray-300 bg-white px-3 py-2 sm:flex-row sm:items-center"
                >
                  <span class="font-medium text-gray-900 break-all">{{ file.fileName }}</span>
                  <span class="text-xs text-gray-700 shrink-0">
                    {{ file.contentType }} • {{ formatSize(file.sizeInBytes) }} •
                    {{ formatDate(file.uploadedAt) }}
                  </span>
                </li>
              </ul>
            </div>
          </template>
        </ExpandableCard>
      </li>
    </ul>
  </ContentCard>
</template>