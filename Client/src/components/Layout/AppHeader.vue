<script setup lang="ts">
// Bovenbalk met menuknop (alleen op kleine schermen), logo/home-link, applicatienaam en profielmenu.
import IconLogo from '@/components/icons/IconLogo.vue'
import { onBeforeUnmount, onMounted, ref } from 'vue'
import { storeToRefs } from 'pinia'
import { RouterLink, useRouter } from 'vue-router'
import { HugeiconsIcon } from '@hugeicons/vue'
import {
  Cancel01Icon,
  HelpCircleIcon,
  Logout01Icon,
  Menu01Icon,
  UserCircleIcon,
  UserIcon,
} from '@hugeicons/core-free-icons'
import { useAuthStore } from '@/stores/auth'
import { getEnvironmentLabel } from '@/composables/useEnvironmentLabel'
import { useMobileNavigationStore } from '@/stores/mobileNavigation'
import { registeredShortcuts, shortcutLabel } from '@/composables/general/usePageShortcuts'
import { Feature, isFeatureEnabled } from '@/features'

const router = useRouter()
const auth = useAuthStore()
const environmentLabel = getEnvironmentLabel()
const navigation = useMobileNavigationStore()
const { isOpen: navigationOpen } = storeToRefs(navigation)
const { toggle: toggleNavigation } = navigation

const isMenuOpen = ref(false)
const menuRoot = ref<HTMLElement | null>(null)
const menuButton = ref<HTMLButtonElement | null>(null)

function toggleMenu() {
  isMenuOpen.value = !isMenuOpen.value
}

function closeMenu(returnFocus = false) {
  isMenuOpen.value = false
  if (returnFocus) menuButton.value?.focus()
}

// The shortcuts tooltip also opens and closes with a tap or click, because a touch screen has no hover.
const isHelpOpen = ref(false)
const helpRoot = ref<HTMLElement | null>(null)

function onDocumentClick(event: MouseEvent) {
  if (menuRoot.value && !menuRoot.value.contains(event.target as Node)) closeMenu()
  if (helpRoot.value && !helpRoot.value.contains(event.target as Node)) isHelpOpen.value = false
}

function onKeydown(event: KeyboardEvent) {
  if (event.key === 'Escape' && isMenuOpen.value) closeMenu(true)
  if (event.key === 'Escape') isHelpOpen.value = false
}

async function handleLogout() {
  closeMenu()
  await auth.logout()
  await router.push({ name: 'Login' })
}

onMounted(() => {
  document.addEventListener('click', onDocumentClick)
  document.addEventListener('keydown', onKeydown)
})

