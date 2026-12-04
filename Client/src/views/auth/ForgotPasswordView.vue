<script setup lang="ts">
import { ref } from 'vue'
import axios from 'axios'
import { RouterLink, useRoute } from 'vue-router'
import AuthLayout from '@/components/Layout/AuthLayout.vue'
import BaseInput from '@/components/elements/BaseInput.vue'
import BaseButton from '@/components/elements/BaseButton.vue'
import { useAuthStore } from '@/stores/auth'

const auth = useAuthStore()
const route = useRoute()

// Het e-mailadres van het inlogscherm, zodat de gebruiker het niet opnieuw hoeft te typen.
const email = ref(typeof route.query.email === 'string' ? route.query.email : '')
const emailError = ref<string | null>(null)
const error = ref<string | null>(null)
const success = ref<string | null>(null)
const loading = ref(false)

async function onSubmit() {
  error.value = null
  success.value = null
  const value = email.value.trim()
  emailError.value = value ? null : 'E-mailadres is verplicht.'
  if (emailError.value) return

  loading.value = true
  try {
    await auth.forgotPassword(value)
    success.value =
      'Als dit e-mailadres bij ons bekend is, ontvangt u binnen enkele minuten een e-mail met een link om een nieuw wachtwoord in te stellen.'
  } catch (err) {
    const status = axios.isAxiosError(err) ? err.response?.status : undefined
    error.value =
      status === 400
        ? 'Vul een geldig e-mailadres in.'
        : status === 429
          ? 'Te veel pogingen. Wacht een minuut en probeer het opnieuw.'
          : 'De e-mail kon niet worden verstuurd. Probeer het later opnieuw.'
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <AuthLayout :error="error" :success="success" @submit="onSubmit">
    <template #title>Wachtwoord vergeten</template>
    <template #subtitle>
      Vul uw e-mailadres in. U ontvangt een link om een nieuw wachtwoord in te stellen. Is uw
      account geblokkeerd? Dan wordt de blokkade daarmee ook opgeheven.
    </template>

    <BaseInput
      v-model="email"
      label="E-mailadres"
      type="email"
      autocomplete="email"
      required
      :disabled="loading"
      :error="emailError"
      data-testid="forgot-email"
    />

    <template #actions>
      <BaseButton type="submit" :disabled="loading" data-testid="forgot-submit">
        {{ loading ? 'Bezig met versturen…' : 'Link versturen' }}
      </BaseButton>
    </template>

    <template #footer>
      <RouterLink
        :to="{ name: 'Login' }"
        class="font-medium text-blue-600 hover:underline"
        data-testid="forgot-back-to-login"
      >
        Terug naar inloggen
      </RouterLink>
    </template>
  </AuthLayout>
</template>
