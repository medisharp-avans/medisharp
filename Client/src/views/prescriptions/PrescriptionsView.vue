<script setup lang="ts">
import { computed } from 'vue'
import { useFetch } from '@/composables/api/useFetch'
import ContentCard from '@/components/Layout/ContentCard.vue'
import FormMessage from '@/components/forms/FormMessage.vue'
import type { FormMessageData } from '@/composables/forms/useFormMessage'
import type { Prescription } from '@/types/prescription'

// PAT-02a: de patiënt ziet al zijn voorschrijvingen, ook van lang geleden.
// De server sorteert al op nieuwste eerst, dus hier niet opnieuw sorteren.
const { data, loading, error } = useFetch<Prescription[]>('prescriptions/mine')

const prescriptions = computed(() => data.value ?? [])

const errorMessage = computed<FormMessageData | null>(() =>
  error.value
    ? { type: 'error', text: `Uw voorschrijvingen konden niet worden geladen. ${error.value}` }
    : null,
)

// 'yyyy-MM-dd' zelf uit elkaar halen, dan schuift de datum niet door een tijdzone
function formatDate(value: string): string {
  const [year, month, day] = value.split('-').map(Number)
  return `${day}-${month}-${year}`
}

function period(prescription: Prescription): string {
  const start = formatDate(prescription.startDate)
  return prescription.endDate
    ? `${start} t/m ${formatDate(prescription.endDate)}`
    : `vanaf ${start}`
}
</script>

<template>
  <ContentCard max-width="4xl">
    <template #title>Mijn voorschrijvingen</template>
    <template #description
      >Alle medicijnen die u voorgeschreven heeft gekregen, de nieuwste bovenaan.</template
    >

    <FormMessage v-if="errorMessage" :message="errorMessage" testid="prescriptions-error" />

    <p v-else-if="loading" class="text-sm text-gray-600">Voorschrijvingen laden...</p>

    <p
      v-else-if="prescriptions.length === 0"
      data-testid="prescriptions-empty"
      class="text-sm text-gray-600"
    >
      U heeft nog geen voorschrijvingen.
    </p>

    <ul v-else class="space-y-3">
      <li
        v-for="prescription in prescriptions"
        :key="prescription.id"
        data-testid="prescription-row"
        class="rounded-lg border border-gray-200 bg-white p-4"
      >
        <div class="flex flex-wrap items-baseline justify-between gap-2">
          <h3 class="font-semibold" data-testid="prescription-medication">
            {{ prescription.medication }}
          </h3>
          <span class="text-sm text-gray-600">{{ period(prescription) }}</span>
        </div>

        <dl class="mt-2 grid grid-cols-1 gap-x-6 gap-y-1 text-sm sm:grid-cols-2">
          <div v-if="prescription.dosage" class="flex gap-2">
            <dt class="font-medium">Dosering:</dt>
            <dd>{{ prescription.dosage }}</dd>
          </div>
          <div class="flex gap-2">
            <dt class="font-medium">Hoe vaak:</dt>
            <dd>{{ prescription.frequency }}</dd>
          </div>
          <div class="flex gap-2">
            <dt class="font-medium">Aantal doses:</dt>
            <dd>{{ prescription.numberOfDoses }}</dd>
          </div>
          <div class="flex gap-2">
            <dt class="font-medium">Voorgeschreven door:</dt>
            <dd>{{ prescription.specialistName }}</dd>
          </div>
        </dl>

        <p v-if="prescription.instructions" class="mt-2 text-sm text-gray-700">
          {{ prescription.instructions }}
        </p>
      </li>
    </ul>
  </ContentCard>
</template>
