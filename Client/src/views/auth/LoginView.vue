<script setup lang="ts">
import { ref } from 'vue'
import axios from 'axios'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import AuthLayout from '@/components/Layout/AuthLayout.vue'
import BaseInput from '@/components/elements/BaseInput.vue'
import BaseButton from '@/components/elements/BaseButton.vue'
import { isAccountLockedError, useAuthStore } from '@/stores/auth'
import { Feature, isFeatureEnabled } from '@/features'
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
const success = ref<string | null>(
  route.query.reset ? 'Uw wachtwoord is gewijzigd. Log in met uw nieuwe wachtwoord.' : null,
)
const loading = ref(false)
const locked = ref(false)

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
const TOO_MANY_ATTEMPTS = 'Te veel pogingen. Wacht maximaal een minuut en probeer het opnieuw.'
// 503: de server kon de e-mail met de code niet versturen.
const CODE_NOT_SENT = 'De verificatiecode kon niet worden verstuurd. Probeer het later opnieuw.'
// 423: het account is geblokkeerd; alleen een nieuw wachtwoord heft dat op.
const ACCOUNT_LOCKED =
  'Uw account is geblokkeerd na 8 mislukte inlogpogingen. Stel een nieuw wachtwoord in om de blokkade op te heffen.'

function showLocked() {
  challenge.value = null
  password.value = ''
  code.value = ''
  locked.value = true
  error.value = ACCOUNT_LOCKED
}

async function submitCredentials() {
  if (!validate()) return
  try {
    challenge.value = await auth.login(email.value.trim(), password.value)
    code.value = ''
  } catch (err) {
    if (isAccountLockedError(err)) return showLocked()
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
    if (isAccountLockedError(err)) return showLocked()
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
  locked.value = false
  loading.value = true
  try {
    await (challenge.value ? submitCode() : submitCredentials())
  } finally {
    loading.value = false
  }
}

function passEmailToReset() {
  auth.pendingResetEmail = email.value.trim() || null
}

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
    if (isAccountLockedError(err)) {
      showLocked()
    } else if (status === 429) {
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
      <RouterLink
        v-if="locked && isFeatureEnabled(Feature.PasswordReset)"
        :to="{ name: 'ForgotPassword' }"
        class="inline-flex items-center justify-center px-5 py-3 bg-white hover:bg-gray-100 text-gray-900 border border-gray-200 font-medium text-sm rounded-xl shadow-sm transition-all focus:outline-none focus-visible:ring-2 focus-visible:ring-offset-2 focus-visible:ring-gray-400"
        data-testid="login-reset-password"
        @click="passEmailToReset"
      >
        Nieuw wachtwoord instellen
      </RouterLink>
    </template>

    <template v-if="!challenge && isFeatureEnabled(Feature.PasswordReset)" #footer>
      <RouterLink
        :to="{ name: 'ForgotPassword' }"
        class="font-medium text-blue-600 hover:underline"
        data-testid="login-forgot-password"
        @click="passEmailToReset"
      >
        Wachtwoord vergeten?
      </RouterLink>
    </template>
  </AuthLayout>
</template>
