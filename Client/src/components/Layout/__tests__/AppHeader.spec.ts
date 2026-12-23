import { describe, it, expect, beforeEach } from 'vitest'
import { mount, RouterLinkStub } from '@vue/test-utils'
import { createRouter, createMemoryHistory } from 'vue-router'
import { createPinia, setActivePinia } from 'pinia'
import AppHeader from '@/components/Layout/AppHeader.vue'
import { useMobileNavigationStore } from '@/stores/mobileNavigation'
import { usePageShortcuts } from '@/composables/general/usePageShortcuts'
import { defineComponent, h } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'

const createTestRouter = () =>
  createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/', name: 'Home', component: { template: '<div />' } },
      { path: '/profile', name: 'Profile', component: { template: '<div />' } },
      { path: '/login', name: 'Login', component: { template: '<div />' } },
      { path: '/:pathMatch(.*)*', component: { template: '<div />' } },
    ],
  })

const mountHeader = (router = createTestRouter()) =>
  mount(AppHeader, {
    global: {
      plugins: [router],
      stubs: { RouterLink: RouterLinkStub },
    },
  })

describe('AppHeader', () => {
  beforeEach(() => {
    // The profile menu in the header reads the logged-in user from the auth store.
    setActivePinia(createPinia())
  })

  it('has no h1, so each page can use its own main heading', () => {
    expect(mountHeader().find('h1').exists()).toBe(false)
  })

  it('opens and closes the menu and tells screen readers whether it is open', async () => {
    const wrapper = mountHeader()
    const button = wrapper.find('#menu-button')

    expect(button.attributes('aria-expanded')).toBe('false')
    expect(button.attributes('aria-label')).toBe('Menu openen')

    await button.trigger('click')
    expect(useMobileNavigationStore().isOpen).toBe(true)
    expect(button.attributes('aria-expanded')).toBe('true')
    expect(button.attributes('aria-label')).toBe('Menu sluiten')

    await button.trigger('click')
    expect(useMobileNavigationStore().isOpen).toBe(false)
  })

  it('shows the shortcuts help icon only on a page that has shortcuts', async () => {
    const header = mountHeader()
    expect(header.find('#shortcuts-button').exists()).toBe(false)

    const page = mount(
      defineComponent({
        setup() {
          usePageShortcuts([{ key: 'k', description: 'Zoeken', run: () => {} }])
          return () => h('div')
        },
      }),
    )
    await header.vm.$nextTick()

    expect(header.find('#shortcuts-button').exists()).toBe(true)
    expect(header.find('#shortcuts-tooltip').text()).toContain('Zoeken')
    expect(header.find('#shortcuts-tooltip').text()).toContain('Ctrl + K')

    page.unmount()
    await header.vm.$nextTick()
    expect(header.find('#shortcuts-button').exists()).toBe(false)
  })

  it('opens and closes the shortcuts tooltip with a tap, so it also works on a touch screen', async () => {
    const page = mount(
      defineComponent({
        setup() {
          usePageShortcuts([{ key: 'k', description: 'Zoeken', run: () => {} }])
          return () => h('div')
        },
      }),
    )
    const header = mountHeader()
    const button = header.find('#shortcuts-button')
    const tooltip = () => header.find('#shortcuts-tooltip')

    expect(button.attributes('aria-expanded')).toBe('false')
    expect(tooltip().classes()).not.toContain('opacity-100')

    await button.trigger('click')
    expect(button.attributes('aria-expanded')).toBe('true')
    expect(tooltip().classes()).toContain('opacity-100')

    await button.trigger('click')
    expect(button.attributes('aria-expanded')).toBe('false')
    expect(tooltip().classes()).not.toContain('opacity-100')

    page.unmount()
  })
})
