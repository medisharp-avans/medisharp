<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { RouterLink } from 'vue-router'
import BaseButton from '@/components/elements/BaseButton.vue'
import { formatAppointmentDate, formatAppointmentTime } from '@/utils/appointmentFormat'

/**
 * Bevestigingsscherm na het inplannen van een afspraak. Vervangt het stappenformulier,
 * zodat de gebruiker ziet dat het gelukt is en zelf kiest wat de volgende stap is.
 */
const props = defineProps<{
  patient: string
  startTime?: string
  endTime?: string
  details?: { label: string; value: string }[]
}>()

const emit = defineEmits<{ 'plan-another': [] }>()

const headingRef = ref<HTMLElement | null>(null)

// Zet de focus op de kop, zodat schermlezers de bevestiging direct voorlezen.
onMounted(() => headingRef.value?.focus())

const when =
  props.startTime && props.endTime
    ? `${formatAppointmentDate(props.startTime)}, ${formatAppointmentTime(props.startTime, props.endTime)}`
    : undefined
</script>

<template>
  <section
    aria-labelledby="appointment-created-heading"
    class="flex flex-col items-center py-6 text-center"
    data-testid="appointment-created"
  >
    <div
      class="flex h-16 w-16 items-center justify-center rounded-full bg-green-100 text-green-700"
      aria-hidden="true"
    >
      <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" class="h-8 w-8">
        <path stroke-linecap="round" stroke-linejoin="round" d="M5 13l4 4L19 7" />
      </svg>
    </div>

    <h2
      id="appointment-created-heading"
      ref="headingRef"
      tabindex="-1"
      class="mt-4 text-2xl font-semibold focus:outline-none"
    >
      Afspraak ingepland
    </h2>

    <p data-testid="message" role="status" class="mt-2 text-gray-700">
      De afspraak is succesvol aangemaakt.
    </p>

    <dl class="mt-6 w-full max-w-md divide-y rounded-xl border text-left text-sm">
      <div class="flex justify-between gap-4 px-4 py-3">
        <dt class="text-gray-600">Patiënt</dt>
        <dd class="font-medium" data-testid="created-patient">{{ patient }}</dd>
      </div>
      <div v-if="when" class="flex justify-between gap-4 px-4 py-3">
        <dt class="text-gray-600">Wanneer</dt>
        <dd class="font-medium" data-testid="created-when">{{ when }}</dd>
      </div>
      <div v-for="item in details" :key="item.label" class="flex justify-between gap-4 px-4 py-3">
        <dt class="text-gray-600">{{ item.label }}</dt>
        <dd class="font-medium">{{ item.value }}</dd>
      </div>
    </dl>

    <div class="mt-8 flex w-full max-w-md flex-col-reverse gap-3 sm:flex-row sm:justify-center">
      <BaseButton variant="secondary" data-testid="plan-another" @click="emit('plan-another')">
        Plan nog een afspraak
      </BaseButton>
      <RouterLink
        :to="{ name: 'Appointments' }"
        data-testid="go-to-appointments"
        class="inline-flex items-center justify-center gap-2 rounded-xl bg-blue-600 px-5 py-3 text-sm font-medium text-white shadow-sm transition-all hover:bg-blue-700 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-500 focus-visible:ring-offset-2"
      >
        Ga naar afspraken
      </RouterLink>
    </div>
  </section>
</template>
