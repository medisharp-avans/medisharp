<script setup lang="ts">
import { RouterLink } from 'vue-router'
import ErrorTemplate from '@/views/errors/ErrorTemplate.vue'
import { Feature, isFeatureEnabled } from '@/features'

const canResetPassword = isFeatureEnabled(Feature.PasswordReset)
</script>

<template>
  <ErrorTemplate>
    <template #title>Account geblokkeerd</template>
    <p data-testid="account-locked-message">
      Uw account is geblokkeerd na 8 mislukte inlogpogingen. U heeft daarom geen toegang tot deze
      pagina.
      <template v-if="canResetPassword">
        Stel een nieuw wachtwoord in om de blokkade zelf op te heffen.
      </template>
      <template v-else>Neem contact op met de beheerder om de blokkade op te heffen.</template>
    </p>
    <template #actions>
      <RouterLink
        v-if="canResetPassword"
        :to="{ name: 'ForgotPassword' }"
        class="inline-flex items-center justify-center px-5 py-3 bg-blue-600 hover:bg-blue-700 text-white font-medium text-sm rounded-xl transition-all focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-500 focus-visible:ring-offset-2 shadow-sm"
        data-testid="account-locked-reset"
      >
        Nieuw wachtwoord instellen
      </RouterLink>
    </template>
  </ErrorTemplate>
</template>
