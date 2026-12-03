<script setup lang="ts">
import { ref } from 'vue'
import axios from 'axios'
import { useRoute, useRouter } from 'vue-router'
import AuthLayout from '@/components/Layout/AuthLayout.vue'
import BaseInput from '@/components/elements/BaseInput.vue'
import BaseButton from '@/components/elements/BaseButton.vue'
import { useAuthStore } from '@/stores/auth'
import type { LoginChallenge } from '@/types/authentication'

const auth = useAuthStore()
const router = useRouter()
const route = useRoute()

const email = ref('')
const password = ref('')
const code = ref('')
// Gezet na stap 1 (juist wachtwoord): dan wordt de codestap getoond.
const challenge = ref<LoginChallenge | null>(null)
const fieldErrors = ref<{ email: string | null; password: string | null; code: string | null }>({
  email: null,
  password: null,
  code: null,
})
const error = ref<string | null>(null)
const success = ref<string | null>(null)
const loading = ref(false)

function validate(): boolean {
  fieldErrors.value = {
    email: email.value.trim() ? null : 'E-mailadres is verplicht.',
    password: password.value ? null : 'Wachtwoord is verplicht.',
    code: null,
  }
  return !fieldErrors.value.email && !fieldErrors.value.password
}

function statusOf(err: unknown): number | undefined {
  return axios.isAxiosError(err) ? err.response?.status : undefined
}

// 429: de server laat per IP-adres maar een paar pogingen per minuut toe.
const TOO_MANY_ATTEMPTS = 'Te veel pogingen. Wacht een minuut en probeer het opnieuw.'
// 503: de server kon de e-mail met de code niet versturen.
const CODE_NOT_SENT = 'De verificatiecode kon niet worden verstuurd. Probeer het later opnieuw.'

async function submitCredentials() {
  if (!validate()) return
  try {
    challenge.value = await auth.login(email.value.trim(), password.value)
    code.value = ''
  } catch (err) {
    const status = statusOf(err)
    if (status === 429) {
      error.value = TOO_MANY_ATTEMPTS
      return
    }
    error.value =
      status === 401
        ? 'Ongeldig e-mailadres of wachtwoord.'
        : status === 503
          ? CODE_NOT_SENT
          : 'Inloggen is mislukt. Probeer het later opnieuw.'
    password.value = ''
  }
}

async function submitCode() {
  const value = code.value.trim()
  fieldErrors.value.code = /^\d{6}$/.test(value) ? null : 'Voer de 6-cijferige code in.'
  if (fieldErrors.value.code || !challenge.value) return

  try {
    await auth.verifyCode(challenge.value.challengeId, value)
    const redirect = typeof route.query.redirect === 'string' ? route.query.redirect : '/'
    await router.push(redirect.startsWith('/') && !redirect.startsWith('//') ? redirect : '/')
  } catch (err) {
    const status = statusOf(err)
    error.value =
      status === 429
        ? TOO_MANY_ATTEMPTS
        : status === 401
          ? 'Onjuiste of verlopen verificatiecode.'
          : 'Verifiëren is mislukt. Probeer het later opnieuw.'
    code.value = ''
  }
}

async function onSubmit() {
  error.value = null
  success.value = null
  loading.value = true
  try {
    await (challenge.value ? submitCode() : submitCredentials())
  } finally {
    loading.value = false
  }
}

/** Vraagt een nieuwe code aan met de bewaarde gegevens; blijft op de codestap. */
async function resendCode() {
  error.value = null
  success.value = null
  fieldErrors.value.code = null
  loading.value = true
  try {
    const next = await auth.login(email.value.trim(), password.value)
    challenge.value = next
    code.value = ''
    success.value = `Er is een nieuwe code gestuurd naar ${next.maskedEmail}.`
  } catch (err) {
    const status = statusOf(err)
    if (status === 429) {
      error.value = TOO_MANY_ATTEMPTS
    } else if (status === 401) {
      // Gegevens niet meer geldig: terug naar stap 1.
      challenge.value = null
      password.value = ''
      error.value = 'Log opnieuw in om een nieuwe code te ontvangen.'
    } else if (status === 503) {
      error.value = CODE_NOT_SENT
    } else {
      error.value = 'Nieuwe code aanvragen is mislukt. Probeer het later opnieuw.'
    }
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <AuthLayout :error="error" :success="success" @submit="onSubmit">
    <template #title>{{ challenge ? 'Verificatiecode' : 'Inloggen' }}</template>
    <template #subtitle>
      <template v-if="challenge">
        We hebben een code gestuurd naar {{ challenge.maskedEmail }}. De code is 10 minuten geldig.
      </template>
      <template v-else>Log in met uw MediSharp-account.</template>
    </template>

    <template v-if="challenge">
      <BaseInput
        v-model="code"
        label="Verificatiecode"
        autocomplete="one-time-code"
        required
        :disabled="loading"
        :error="fieldErrors.code"
        data-testid="login-code"
      />
    </template>
    <template v-else>
      <BaseInput
        v-model="email"
        label="E-mailadres"
        type="email"
        autocomplete="email"
        required
        :disabled="loading"
        :error="fieldErrors.email"
        data-testid="login-email"
      />
      <BaseInput
        v-model="password"
        label="Wachtwoord"
        type="password"
        autocomplete="current-password"
        required
        :disabled="loading"
        :error="fieldErrors.password"
        data-testid="login-password"
      />
    </template>

    <template #actions>
      <BaseButton type="submit" :disabled="loading" data-testid="login-submit">
        <template v-if="challenge">{{
          loading ? 'Bezig met controleren…' : 'Bevestigen'
        }}</template>
        <template v-else>{{ loading ? 'Bezig met inloggen…' : 'Inloggen' }}</template>
      </BaseButton>
      <button
        v-if="challenge"
        type="button"
        class="text-sm font-medium text-blue-600 hover:underline"
        :disabled="loading"
        data-testid="login-resend"
        @click="resendCode"
      >
        Nieuwe code aanvragen
      </button>
    </template>
  </AuthLayout>
</template>
