<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import axios from 'axios'
import { RouterLink } from 'vue-router'
import { HugeiconsIcon } from '@hugeicons/vue'
import { FilterRemoveIcon, UserAdd01Icon } from '@hugeicons/core-free-icons'
import BaseButton from '@/components/elements/BaseButton.vue'
import ConfirmDialog from '@/components/elements/ConfirmDialog.vue'
import PaginationControls from '@/components/elements/PaginationControls.vue'
import SearchField from '@/components/elements/SearchField.vue'
import SortableColumnHeader from '@/components/elements/SortableColumnHeader.vue'
import FormMessage from '@/components/forms/FormMessage.vue'
import SelectField from '@/components/forms/SelectField.vue'
import UserStatusBadge from '@/components/users/UserStatusBadge.vue'
import { messageOf } from '@/composables/api/types'
import { useFormMessage } from '@/composables/forms/useFormMessage'
import { usePageShortcuts } from '@/composables/general/usePageShortcuts'
import { userService } from '@/services/userService'
import { ROLE_LABELS, useAuthStore } from '@/stores/auth'
import type { UserRole } from '@/types/authentication'
import type { PagedResult } from '@/types/pagination'
import type { UserAccount, UserQuery, UserSortField } from '@/types/user'

const PAGE_SIZE = 20
const SEARCH_DELAY_MS = 300

type StatusFilter = 'active' | 'inactive'

const authStore = useAuthStore()

const searchInput = ref('')
const search = ref('')
const roleFilter = ref<UserRole | ''>('')
const statusFilter = ref<StatusFilter | ''>('')
const sortBy = ref<UserSortField | null>(null)
const sortDescending = ref(false)
const page = ref(1)

const roleOptions = (Object.keys(ROLE_LABELS) as UserRole[]).map((role) => ({
  value: role,
  label: ROLE_LABELS[role],
}))

const statusOptions: { value: StatusFilter; label: string }[] = [
  { value: 'active', label: 'Actief' },
  { value: 'inactive', label: 'Gedeactiveerd' },
]

// ----- Loading the overview -----
const result = ref<PagedResult<UserAccount> | null>(null)
const loading = ref(false)
const error = ref<string | null>(null)

const query = computed<UserQuery>(() => ({
  search: search.value || undefined,
  role: roleFilter.value || undefined,
  isActive: statusFilter.value === '' ? undefined : statusFilter.value === 'active',
  sortBy: sortBy.value ?? undefined,
  sortDescending: sortBy.value ? sortDescending.value : undefined,
  page: page.value,
  pageSize: PAGE_SIZE,
}))

// Cancels the previous request, so a slow old answer never overwrites a newer one.
let controller: AbortController | null = null

async function loadUsers() {
  controller?.abort()
  controller = new AbortController()
  const signal = controller.signal
  loading.value = true
  error.value = null
  try {
    result.value = await userService.getPage(query.value, signal)
  } catch (err) {
    if (axios.isCancel(err)) return
    error.value = messageOf(err)
  } finally {
    if (!signal.aborted) loading.value = false
  }
}

watch(query, () => loadUsers(), { immediate: true })

const users = computed(() => result.value?.items ?? [])

// Wait until the user stops typing, so not every key press sends a request.
let searchTimer: ReturnType<typeof setTimeout> | undefined
watch(searchInput, (value) => {
  clearTimeout(searchTimer)
  searchTimer = setTimeout(() => {
    search.value = value.trim()
  }, SEARCH_DELAY_MS)
})

// A new search, filter or sort starts at page 1 again.
watch([search, roleFilter, statusFilter, sortBy, sortDescending], () => {
  page.value = 1
})

const hasFilters = computed(
  () =>
    searchInput.value.trim() !== '' ||
    roleFilter.value !== '' ||
    statusFilter.value !== '' ||
    sortBy.value !== null,
)

function resetFilters() {
  clearTimeout(searchTimer)
  searchInput.value = ''
  search.value = ''
  roleFilter.value = ''
  statusFilter.value = ''
  sortBy.value = null
  sortDescending.value = false
}

// ----- Sorting -----
const columns: { field: UserSortField; label: string }[] = [
  { field: 'Name', label: 'Naam' },
  { field: 'Email', label: 'E-mailadres' },
  { field: 'Role', label: 'Rol' },
  { field: 'Status', label: 'Status' },
  { field: 'LastLoginAt', label: 'Laatst ingelogd' },
]

function toggleSort(field: UserSortField) {
  if (sortBy.value === field) {
    sortDescending.value = !sortDescending.value
  } else {
    sortBy.value = field
    sortDescending.value = false
  }
}

// ----- Deactivating and reactivating (AC-BEH-04_1) -----
const actionMessage = useFormMessage()
/** The account in the confirmation dialog, or null when the dialog is closed. */
const pendingUser = ref<UserAccount | null>(null)
const changing = ref(false)

const isOwnAccount = (user: UserAccount) => user.id === authStore.user?.id

