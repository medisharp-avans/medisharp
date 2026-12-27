import { beforeAll, expect, it, vi } from 'vitest'
import { mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { createMemoryHistory, createRouter, createWebHistory } from 'vue-router'
import App from '@/App.vue'
import routes from '@/router/routes'
import { useAuthStore } from '@/stores/auth'
import type { UserRole } from '@/types/authentication'
import { toast } from 'vue-sonner'

// jsdom has no matchMedia; App.vue uses it to close the mobile menu on a large screen.
beforeAll(() => {
  window.matchMedia = (query: string) =>
    ({
      matches: false,
      media: query,
      addEventListener: () => {},
      removeEventListener: () => {},
    }) as unknown as MediaQueryList
})

it.each([
  ['Huisarts', true, ['Nieuwe verwijzing', 'Open verwijzingen']],
  ['Ziekenhuismedewerker', true, ['Open verwijzingen']],
  ['Patient', false, []],
  [undefined, false, []],
] as const)(
  'toont verwijsacties die bij de sessie passen',
  async (role: UserRole | undefined, visible, action) => {
    sessionStorage.clear()
    const router = createRouter({ history: createMemoryHistory(), routes })
    const pinia = createPinia()
    const auth = useAuthStore(pinia)
    if (role) {
      auth.user = { id: 1, fullName: 'Fictieve gebruiker', email: 'fictief@example.test', role }
      auth.token = 'test-token'
      auth.expiresAt = new Date(Date.now() + 120_000).toISOString()
    }
    await router.push('/verwijsbrieven')
    const wrapper = mount(App, { global: { plugins: [router, pinia] } })
    try {
      expect(wrapper.find('#ReferralsRoute-link').exists()).toBe(visible)
      const links = wrapper
        .get('main')
        .findAll('a')
        .map((link) => link.text())
      expect(links).toEqual(action)
    } finally {
      wrapper.unmount()
    }
  },
)

it.each([
  ['planned', 'de afspraak is automatisch ingepland'],
  ['open', 'nog geen vrij tijdslot'],
])('toont eenmalig de bevestiging na opslaan (%s)', async (referralSaved, text) => {
  sessionStorage.clear()
  // Web history, because memory history has no history state.
  const router = createRouter({ history: createWebHistory(), routes })
  const pinia = createPinia()
  const auth = useAuthStore(pinia)
  auth.user = { id: 1, fullName: 'Fictieve gebruiker', email: 'f@example.test', role: 'Huisarts' }
  auth.token = 'test-token'
  auth.expiresAt = new Date(Date.now() + 120_000).toISOString()
  await router.push({ name: 'Referrals', state: { referralSaved } })
  const wrapper = mount(App, { global: { plugins: [router, pinia] } })
  try {
    expect(toast.success).toHaveBeenCalledTimes(1)
    expect(JSON.stringify(vi.mocked(toast.success).mock.calls[0])).toContain(text)
    expect(window.history.state.referralSaved).toBeUndefined()
  } finally {
    wrapper.unmount()
  }
})
