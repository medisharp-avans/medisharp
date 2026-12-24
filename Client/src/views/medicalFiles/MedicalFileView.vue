<script setup lang="ts">
import { computed } from 'vue'
import { useRoute } from 'vue-router'
import { File02Icon, Medicine02Icon } from '@hugeicons/core-free-icons'
import AppNavigationItem from '@/components/Layout/AppNavigationItem.vue'
import ContentCard from '@/components/Layout/ContentCard.vue'
import { Feature, isFeatureEnabled } from '@/features'
import { useAuthStore } from '@/stores/auth'

const route = useRoute()
const authStore = useAuthStore()
const isChildActive = computed(() => route.name !== 'MedicalFile')

const descriptionText = computed(() => {
  if (authStore.user?.role === 'Huisarts') {
    return 'Overzicht van medische gegevens en onderzoeksuitslagen van je patiënten.'
  }

  return 'Hier vind je een overzicht van je medische gegevens. Bekijk je onderzoeksuitslagen of controleer je voorschriften.'
})
</script>

<template>
  <template v-if="!isChildActive">
    <ContentCard max-width="4xl">
      <template #title>Medisch dossier</template>
      <template #description>
        {{ descriptionText }}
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
          <!-- Alleen de patiënt mag zijn eigen voorschrijvingen openen -->
          <AppNavigationItem
            v-if="isFeatureEnabled(Feature.Prescriptions) && authStore.user?.role === 'Patient'"
            route-name="Prescriptions"
            :icon="Medicine02Icon"
            class="rounded-lg border border-gray-200 bg-gray-50 hover:border-gray-300"
          >
            Voorschrijvingen
          </AppNavigationItem>
        </ul>
      </nav>
    </ContentCard>
  </template>

  <RouterView />
</template>
