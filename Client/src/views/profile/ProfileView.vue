<script lang="ts" setup>
import { useAuthStore } from '@/stores/auth'
import CalendarSyncView from './CalendarSyncView.vue'
import { Feature, isFeatureEnabled } from '@/features'

const authStore = useAuthStore()

function formatRole(role?: string | null): string {
  switch (role) {
    case 'Patient':
      return 'Patiënt'
    case 'Huisarts':
      return 'Huisarts'
    case 'Specialist':
      return 'Specialist'
    default:
      return role || 'Niet vermeld'
  }
}

const cardClasses = 'rounded-2xl border border-gray-200 bg-white p-4 shadow-xs sm:p-6'
</script>

<template>
  <section class="mx-auto max-w-5xl space-y-6 py-4" aria-labelledby="profile-title">
    <header class="space-y-2">
      <h1 id="profile-title" class="text-2xl leading-tight font-semibold sm:text-3xl">Profiel</h1>
      <p class="max-w-2xl leading-6 text-gray-600">
        Hier zie je met welk account je bent ingelogd
        <template v-if="authStore.user?.role === 'Specialist'">
          en beheer je de koppeling met je agenda</template
        >.
      </p>
    </header>

    <section :class="cardClasses" aria-labelledby="profile-account-title">
      <h2 id="profile-account-title" class="text-lg font-semibold">Accountgegevens</h2>

      <dl
        v-if="authStore.user"
        data-testid="profile-user-info"
        class="mt-4 grid grid-cols-1 gap-x-8 gap-y-4 sm:grid-cols-2"
      >
        <div class="sm:col-span-2">
          <dt class="text-sm text-gray-600">Naam</dt>
          <dd data-testid="profile-full-name" class="mt-1 font-medium text-gray-900">
            {{ authStore.user.fullName || 'Niet vermeld' }}
          </dd>
        </div>

        <div class="min-w-0">
          <dt class="text-sm text-gray-600">E-mailadres</dt>
          <dd data-testid="profile-email" class="mt-1 break-all text-gray-900">
            {{ authStore.user.email || 'Niet vermeld' }}
          </dd>
        </div>

        <div>
          <dt class="text-sm text-gray-600">Rol</dt>
          <dd data-testid="profile-role" class="mt-1 text-gray-900">
            {{ formatRole(authStore.user.role) }}
          </dd>
        </div>
      </dl>

      <p v-else data-testid="profile-no-user" class="mt-4 text-gray-700">
        Geen gebruikersgegevens beschikbaar.
      </p>
    </section>

    <section
      v-if="authStore.user?.role === 'Specialist' && isFeatureEnabled(Feature.CalendarSync)"
      :class="cardClasses"
      aria-labelledby="profile-calendar-title"
    >
      <h2 id="profile-calendar-title" class="text-lg font-semibold">Agenda koppelen</h2>
      <p class="mt-1 max-w-2xl text-gray-600">
        Koppel je persoonlijke agenda, zodat je bezette momenten automatisch worden meegenomen bij
        het plannen van afspraken.
      </p>
      <CalendarSyncView />
    </section>
  </section>
</template>
