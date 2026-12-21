<script setup lang="ts">
// De hoofdpagina toont de ingang naar het formulier; een onderliggende route toont haar eigen pagina.
import { computed } from 'vue'
import { RouterView } from 'vue-router'
import ActionCard from '@/components/elements/ActionCard.vue'
import SuccessNotice from '@/components/elements/SuccessNotice.vue'
import { useHistoryNotice } from '@/composables/general/useHistoryNotice'
import { useAuthStore } from '@/stores/auth'

const auth = useAuthStore()
const isGp = computed(() => auth.user?.role === 'Huisarts')
const canSeeOpen = computed(() => isGp.value || auth.user?.role === 'Ziekenhuismedewerker')

// ReferralCreateView comes back here after saving and passes the outcome along.
const savedReferral = useHistoryNotice<'planned' | 'open'>('Referrals', 'referralSaved')
</script>

<template>
  <RouterView v-slot="{ Component }">
    <component :is="Component" v-if="Component" />
    <section v-else class="mx-auto max-w-5xl space-y-6 py-4" aria-labelledby="referrals-title">
      <header class="space-y-2">
        <h2 id="referrals-title" class="text-2xl leading-tight font-semibold sm:text-3xl">
          Verwijsbrieven
        </h2>
        <p v-if="isGp" class="max-w-2xl leading-6 text-gray-600">
          Maak een verwijzing met de patiëntgegevens en de relevante medische informatie voor de
          specialist.
        </p>
        <p v-else-if="canSeeOpen" class="max-w-2xl leading-6 text-gray-600">
          Bekijk de verwijzingen van huisartsen die nog openstaan.
        </p>
      </header>

      <SuccessNotice v-if="savedReferral">
        <p v-if="savedReferral === 'planned'" class="font-medium">
          De verwijzing is opgeslagen en de afspraak is automatisch ingepland.
        </p>
        <template v-else>
          <p class="font-medium">De verwijzing is opgeslagen met status Open.</p>
          <p class="mt-1">
            Er was nog geen vrij tijdslot bij een specialist. De verwijzing blijft open staan.
          </p>
        </template>
      </SuccessNotice>

      <div v-if="canSeeOpen" class="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <ActionCard
          v-if="isGp"
          :to="{ name: 'ReferralCreate' }"
          title="Nieuwe verwijzing"
          description="Verwijs een patiënt door naar een specialisme in het ziekenhuis."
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

        <ActionCard
          :to="{ name: 'OpenReferrals' }"
          title="Open verwijzingen"
          description="Alle verwijzingen met status Open, met specialisme, behandelcode en patiënt."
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
      </div>
    </section>
  </RouterView>
</template>
