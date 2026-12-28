<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { RouterLink, useRoute } from 'vue-router'
import BaseButton from '@/components/elements/BaseButton.vue'
import BaseInput from '@/components/elements/BaseInput.vue'
import SelectField from '@/components/forms/SelectField.vue'
import SubmitButton from '@/components/forms/SubmitButton.vue'
import PageHeader from '@/components/Layout/PageHeader.vue'
import UserStatusBadge from '@/components/users/UserStatusBadge.vue'
import { useForm } from '@/composables/forms/useForm'
import { userService } from '@/services/userService'
import { ROLE_LABELS, useAuthStore } from '@/stores/auth'
import type { UserRole } from '@/types/authentication'
import {
  ROLE_REQUIRED_MESSAGE,
  specialismOptions,
  STAFF_ROLES,
  type CreatedUser,
  type UserAccount,
  type UserForm,
} from '@/types/user'
import { getApiErrorMessage } from '@/utils/apiError'
import { dismissNotification, notifyFail, notifySuccess } from '@/utils/notify'

const route = useRoute()
const authStore = useAuthStore()

/** The id of the account being changed, or null for a new account. */
const userId = computed(() => {
  const id = Number(route.params.id)
  return Number.isInteger(id) && id > 0 ? id : null
})
const isEdit = computed(() => userId.value !== null)
const description = computed(() =>
  isEdit.value
    ? 'Wijzig de naam, het e-mailadres of de rol van dit account.'
    : "Maak een account aan voor een nieuwe medewerker. Na het opslaan ziet u eenmalig het eerste wachtwoord. Licenties voor andere programma's, zoals Word, regelt het ziekenhuis zelf.",
)

const emptyForm: UserForm = { firstName: '', lastName: '', email: '', role: '', specialism: '' }

const messageToast = { testId: 'user-form-message' }
const existing = ref<UserAccount | null>(null)
const loadError = ref<string | null>(null)
const created = ref<CreatedUser | null>(null)
const copied = ref(false)

const required = (label: string) => (value: string) => !!value.trim() || `Vul ${label} in.`

const { values, errors, isSubmitting, handleSubmit, setValues } = useForm<UserForm>({
  initialValues: emptyForm,
  rules: {
    firstName: required('de voornaam'),
    lastName: required('de achternaam'),
    email: (value) =>
      !value.trim()
        ? 'Vul het e-mailadres in.'
        : /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(value.trim()) || 'Vul een geldig e-mailadres in.',
    role: (value) => value !== '' || ROLE_REQUIRED_MESSAGE,
    specialism: (value): true | string =>
      values.value.role !== 'Specialist' || value !== '' || 'Kies het specialisme.',
  },
  onSubmit: save,
})

/** A patient account stays a patient account, and nobody changes their own role. */
const roleLocked = computed(
  () =>
    isEdit.value &&
    (existing.value?.role === 'Patient' || existing.value?.id === authStore.user?.id),
)

const roleHint = computed(() => {
  if (!isEdit.value) return 'De rol bepaalt wat de gebruiker in MediSharp mag.'
  if (existing.value?.role === 'Patient')
    return 'Een patiëntaccount hoort bij een patiëntdossier en kan geen andere rol krijgen.'
  if (existing.value?.id === authStore.user?.id)
    return 'Uw eigen rol kan alleen een andere systeembeheerder wijzigen.'
  return 'De gebruiker krijgt direct de rechten van de nieuwe rol.'
})

const roleOptions = computed<{ value: UserRole; label: string }[]>(() => {
  const roles = roleLocked.value && existing.value ? [existing.value.role] : STAFF_ROLES
  return roles.map((role) => ({ value: role, label: ROLE_LABELS[role] }))
})

onMounted(async () => {
  if (userId.value === null) return
  try {
    const user = await userService.get(userId.value)
    existing.value = user
    setValues({
      firstName: user.firstName,
      lastName: user.lastName,
      email: user.email,
      role: user.role,
      specialism: user.specialism ?? '',
    })
  } catch (err) {
    loadError.value = getApiErrorMessage(err) ?? 'Deze gebruiker kon niet worden geladen.'
  }
})

async function save(form: UserForm): Promise<void | false> {
  dismissNotification()
  try {
    if (userId.value === null) {
      created.value = await userService.create(form)
      copied.value = false
      return
    }
    existing.value = await userService.update(userId.value, form)
    notifySuccess('De wijzigingen zijn opgeslagen.', messageToast)
    // Keep the saved values in the form instead of the empty initial values.
    setValues({ ...form, specialism: form.role === 'Specialist' ? form.specialism : '' })
    return false
  } catch (err) {
    notifyFail(err, 'Het account kon niet worden opgeslagen. Probeer het opnieuw.', messageToast)
    return false
  }
}

async function copyPassword() {
  if (!created.value) return
  try {
    await navigator.clipboard.writeText(created.value.temporaryPassword)
    copied.value = true
  } catch {
    // Clipboard not allowed: the password is still on the screen to copy by hand.
    copied.value = false
  }
}

function createAnother() {
  created.value = null
}

const fullName = (user: Pick<UserAccount, 'firstName' | 'lastName'>) =>
  `${user.firstName} ${user.lastName}`
</script>