onBeforeUnmount(() => {
  document.removeEventListener('click', onDocumentClick)
  document.removeEventListener('keydown', onKeydown)
})
</script>
<template>
  <header
    class="flex justify-between items-center gap-2 px-3 py-3 bg-gray-100 border-b border-gray-200 text-gray-900 sm:px-6 sm:py-4"
  >
    <div class="flex min-w-0 items-center gap-1 sm:gap-3">
      <button
        id="menu-button"
        type="button"
        class="flex h-12 w-12 shrink-0 cursor-pointer items-center justify-center rounded-full hover:bg-gray-200 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600 lg:hidden"
        :aria-expanded="navigationOpen"
        aria-controls="main-navigation-panel"
        :aria-label="navigationOpen ? 'Menu sluiten' : 'Menu openen'"
        @click="toggleNavigation"
      >
        <HugeiconsIcon
          :icon="navigationOpen ? Cancel01Icon : Menu01Icon"
          class="h-7 w-7"
          aria-hidden="true"
        />
      </button>
      <RouterLink
        :to="{ name: 'Home' }"
        class="flex items-center justify-center w-12 h-12 shrink-0 rounded-full cursor-pointer focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600"
        aria-label="Home"
        id="home-button"
      >
        <IconLogo class="w-10 h-10 text-gray-900" />
      </RouterLink>
      <!-- Geen h1: elke pagina heeft zijn eigen h1 als hoofdkop. -->
      <p class="truncate text-base sm:text-lg font-semibold">De Zachte Heelmeesters</p>
      <span
        v-if="environmentLabel"
        class="inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-semibold uppercase tracking-wide ring-1 ring-inset"
        :class="environmentLabel.classes"
        id="environment-label"
      >
        {{ environmentLabel.text }}
      </span>
    </div>

    <div class="flex shrink-0 items-center gap-1">
      <!-- Only on pages that have shortcuts; the tooltip shows on hover and on keyboard focus. -->
      <div
        v-if="registeredShortcuts.length > 0"
        ref="helpRoot"
        class="group relative"
        id="shortcuts-help"
      >
        <button
          type="button"
          class="flex items-center justify-center w-8 h-8 rounded-full text-gray-900 hover:bg-gray-200 transition-colors cursor-pointer focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600"
          aria-label="Sneltoetsen"
          aria-describedby="shortcuts-tooltip"
          :aria-expanded="isHelpOpen"
          id="shortcuts-button"
          @click="isHelpOpen = !isHelpOpen"
        >
          <HugeiconsIcon :icon="HelpCircleIcon" class="w-5.5 h-5.5" aria-hidden="true" />
        </button>
        <div
          id="shortcuts-tooltip"
          role="tooltip"
          class="pointer-events-none absolute right-0 top-full z-60 mt-2 w-72 max-w-[85vw] rounded-xl border border-gray-200 bg-white px-4 py-3 text-sm text-gray-900 shadow-lg transition-opacity group-hover:opacity-100 group-has-focus-visible:opacity-100"
          :class="isHelpOpen ? 'opacity-100' : 'opacity-0'"
        >
          <p class="mb-2 font-semibold">Sneltoetsen op deze pagina</p>
          <ul class="space-y-1.5">
            <li
              v-for="shortcut in registeredShortcuts"
              :key="shortcut.key"
              class="flex items-center justify-between gap-3"
            >
              <span>{{ shortcut.description }}</span>
              <kbd
                class="shrink-0 rounded-md border border-gray-300 bg-gray-100 px-1.5 py-0.5 text-xs font-medium whitespace-nowrap"
                >{{ shortcutLabel(shortcut) }}</kbd
              >
            </li>
          </ul>
        </div>
      </div>

      <div ref="menuRoot" class="relative shrink-0">
        <button
          ref="menuButton"
          type="button"
          class="flex items-center justify-center w-12 h-12 rounded-full hover:bg-gray-200 transition-colors cursor-pointer focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600"
          aria-label="Profielmenu"
          aria-haspopup="menu"
          :aria-expanded="isMenuOpen"
          aria-controls="profile-menu"
          id="profile-button"
          @click="toggleMenu"
        >
          <HugeiconsIcon :icon="UserCircleIcon" class="w-8 h-8 text-gray-900" aria-hidden="true" />
        </button>

        <div
          v-show="isMenuOpen"
          id="profile-menu"
          role="menu"
          aria-labelledby="profile-button"
          class="absolute right-0 mt-2 w-64 py-1 bg-white border border-gray-200 rounded-lg shadow-lg z-50"
        >
          <div v-if="auth.user" class="px-4 py-3 border-b border-gray-200" id="profile-menu-user">
            <p class="text-sm font-medium text-gray-900 truncate" :title="auth.user.fullName">
              {{ auth.user.fullName }}
            </p>
            <span
              v-if="auth.roleLabel"
              class="inline-flex items-center mt-1 px-2 py-0.5 rounded-full bg-blue-50 text-xs font-medium text-blue-700 ring-1 ring-inset ring-blue-200"
              id="profile-menu-role"
            >
              {{ auth.roleLabel }}
            </span>
          </div>
          <RouterLink
            v-if="isFeatureEnabled(Feature.Profile)"
            :to="{ name: 'Profile' }"
            role="menuitem"
            id="profile-menu-profile"
            class="flex items-center gap-2 px-4 py-2 text-sm text-gray-900 hover:bg-gray-100 focus:outline-none focus-visible:bg-gray-100"
            @click="closeMenu()"
          >
            <HugeiconsIcon :icon="UserIcon" class="w-5 h-5" aria-hidden="true" />
            Profiel
          </RouterLink>
          <button
            type="button"
            role="menuitem"
            id="profile-menu-logout"
            class="flex w-full items-center gap-2 px-4 py-2 text-sm text-red-700 hover:bg-gray-100 cursor-pointer focus:outline-none focus-visible:bg-gray-100"
            @click="handleLogout"
          >
            <HugeiconsIcon :icon="Logout01Icon" class="w-5 h-5" aria-hidden="true" />
            Uitloggen
          </button>
        </div>
      </div>
    </div>
  </header>
</template>
