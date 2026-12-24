<script setup lang="ts">
import { computed } from 'vue'
import { useRoute } from 'vue-router'
import { File02Icon, Medicine02Icon } from '@hugeicons/core-free-icons'
import { HugeiconsIcon } from '@hugeicons/vue'
import ActionCard from '@/components/elements/ActionCard.vue'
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

const isPatient = computed(() => authStore.user?.role === 'Patient')

const resultsDescription = computed(() =>
  authStore.user?.role === 'Huisarts'
    ? 'De onderzoeksuitslagen van je patiënten.'
    : 'Je onderzoeksuitslagen, met details en bijlagen.',
)
</script>

<template>
  <template v-if="!isChildActive">
    <section class="mx-auto max-w-5xl space-y-6 py-4" aria-labelledby="medical-file-title">
      <header class="space-y-2">
        <h1 id="medical-file-title" class="text-2xl leading-tight font-semibold sm:text-3xl">
          Medisch dossier
        </h1>
        <p class="max-w-2xl leading-6 text-gray-600">{{ descriptionText }}</p>
      </header>

      <nav
        aria-label="Onderdelen van je medisch dossier"
        class="grid grid-cols-1 gap-4 sm:grid-cols-2"
      >
        <ActionCard
          v-if="isFeatureEnabled(Feature.MedicalResults)"
          :to="{ name: 'PatientMedicalResults' }"
          title="Onderzoeksresultaten"
          :description="resultsDescription"
        >
          <template #icon>
            <HugeiconsIcon :icon="File02Icon" class="size-6" aria-hidden="true" />
          </template>
        </ActionCard>
        <!-- Alleen de patiënt mag zijn eigen voorschrijvingen openen -->
        <ActionCard
          v-if="isFeatureEnabled(Feature.Prescriptions) && isPatient"
          :to="{ name: 'Prescriptions' }"
          title="Voorschrijvingen"
          description="Je lopende en afgelopen voorschrijvingen."
        >
          <template #icon>
            <HugeiconsIcon :icon="Medicine02Icon" class="size-6" aria-hidden="true" />
          </template>
        </ActionCard>
      </nav>
    </section>
  </template>

  <RouterView />
</template>