<template>
  <section class="mx-auto max-w-2xl space-y-6 pb-8" aria-labelledby="user-form-title">
    <PageHeader
      :title="isEdit ? 'Gebruiker wijzigen' : 'Nieuwe gebruiker'"
      title-id="user-form-title"
      :description="description"
    />

    <div class="min-w-0 rounded-2xl border border-gray-200 bg-white p-4 shadow-xs sm:p-6">
      <!-- After creating: the first password, shown once. -->
      <div v-if="created" class="space-y-4" data-testid="user-created">
        <p role="status" class="rounded-md bg-green-50 p-3 text-green-800">
          Het account van <strong>{{ fullName(created.user) }}</strong> is aangemaakt met de rol
          {{ ROLE_LABELS[created.user.role] }}. De medewerker kan direct inloggen.
        </p>
        <div class="rounded-xl border border-amber-300 bg-amber-50 p-4">
          <p class="text-sm font-medium text-amber-900" id="temporary-password-label">
            Eerste wachtwoord voor {{ created.user.email }}
          </p>
          <p
            class="mt-2 rounded-md bg-white px-3 py-2 font-mono text-base break-all text-gray-900 select-all"
            aria-labelledby="temporary-password-label"
            data-testid="user-temporary-password"
          >
            {{ created.temporaryPassword }}
          </p>
          <p class="mt-2 text-sm text-amber-900">
            Geef dit wachtwoord veilig door aan de medewerker. Het wordt niet opgeslagen en is na
            het verlaten van deze pagina niet meer te zien.
          </p>
          <BaseButton
            variant="secondary"
            class="mt-3"
            data-testid="user-copy-password"
            @click="copyPassword"
          >
            {{ copied ? 'Gekopieerd' : 'Wachtwoord kopiëren' }}
          </BaseButton>
          <span class="sr-only" aria-live="polite">{{
            copied ? 'Wachtwoord gekopieerd' : ''
          }}</span>
        </div>
        <div class="flex flex-col gap-3 sm:flex-row">
          <RouterLink
            :to="{ name: 'Users' }"
            class="inline-flex items-center justify-center rounded-xl bg-blue-600 px-5 py-3 text-sm font-medium text-white shadow-sm hover:bg-blue-700 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-500 focus-visible:ring-offset-2"
            data-testid="user-back-to-list"
          >
            Naar het overzicht
          </RouterLink>
          <BaseButton variant="secondary" data-testid="user-create-another" @click="createAnother">
            Nog een gebruiker aanmaken
          </BaseButton>
        </div>
      </div>

      <div v-else-if="isEdit && loadError" class="space-y-4">
        <p role="alert" class="text-red-700" data-testid="user-form-message">{{ loadError }}</p>
        <RouterLink :to="{ name: 'Users' }" class="text-blue-700 underline">
          Terug naar het overzicht
        </RouterLink>
      </div>

      <p v-else-if="isEdit && !existing" data-testid="user-loading">Gebruiker wordt geladen...</p>

      <form
        v-else
        class="space-y-5"
        novalidate
        data-testid="user-form"
        @submit.prevent="handleSubmit"
      >
        <div v-if="existing" class="flex flex-wrap items-center gap-2 text-sm text-gray-700">
          Status: <UserStatusBadge :user="existing" />
          <span v-if="!existing.isActive">
            Dit account kan niet inloggen. Activeer het opnieuw in het overzicht.
          </span>
        </div>

        <div class="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <BaseInput
            id="user-first-name"
            v-model="values.firstName"
            label="Voornaam"
            autocomplete="off"
            :maxlength="100"
            required
            :error="errors.firstName"
            data-testid="user-first-name"
          />
          <BaseInput
            id="user-last-name"
            v-model="values.lastName"
            label="Achternaam"
            autocomplete="off"
            :maxlength="100"
            required
            :error="errors.lastName"
            data-testid="user-last-name"
          />
        </div>

        <BaseInput
          id="user-email"
          v-model="values.email"
          label="E-mailadres"
          type="email"
          inputmode="email"
          autocomplete="off"
          :maxlength="100"
          required
          hint="Hiermee logt de gebruiker in en hierheen gaat de inlogcode."
          :error="errors.email"
          data-testid="user-email"
        />

        <SelectField
          id="user-role"
          v-model="values.role"
          label="Rol"
          :options="roleOptions"
          placeholder="Kies een rol"
          required
          :disabled="roleLocked"
          :hint="roleHint"
          :error="errors.role"
          data-testid="user-role"
        />

        <SelectField
          v-if="values.role === 'Specialist'"
          id="user-specialism"
          v-model="values.specialism"
          label="Specialisme"
          :options="specialismOptions"
          placeholder="Kies een specialisme"
          required
          :error="errors.specialism"
          data-testid="user-specialism"
        />

        <div class="flex flex-col-reverse gap-3 sm:flex-row sm:justify-end">
          <RouterLink
            :to="{ name: 'Users' }"
            class="inline-flex items-center justify-center rounded-xl border border-gray-200 bg-white px-5 py-3 text-sm font-medium text-gray-900 shadow-sm hover:bg-gray-100 focus:outline-none focus-visible:ring-2 focus-visible:ring-gray-400 focus-visible:ring-offset-2"
            data-testid="user-cancel"
          >
            {{ isEdit ? 'Terug' : 'Annuleren' }}
          </RouterLink>
          <SubmitButton :loading="isSubmitting" data-testid="user-save">
            {{ isEdit ? 'Wijzigingen opslaan' : 'Account aanmaken' }}
          </SubmitButton>
        </div>
      </form>
    </div>
  </section>
</template>
