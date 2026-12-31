<script setup lang="ts">
import { computed } from 'vue'
import { RouterView } from 'vue-router'
import ActionCard from '@/components/elements/ActionCard.vue'
import PageHeader from '@/components/Layout/PageHeader.vue'
import { useHistoryNotice } from '@/composables/general/useHistoryNotice'
import { useToastOnChange } from '@/composables/general/useToastOnChange'
import { useAuthStore } from '@/stores/auth'
import { Feature, isFeatureEnabled } from '@/features'

const auth = useAuthStore()
const isSpecialist = computed(() => auth.user?.role === 'Specialist')

const savedMessage = useHistoryNotice<string>('ResearchResults', 'researchResultSaved')
useToastOnChange(() => savedMessage.value, 'success', { testId: 'message' })
</script>

<template>
  <RouterView v-slot="{ Component }">
    <component :is="Component" v-if="Component" />
    <section
      v-else-if="isSpecialist"
      class="mx-auto max-w-5xl space-y-6 py-4"
      aria-labelledby="research-results-start-title"
    >
      <PageHeader
        title="Onderzoeksresultaten"
        title-id="research-results-start-title"
        description="Bekijk aangemaakte onderzoeksresultaten of schrijf een nieuw onderzoeksresultaat uit."
      />

      <div class="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <ActionCard
          v-if="isFeatureEnabled(Feature.MedicalResults)"
          :to="{ name: 'SpecialistResearchResults' }"
          title="Aangemaakte onderzoeksresultaten"
          description="Uw concept- en definitieve onderzoeksresultaten, met aanpassen en verwijderen."
        >
          <template #icon>
            <svg
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              stroke-width="2"
              class="size-6"
            >
              <path
                stroke-linecap="round"
                stroke-linejoin="round"
                d="M8 6h12M8 12h12M8 18h12M4 6h.01M4 12h.01M4 18h.01"
              />
            </svg>
          </template>
        </ActionCard>

        <ActionCard
          v-if="isFeatureEnabled(Feature.MedicalResultsCreate)"
          :to="{ name: 'NewResearchResult' }"
          title="Nieuw onderzoeksresultaat"
          description="Schrijf een nieuw onderzoeksresultaat uit voor een patiënt."
        >
          <template #icon>
            <svg
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              stroke-width="2"
              class="size-6"
            >
              <path stroke-linecap="round" stroke-linejoin="round" d="M12 5v14M5 12h14" />
            </svg>
          </template>
        </ActionCard>
      </div>
    </section>
  </RouterView>
</template>