function askToggle(user: UserAccount) {
  actionMessage.clear()
  pendingUser.value = user
}

async function confirmToggle() {
  const user = pendingUser.value
  if (!user) return
  changing.value = true
  try {
    const updated = user.isActive
      ? await userService.deactivate(user.id)
      : await userService.activate(user.id)
    actionMessage.success(
      updated.isActive
        ? `Het account van ${fullName(updated)} is weer actief. De gebruiker kan weer inloggen.`
        : `Het account van ${fullName(updated)} is gedeactiveerd. De gebruiker kan niet meer inloggen; alle gegevens blijven bewaard.`,
    )
    await loadUsers()
  } catch (err) {
    actionMessage.error(messageOf(err))
  } finally {
    changing.value = false
    pendingUser.value = null
  }
}

// ----- Shortcuts (Ctrl + key), listed in the help icon in the header -----
usePageShortcuts([
  {
    key: 'k',
    description: 'Zoeken',
    allowInInput: true,
    run: () => document.getElementById('users-search')?.focus(),
  },
  { key: 'ArrowLeft', description: 'Vorige pagina', run: () => goToPage(page.value - 1) },
  { key: 'ArrowRight', description: 'Volgende pagina', run: () => goToPage(page.value + 1) },
])

function goToPage(target: number) {
  if (!loading.value && target >= 1 && target <= (result.value?.totalPages ?? 0))
    page.value = target
}

// ----- Formatting -----
const fullName = (user: Pick<UserAccount, 'firstName' | 'lastName'>) =>
  `${user.firstName} ${user.lastName}`

const roleLabel = (user: UserAccount) =>
  user.specialism
    ? `${ROLE_LABELS[user.role]} (${user.specialism})`
    : (ROLE_LABELS[user.role] ?? user.role)

const formatDateTime = (value: string) =>
  new Date(value).toLocaleString('nl-NL', {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  })

const formatDate = (value: string) =>
  new Date(value).toLocaleDateString('nl-NL', { day: 'numeric', month: 'short', year: 'numeric' })
</script>

