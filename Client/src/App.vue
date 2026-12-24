<script setup lang="ts">
// Hoofdlayout: header + zijnavigatie + inhoud. Routes met meta.hideLayout (bv. foutpagina's)
// tonen alleen de inhoud.
import AppHeader from '@/components/Layout/AppHeader.vue'
import AppMain from '@/components/Layout/AppMain.vue'
import AppNavigation from '@/components/Layout/AppNavigation.vue'
import AppToaster from '@/components/Layout/AppToaster.vue'
import { nextTick, onMounted, onUnmounted, watch } from 'vue'
import { storeToRefs } from 'pinia'
import { RouterView, useRoute } from 'vue-router'
import { useKeyboardShortcuts } from '@/composables/general/useKeyboardShortcuts'
import { useMobileNavigationStore } from '@/stores/mobileNavigation'

const route = useRoute()
const navigation = useMobileNavigationStore()
const { isOpen: navigationOpen } = storeToRefs(navigation)
const { close: closeNavigation } = navigation

useKeyboardShortcuts()

watch(() => route.fullPath, closeNavigation)

watch(navigationOpen, async (open) => {
  await nextTick()
  const target = open
    ? document.getElementById('main-navigation')?.querySelector<HTMLElement>('a')
    : document.getElementById('menu-button')
  if (target?.getClientRects().length) target.focus()
})

const largeScreen = window.matchMedia?.('(min-width: 1024px)')
function closeOnLargeScreen(event: MediaQueryListEvent) {
  if (event.matches) closeNavigation()
}

onMounted(() => largeScreen?.addEventListener('change', closeOnLargeScreen))
onUnmounted(() => largeScreen?.removeEventListener('change', closeOnLargeScreen))
</script>

<template>
  <!-- Page-wide messages (errors, confirmations) appear here, see utils/notify.ts. -->
  <AppToaster />

  <a
    href="#main-content"
    class="sr-only focus:not-sr-only focus:fixed focus:top-2 focus:left-2 focus:z-50 focus:px-4 focus:py-2 focus:bg-white focus:text-gray-900 focus:rounded-xl focus:ring-2 focus:ring-blue-600"
  >
    Ga naar hoofdinhoud
  </a>

  <div v-if="route.meta.hideLayout" class="min-h-screen bg-white">
    <AppMain>
      <RouterView />
    </AppMain>
  </div>

  <div v-else class="min-h-screen flex flex-col bg-white" @keydown.esc="closeNavigation">
    <AppHeader />

    <div class="relative flex flex-1">
      <div
        v-if="navigationOpen"
        class="fixed inset-x-0 bottom-0 top-18 z-30 bg-gray-900/40 sm:top-20 lg:hidden"
        aria-hidden="true"
        @click="closeNavigation"
      ></div>
      <aside
        id="main-navigation-panel"
        class="border-r border-gray-200 bg-gray-100 lg:static lg:block lg:w-1/8 lg:min-w-62.5 lg:max-w-[25%]"
        :class="
          navigationOpen
            ? 'fixed bottom-0 left-0 top-18 z-40 block w-72 max-w-[85%] overflow-y-auto shadow-xl sm:top-20'
            : 'hidden'
        "
      >
        <AppNavigation />
      </aside>

      <AppMain :inert="navigationOpen">
        <RouterView />
      </AppMain>
    </div>
  </div>
</template>
