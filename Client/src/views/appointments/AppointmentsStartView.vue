<script setup lang="ts">
// /afspraken. A specialist first chooses between planning and the list, the same way as with referrals.
// Other roles see the list right away.
import { computed } from 'vue'
import { RouterView } from 'vue-router'
import ActionCard from '@/components/elements/ActionCard.vue'
import SuccessNotice from '@/components/elements/SuccessNotice.vue'
import { useHistoryNotice } from '@/composables/general/useHistoryNotice'
import { Feature, isFeatureEnabled } from '@/features'
import { useAuthStore } from '@/stores/auth'
import AppointmentsView from './AppointmentsView.vue'

const auth = useAuthStore()
const isSpecialist = computed(() => auth.user?.role === 'Specialist')
const canPlan = isFeatureEnabled(Feature.AppointmentPlanning)
// The planning form comes back here after saving and passes the confirmation text along.
const created = useHistoryNotice<string>('Appointments', 'appointmentCreated')
</script>

<template>
  <RouterView v-slot="{ Component }">
    <component :is="Component" v-if="Component" />
    <section
      v-else-if="isSpecialist"
      class="mx-auto max-w-5xl space-y-6 py-4"
      aria-labelledby="appointments-start-title"
    >
      <header class="space-y-2">
        <h1 id="appointments-start-title" class="text-2xl leading-tight font-semibold sm:text-3xl">
          Afspraken
        </h1>
        <p class="max-w-2xl leading-6 text-gray-600">
          Bekijk uw geplande afspraken of plan een vervolgafspraak.
        </p>
      </header>

      <SuccessNotice v-if="created" data-testid="message">
        <p class="font-medium">{{ created }}</p>
      </SuccessNotice>

      <div class="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <ActionCard
          :to="{ name: 'OpenAppointments' }"
          title="Open afspraken"
          description="Uw geplande afspraken, met annuleren en verzetten."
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
          v-if="canPlan"
          :to="{ name: 'NewAppointmentSpecialist' }"
          title="Nieuwe vervolgafspraak"
          description="Plan zelf een vervolgafspraak voor een patiënt."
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
    <AppointmentsView v-else />
  </RouterView>
</template>
