import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import ServerErrorView from '../500View.vue'
import { isServerReachable } from '@/services/serverStatus'

vi.mock('@/services/serverStatus', () => ({ isServerReachable: vi.fn<() => Promise<boolean>>() }))

const Stub = { template: '<div />' }

async function mountAt(path: string) {
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/', name: 'Home', component: Stub },
      { path: '/declaraties', name: 'Claims', component: Stub },
      { path: '/500', name: '500', component: ServerErrorView },
    ],
  })
  await router.push(path)
  await router.isReady()
  const wrapper = mount(ServerErrorView, { global: { plugins: [router] } })
  await flushPromises()
  return { router, wrapper }
}

describe('500View', () => {
  beforeEach(() => {
    vi.useFakeTimers()
    vi.mocked(isServerReachable).mockReset()
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('returns to the page the user came from as soon as the server answers', async () => {
    vi.mocked(isServerReachable).mockResolvedValue(true)

    const { router } = await mountAt('/500?redirect=/declaraties')

    expect(router.currentRoute.value.fullPath).toBe('/declaraties')
  })

  it('falls back to home when the redirect is missing or not an internal path', async () => {
    vi.mocked(isServerReachable).mockResolvedValue(true)

    const { router } = await mountAt('/500?redirect=//evil.example')

    expect(router.currentRoute.value.fullPath).toBe('/')
  })

  it('stays on the error page and keeps trying while the server is down', async () => {
    vi.mocked(isServerReachable).mockResolvedValue(false)

    const { router, wrapper } = await mountAt('/500?redirect=/declaraties')

    expect(router.currentRoute.value.name).toBe('500')
    expect(wrapper.get('[data-testid="server-status"]').text()).toContain('nog niet bereikbaar')

    vi.mocked(isServerReachable).mockResolvedValue(true)
    await vi.advanceTimersByTimeAsync(5000)
    await flushPromises()

    expect(router.currentRoute.value.fullPath).toBe('/declaraties')
  })

  it('retries immediately when the button is pressed', async () => {
    vi.mocked(isServerReachable).mockResolvedValue(false)
    const { router, wrapper } = await mountAt('/500')

    vi.mocked(isServerReachable).mockResolvedValue(true)
    await wrapper.get('[data-testid="return-to-home"]').trigger('click')
    await flushPromises()

    expect(router.currentRoute.value.fullPath).toBe('/')
  })
})
