<script setup lang="ts">
import { computed } from 'vue'
import { useRoute } from 'vue-router'
import { File02Icon } from '@hugeicons/core-free-icons'
import AppNavigationItem from '@/components/Layout/AppNavigationItem.vue'
import ContentCard from '@/components/Layout/ContentCard.vue'
import { Feature, isFeatureEnabled } from '@/features'

const route = useRoute()
const isChildActive = computed(() => route.name !== 'MedicalFile')
</script>

<template>
  <template v-if="!isChildActive">
    <ContentCard max-width="4xl">
      <template #title>Medisch dossier</template>
      <template #description>
        Hier vind je een overzicht van je medische gegevens. Bekijk je onderzoeksuitslagen of
        controleer je voorschriften.
      </template>

      <nav
        aria-label="Onderdelen van je medisch dossier"
        class="rounded-xl border border-gray-300 bg-white p-3 sm:p-4 shadow-xs"
      >
        <ul class="flex flex-col gap-2.5">
          <AppNavigationItem
            v-if="isFeatureEnabled(Feature.MedicalResults)"
            route-name="PatientMedicalResults"
            :icon="File02Icon"
            class="rounded-lg border border-gray-200 bg-gray-50 hover:border-gray-300"
          >
            Onderzoeksresultaten
          </AppNavigationItem>
        </ul>
      </nav>
    </ContentCard>
  </template>

  <RouterView />
</template>
