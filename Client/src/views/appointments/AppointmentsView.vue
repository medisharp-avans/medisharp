<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import BaseButton from '@/components/elements/BaseButton.vue'
import { appointmentService } from '@/services/appointmentService'
import { useAuthStore } from '@/stores/auth'
import type { OverdueReferralAppointmentsPage } from '@/types/appointment'

const auth = useAuthStore()
const isAdministration = computed(() => auth.user?.role === 'Ziekenhuismedewerker')
const overdue = ref<OverdueReferralAppointmentsPage>({ items: [], hasNextPage: false })
const page = ref(1)
const loading = ref(false)
const error = ref('')
const dateFormat = new Intl.DateTimeFormat('nl-NL', { dateStyle: 'medium', timeStyle: 'short' })

async function loadPage(target: number) {
  page.value = target
  loading.value = true
  error.value = ''
  try {
    overdue.value = await appointmentService.getOverdueReferralAppointments(target)
  } catch {
    error.value = 'De termijnmeldingen konden niet worden opgehaald.'
  } finally {
    loading.value = false
  }
}

onMounted(() => {
  if (isAdministration.value) void loadPage(1)
})
</script>

<template>
  <section
    v-if="isAdministration"
    class="mx-auto max-w-5xl space-y-4 pb-8"
    aria-labelledby="appointments-title"
  >
    <h2 id="appointments-title" class="text-2xl font-semibold sm:text-3xl">Afspraken</h2>
    <h3 class="text-lg font-semibold">Streeftermijn overschreden</h3>
    <p class="text-gray-600">
      Afspraken die automatisch meer dan drie weken na ontvangst van de verwijzing zijn ingepland.
    </p>
    <p v-if="loading" role="status">Termijnmeldingen laden…</p>
    <div v-else-if="error" class="space-y-2">
      <p role="alert">{{ error }}</p>
      <BaseButton variant="secondary" @click="loadPage(page)">Opnieuw proberen</BaseButton>
    </div>
    <p v-else-if="overdue.items.length === 0" role="status">
      Geen termijnmeldingen op deze pagina.
    </p>
    <div v-else class="overflow-x-auto rounded-xl border border-gray-200">
      <table class="w-full text-left text-sm">
        <caption class="sr-only">
          Afspraken buiten de streeftermijn
        </caption>
        <thead class="bg-gray-50">
          <tr>
            <th scope="col" class="p-3">Verwijzing</th>
            <th scope="col" class="p-3">Specialisme</th>
            <th scope="col" class="p-3">Afspraak</th>
          </tr>
        </thead>
        <tbody class="divide-y divide-gray-200">
          <tr v-for="item in overdue.items" :key="item.referralId">
            <td class="p-3">{{ item.referralId }}</td>
            <td class="p-3">{{ item.specialism }}</td>
            <td class="p-3">
              <time :datetime="item.startTime">{{
                dateFormat.format(new Date(item.startTime))
              }}</time>
            </td>
          </tr>
        </tbody>
      </table>
    </div>
    <nav
      v-if="!loading && !error && (page > 1 || overdue.hasNextPage)"
      aria-label="Paginering termijnmeldingen"
      class="flex flex-wrap items-center gap-3"
    >
      <BaseButton v-if="page > 1" variant="secondary" @click="loadPage(page - 1)">
        Vorige pagina
      </BaseButton>
      <span aria-live="polite">Pagina {{ page }}</span>
      <BaseButton v-if="overdue.hasNextPage" variant="secondary" @click="loadPage(page + 1)">
        Volgende pagina
      </BaseButton>
    </nav>
  </section>
  <p v-else>Dit is de algemene afspraken pagina</p>
</template>
