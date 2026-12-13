<script setup lang="ts">
// De hoofdpagina toont de ingang naar het formulier; een onderliggende route toont haar eigen pagina.
import { computed } from 'vue'
import { RouterLink, RouterView } from 'vue-router'
import { useAuthStore } from '@/stores/auth'

const auth = useAuthStore()
const isGp = computed(() => auth.user?.role === 'Huisarts')
const canSeeOpen = computed(() => isGp.value || auth.user?.role === 'Ziekenhuismedewerker')

// The link text stays short (end-to-end tests find the links by their text);
// the stretched link (after:absolute) makes the whole card clickable.
const cardClasses =
  'relative flex gap-4 rounded-2xl border border-gray-200 bg-white p-5 shadow-xs transition hover:border-blue-300 hover:shadow-md has-[a:focus-visible]:ring-2 has-[a:focus-visible]:ring-blue-600 has-[a:focus-visible]:ring-offset-2 sm:p-6'
const iconClasses =
  'flex size-11 shrink-0 items-center justify-center rounded-xl bg-blue-50 text-blue-700'
const linkClasses =
  'text-lg font-semibold text-gray-900 after:absolute after:inset-0 after:rounded-2xl focus:outline-none'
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

      <div v-if="canSeeOpen" class="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <article v-if="isGp" :class="cardClasses">
          <span :class="iconClasses" aria-hidden="true">
            <svg
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              stroke-width="2"
              class="size-6"
            >
              <path stroke-linecap="round" stroke-linejoin="round" d="M12 5v14M5 12h14" />
            </svg>
          </span>
          <div class="min-w-0 space-y-1">
            <RouterLink
              :to="{ name: 'ReferralCreate' }"
              :class="linkClasses"
              aria-describedby="referrals-create-description"
            >
              Nieuwe verwijzing
            </RouterLink>
            <p id="referrals-create-description" class="text-sm leading-5 text-gray-600">
              Verwijs een patiënt door naar een specialisme in het ziekenhuis.
            </p>
          </div>
        </article>

        <article :class="cardClasses">
          <span :class="iconClasses" aria-hidden="true">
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
          </span>
          <div class="min-w-0 space-y-1">
            <RouterLink
              :to="{ name: 'OpenReferrals' }"
              :class="linkClasses"
              aria-describedby="referrals-open-description"
            >
              Open verwijzingen
            </RouterLink>
            <p id="referrals-open-description" class="text-sm leading-5 text-gray-600">
              Alle verwijzingen met status Open, met specialisme, behandelcode en patiënt.
            </p>
          </div>
        </article>
      </div>
    </section>
  </RouterView>
</template>
