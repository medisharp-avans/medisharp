<script setup lang="ts">
import { ref } from 'vue'
import axios from 'axios'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import AuthLayout from '@/components/Layout/AuthLayout.vue'
import BaseInput from '@/components/elements/BaseInput.vue'
import BaseButton from '@/components/elements/BaseButton.vue'
import { useAuthStore } from '@/stores/auth'

// oxlint-disable-next-line vue/no-export-in-script-setup
export const PASSWORD_MIN_LENGTH = 8
const MAX_LENGTH = 128

const auth = useAuthStore()
const route = useRoute()
const router = useRouter()

const token = typeof route.query.token === 'string' ? route.query.token : ''
const password = ref('')
const confirmation = ref('')
const fieldErrors = ref<{ password: string | null; confirmation: string | null }>({
  password: null,
  confirmation: null,
})
const error = ref<string | null>(token ? null : 'Deze link is ongeldig. Vraag een nieuwe link aan.')
const linkInvalid = ref(!token)
const loading = ref(false)

function validate(): boolean {
  const length = password.value.length
  fieldErrors.value = {
    password: !password.value
      ? 'Nieuw wachtwoord is verplicht.'
      : length < 8 || length > 128
        ? `Het wachtwoord moet minimaal ${PASSWORD_MIN_LENGTH} en maximaal ${MAX_LENGTH} tekens lang zijn.`
        : null,
    confirmation:
      confirmation.value === password.value ? null : 'De wachtwoorden komen niet overeen.',
  }
  return !fieldErrors.value.password && !fieldErrors.value.confirmation
}

async function onSubmit() {
  if (linkInvalid.value) return
  error.value = null
  if (!validate()) return

  loading.value = true
  try {
    await auth.resetPassword(token, password.value)
    await router.push({ name: 'Login', query: { reset: '1' } })
  } catch (err) {
    const status = axios.isAxiosError(err) ? err.response?.status : undefined
    password.value = ''
    confirmation.value = ''
    if (status === 400) {
      linkInvalid.value = true
      error.value = 'Deze link is ongeldig of verlopen. Vraag een nieuwe link aan.'
    } else if (status === 429) {
      error.value = 'Te veel pogingen. Wacht een minuut en probeer het opnieuw.'
    } else {
      error.value = 'Het wachtwoord kon niet worden gewijzigd. Probeer het later opnieuw.'
    }
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <AuthLayout :error="error" @submit="onSubmit">
    <template #title>Nieuw wachtwoord instellen</template>
    <template #subtitle>
      Kies een nieuw wachtwoord van minimaal {{ PASSWORD_MIN_LENGTH }} tekens. Daarna kunt u er
      direct mee inloggen; een eventuele blokkade van uw account is dan opgeheven.
    </template>

    <template v-if="!linkInvalid">
      <BaseInput
        v-model="password"
        label="Nieuw wachtwoord"
        type="password"
        autocomplete="new-password"
        required
        :disabled="loading"
        :error="fieldErrors.password"
        data-testid="reset-password"
      />
      <BaseInput
        v-model="confirmation"
        label="Herhaal nieuw wachtwoord"
        type="password"
        autocomplete="new-password"
        required
        :disabled="loading"
        :error="fieldErrors.confirmation"
        data-testid="reset-confirmation"
      />
    </template>

    <template #actions>
      <BaseButton v-if="!linkInvalid" type="submit" :disabled="loading" data-testid="reset-submit">
        {{ loading ? 'Bezig met opslaan…' : 'Wachtwoord opslaan' }}
      </BaseButton>
      <RouterLink
        v-else
        :to="{ name: 'ForgotPassword' }"
        class="inline-flex items-center justify-center px-5 py-3 bg-blue-600 hover:bg-blue-700 text-white font-medium text-sm rounded-xl shadow-sm transition-all focus:outline-none focus-visible:ring-2 focus-visible:ring-offset-2 focus-visible:ring-blue-500"
        data-testid="reset-request-new-link"
      >
        Nieuwe link aanvragen
      </RouterLink>
    </template>

    <template #footer>
      <RouterLink :to="{ name: 'Login' }" class="font-medium text-blue-600 hover:underline">
        Terug naar inloggen
      </RouterLink>
    </template>
  </AuthLayout>
</template>
