<script lang="ts" setup>
import { useAuthStore } from '@/stores/auth'
import ContentCard from '@/components/Layout/ContentCard.vue'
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
</script>

<template>
  <div class="mx-auto w-full max-w-2xl px-6 py-8">
    <ContentCard max-width="4xl">
      <template #title>Profiel</template>
      <template #description
        >Beheer hier je persoonlijke instellingen en profiel informatie</template
      >

      <dl
        v-if="authStore.user"
        data-testid="profile-user-info"
        class="grid grid-cols-1 gap-4 sm:grid-cols-2"
      >
        <div class="sm:col-span-2">
          <dt class="text-xs font-semibold uppercase tracking-wide text-gray-700">Naam</dt>
          <dd
            data-testid="profile-full-name"
            class="mt-1 text-sm font-medium text-gray-900"
          >
            {{ authStore.user.fullName || 'Niet vermeld' }}
          </dd>
        </div>

        <div>
          <dt class="text-xs font-semibold uppercase tracking-wide text-gray-700">E-mailadres</dt>
          <dd
            data-testid="profile-email"
            class="mt-1 break-all text-sm text-gray-900"
          >
            {{ authStore.user.email || 'Niet vermeld' }}
          </dd>
        </div>

        <div>
          <dt class="text-xs font-semibold uppercase tracking-wide text-gray-700">Rol</dt>
          <dd
            data-testid="profile-role"
            class="mt-1 text-sm text-gray-900"
          >
            {{ formatRole(authStore.user.role) }}
          </dd>
        </div>
      </dl>

      <p
        v-else
        data-testid="profile-no-user"
        class="text-sm text-gray-700"
      >
        Geen gebruikersgegevens beschikbaar.
      </p>
    </ContentCard>

    <div
      v-if="authStore.user?.role === 'Specialist' && isFeatureEnabled(Feature.CalendarSync)"
      class="mt-6"
    >
      <ContentCard max-width="4xl">
        <template #title>Agenda koppeling</template>
        <template #description> Koppel je persoonlijke agenda aan het systeem </template>
        <CalendarSyncView />
      </ContentCard>
    </div>
  </div>
</template>