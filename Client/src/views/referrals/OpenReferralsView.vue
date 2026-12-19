<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { getOpenReferrals } from '@/services/referrals'
import { useAuthStore } from '@/stores/auth'
import { Feature, isFeatureEnabled } from '@/features'
import type { OpenReferral } from '@/types/referrals'

const auth = useAuthStore()
const canSeePlanning = computed(
  () =>
    auth.user?.role === 'Ziekenhuismedewerker' &&
    isFeatureEnabled(Feature.AppointmentAutoScheduling),
)
const rows = ref<OpenReferral[]>([])
const page = ref(1)
const loading = ref(true)
const message = ref('')

async function load(target: number) {
  loading.value = true
  message.value = ''
  try {
    rows.value = await getOpenReferrals(target)
    page.value = target
  } catch (error) {
    rows.value = []
    message.value = error instanceof Error ? error.message : 'Ophalen is mislukt.'
  } finally {
    loading.value = false
  }
}
onMounted(() => load(1))

const cellClasses = 'px-3 py-3 whitespace-nowrap sm:px-4'
const headerClasses =
  'px-3 py-3 text-xs font-semibold tracking-wide text-gray-600 uppercase sm:px-4'
const pageButtonClasses =
  'inline-flex min-h-11 cursor-pointer items-center justify-center gap-1 rounded-xl border border-gray-200 bg-white px-4 py-2 text-sm font-medium text-gray-900 shadow-xs hover:bg-gray-100 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600 focus-visible:ring-offset-2'
</script>

<template>
  <section class="mx-auto max-w-5xl space-y-6 pb-8" aria-labelledby="open-referrals-title">
    <div class="space-y-4">
      <RouterLink
        :to="{ name: 'Referrals' }"
        class="inline-flex min-h-11 items-center gap-2 rounded-lg text-sm font-medium text-blue-700 hover:underline focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600 focus-visible:ring-offset-2"
      >
        <span aria-hidden="true">←</span>
        Terug naar verwijsbrieven
      </RouterLink>
      <div class="space-y-2">
        <h2 id="open-referrals-title" class="text-2xl leading-tight font-semibold sm:text-3xl">
          Open verwijzingen
        </h2>
        <p class="max-w-2xl leading-6 text-gray-600">
          Verwijzingen van huisartsen waarvoor nog geen afspraak is gepland.
        </p>
      </div>
    </div>

    <p
      v-if="loading"
      role="status"
      class="flex items-center gap-3 rounded-2xl border border-gray-200 bg-white p-6 text-gray-700"
    >
      <span
        class="size-5 animate-spin rounded-full border-2 border-blue-200 border-t-blue-700 motion-reduce:animate-none"
        aria-hidden="true"
      ></span>
      Verwijzingen laden…
    </p>
    <p
      v-else-if="message"
      role="alert"
      class="rounded-xl border border-red-700 bg-red-50 p-4 text-red-900"
    >
      {{ message }}
    </p>
    <div v-else class="overflow-hidden rounded-2xl border border-gray-200 bg-white shadow-xs">
      <p v-if="!rows.length" class="px-6 py-12 text-center text-gray-600">
        Geen open verwijzingen op deze pagina.
      </p>
      <div v-else class="overflow-x-auto">
        <table class="w-full text-left text-sm sm:text-base">
          <caption class="sr-only">
            Open verwijzingen voor afspraakplanning
          </caption>
          <thead class="border-b border-gray-200 bg-gray-50">
            <tr>
              <th scope="col" :class="headerClasses">Specialisme</th>
              <th scope="col" :class="headerClasses">Behandelcode</th>
              <th scope="col" :class="headerClasses">Naam patiënt</th>
              <th scope="col" :class="headerClasses">BSN</th>
              <th v-if="canSeePlanning" scope="col" :class="headerClasses">Planning</th>
            </tr>
          </thead>
          <tbody class="divide-y divide-gray-100">
            <tr v-for="row in rows" :key="row.id" class="hover:bg-blue-50/50">
              <td :class="[cellClasses, 'font-medium text-gray-900']">{{ row.specialism }}</td>
              <td :class="cellClasses">
                <span class="rounded-md bg-gray-100 px-2 py-0.5 font-mono text-sm text-gray-800">{{
                  row.treatmentCode
                }}</span>
              </td>
              <td :class="cellClasses">{{ row.patientName }}</td>
              <td :class="[cellClasses, 'tabular-nums text-gray-700']">
                {{ row.bsn }}
              </td>
              <td v-if="canSeePlanning" class="min-w-52 px-3 py-3 sm:px-4">
                <span
                  v-if="row.schedulingIssue === 'ExternalCalendarUnavailable'"
                  class="font-medium text-amber-900"
                >
                  Externe agenda kon niet worden gecontroleerd.
                </span>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
      <nav
        aria-label="Paginering"
        class="flex flex-wrap items-center justify-between gap-3 border-t border-gray-200 bg-gray-50 px-4 py-3"
      >
        <div class="min-w-28">
          <button v-if="page > 1" type="button" :class="pageButtonClasses" @click="load(page - 1)">
            <span aria-hidden="true">←</span> Vorige pagina
          </button>
        </div>
        <span class="text-sm text-gray-700" aria-live="polite">Pagina {{ page }}</span>
        <div class="flex min-w-28 justify-end">
          <button
            v-if="rows.length === 25"
            type="button"
            :class="pageButtonClasses"
            @click="load(page + 1)"
          >
            Volgende pagina <span aria-hidden="true">→</span>
          </button>
        </div>
      </nav>
    </div>
  </section>
</template>