<template>
  <section class="p-2 sm:p-6 text-gray-900" aria-labelledby="users-title">
    <header class="mb-6 flex flex-wrap items-start justify-between gap-4">
      <div>
        <h1 id="users-title" class="text-2xl font-bold">Gebruikers</h1>
        <p class="mt-1 max-w-3xl text-sm text-gray-700">
          Maak accounts aan en wijzig ze. Een account kan niet worden verwijderd: deactiveer het,
          bijvoorbeeld bij overlijden of vertrek. De gebruiker kan dan niet meer inloggen en alle
          gegevens blijven bewaard.
        </p>
      </div>
      <RouterLink
        :to="{ name: 'UserCreate' }"
        class="inline-flex items-center justify-center gap-2 rounded-xl bg-blue-600 px-5 py-3 text-sm font-medium text-white shadow-sm hover:bg-blue-700 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-500 focus-visible:ring-offset-2"
        data-testid="users-create"
      >
        <HugeiconsIcon :icon="UserAdd01Icon" class="h-5 w-5" aria-hidden="true" />
        Nieuwe gebruiker
      </RouterLink>
    </header>

    <div
      class="mb-4 grid w-full max-w-4xl grid-cols-[minmax(0,1fr)_minmax(0,1fr)_auto] items-end gap-2 sm:grid-cols-[minmax(0,1fr)_13rem_11rem_auto]"
    >
      <div class="col-span-3 min-w-0 sm:col-span-1">
        <SearchField
          id="users-search"
          v-model="searchInput"
          placeholder="Naam of e-mailadres"
          data-testid="users-search"
        />
      </div>
      <div class="min-w-0">
        <SelectField
          id="users-role-filter"
          v-model="roleFilter"
          label="Rol"
          :options="roleOptions"
          empty-label="Alle rollen"
          data-testid="users-role-filter"
        />
      </div>
      <div class="min-w-0">
        <SelectField
          id="users-status-filter"
          v-model="statusFilter"
          label="Status"
          :options="statusOptions"
          empty-label="Alle statussen"
          data-testid="users-status-filter"
        />
      </div>
      <button
        type="button"
        :disabled="!hasFilters"
        class="inline-flex h-10 w-10 shrink-0 items-center justify-center rounded-xl border border-gray-300 bg-white text-gray-700 hover:bg-gray-100 cursor-pointer focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600 disabled:cursor-not-allowed disabled:opacity-40 disabled:hover:bg-white"
        title="Zoeken, filters en sortering wissen"
        aria-label="Zoeken, filters en sortering wissen"
        data-testid="users-reset-filters"
        @click="resetFilters"
      >
        <HugeiconsIcon :icon="FilterRemoveIcon" class="h-5 w-5" aria-hidden="true" />
      </button>
    </div>

    <FormMessage :message="actionMessage.message.value" testid="users-message" class="mb-3" />

    <p v-if="loading && !result" data-testid="users-loading">Gebruikers worden geladen...</p>
    <p v-else-if="error" role="alert" class="text-red-700" data-testid="users-error">
      De gebruikers konden niet worden geladen. Probeer het later opnieuw.
    </p>
    <p v-else-if="users.length === 0" data-testid="users-empty">
      {{
        hasFilters
          ? 'Geen gebruikers gevonden voor deze zoekopdracht.'
          : 'Er zijn nog geen gebruikers.'
      }}
    </p>

    <template v-else>
      <div class="relative overflow-x-auto rounded-2xl border border-gray-200 bg-white shadow-sm">
        <table class="w-full text-left text-sm" data-testid="users-table" :aria-busy="loading">
          <caption class="sr-only">
            Gebruikers. Klik op een kolomkop om te sorteren.
          </caption>
          <thead class="bg-gray-50 text-gray-700">
            <tr>
              <SortableColumnHeader
                v-for="column in columns"
                :key="column.field"
                :label="column.label"
                :active="sortBy === column.field"
                :descending="sortDescending"
                :data-testid="`users-sort-${column.field}`"
                @sort="toggleSort(column.field)"
              />
              <th scope="col" class="px-4 py-3 font-semibold">
                <span class="sr-only">Acties</span>
              </th>
            </tr>
          </thead>
          <tbody>
            <tr
              v-for="user in users"
              :key="user.id"
              class="border-t border-gray-200"
              :class="user.isActive ? '' : 'bg-gray-50 text-gray-600'"
              :data-testid="`user-row-${user.id}`"
            >
              <td class="px-4 py-3 font-medium">
                {{ fullName(user) }}
                <span v-if="isOwnAccount(user)" class="font-normal text-gray-600">(u)</span>
              </td>
              <td class="px-4 py-3 wrap-anywhere">{{ user.email }}</td>
              <td class="px-4 py-3 whitespace-nowrap">{{ roleLabel(user) }}</td>
              <td class="px-4 py-3" :data-testid="`user-status-${user.id}`">
                <UserStatusBadge :user="user" />
                <span v-if="user.deactivatedAt" class="ml-1 block text-xs text-gray-600">
                  sinds {{ formatDate(user.deactivatedAt) }}
                </span>
              </td>
              <td class="px-4 py-3 whitespace-nowrap">
                {{ user.lastLoginAt ? formatDateTime(user.lastLoginAt) : 'Nog nooit' }}
              </td>
              <td class="px-4 py-3">
                <div class="flex flex-wrap justify-end gap-2">
                  <RouterLink
                    :to="{ name: 'UserEdit', params: { id: user.id } }"
                    class="inline-flex items-center rounded-xl border border-gray-200 bg-white px-3 py-2 text-sm font-medium text-gray-900 shadow-sm hover:bg-gray-100 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600 focus-visible:ring-offset-2"
                    :aria-label="`${fullName(user)} wijzigen`"
                    :data-testid="`user-edit-${user.id}`"
                  >
                    Wijzigen
                  </RouterLink>
                  <!-- The own account cannot be deactivated, so there is always an administrator left. -->
                  <BaseButton
                    v-if="!isOwnAccount(user)"
                    :variant="user.isActive ? 'danger' : 'secondary'"
                    class="px-3! py-2!"
                    :aria-label="`${fullName(user)} ${user.isActive ? 'deactiveren' : 'activeren'}`"
                    :data-testid="`user-toggle-${user.id}`"
                    @click="askToggle(user)"
                  >
                    {{ user.isActive ? 'Deactiveren' : 'Activeren' }}
                  </BaseButton>
                </div>
              </td>
            </tr>
          </tbody>
        </table>
      </div>

      <PaginationControls
        v-model:page="page"
        :total-pages="result?.totalPages ?? 0"
        :loading="loading"
        label="Paginering gebruikers"
      />
    </template>

    <ConfirmDialog
      :open="pendingUser !== null"
      :title="pendingUser?.isActive ? 'Account deactiveren?' : 'Account weer activeren?'"
      :confirm-label="pendingUser?.isActive ? 'Deactiveren' : 'Activeren'"
      :danger="pendingUser?.isActive ?? false"
      :loading="changing"
      testid="users-confirm"
      @confirm="confirmToggle"
      @cancel="pendingUser = null"
    >
      <template v-if="pendingUser?.isActive">
        <p>
          <strong>{{ fullName(pendingUser) }}</strong> ({{ pendingUser.email }}) kan daarna niet
          meer inloggen. Open sessies worden direct beëindigd.
        </p>
        <p>
          Het account en alle gegevens blijven bewaard, zoals wettelijk verplicht. U kunt het
          account later weer activeren.
        </p>
      </template>
      <p v-else-if="pendingUser">
        <strong>{{ fullName(pendingUser) }}</strong> ({{ pendingUser.email }}) kan daarna weer
        inloggen met het bestaande wachtwoord.
      </p>
    </ConfirmDialog>
  </section>
</template>
