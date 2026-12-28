import { describe, it, expect, vi, beforeEach } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import { toast } from 'vue-sonner'
import { chooseOption } from '@/components/forms/__tests__/chooseOption'
import routes from '@/router/routes'
import { useAuthStore } from '@/stores/auth'
import type { PagedResult } from '@/types/pagination'
import type { UserAccount } from '@/types/user'

vi.mock('@/services/userService', () => ({
  userService: {
    getPage: vi.fn<(...args: unknown[]) => unknown>(),
    deactivate: vi.fn<(...args: unknown[]) => unknown>(),
    activate: vi.fn<(...args: unknown[]) => unknown>(),
  },
}))

import { userService } from '@/services/userService'
import UsersView from '@/views/admin/UsersView.vue'

const ADMIN_ID = 1

const user = (id: number, overrides: Partial<UserAccount> = {}): UserAccount => ({
  id,
  firstName: 'Fictieve',
  lastName: `Gebruiker ${id}`,
  email: `gebruiker${id}@example.test`,
  role: 'Ziekenhuismedewerker',
  specialism: null,
  isActive: true,
  deactivatedAt: null,
  isLockedOut: false,
  lastLoginAt: null,
  ...overrides,
})

const pageOf = (items: UserAccount[]): PagedResult<UserAccount> => ({
  items,
  page: 1,
  pageSize: 20,
  totalCount: items.length,
  totalPages: items.length > 0 ? 1 : 0,
})

const getPage = vi.mocked(userService.getPage)
const deactivate = vi.mocked(userService.deactivate)
const activate = vi.mocked(userService.activate)

/** The query of the most recent overview request. */
const lastQuery = () => getPage.mock.lastCall![0]

async function mountView() {
  const router = createRouter({ history: createMemoryHistory(), routes })
  const pinia = createPinia()
  const auth = useAuthStore(pinia)
  auth.user = {
    id: ADMIN_ID,
    fullName: 'Fictieve Beheerder',
    email: 'beheerder@example.test',
    role: 'Systeembeheerder',
  }
  await router.push('/404')
  const wrapper = mount(UsersView, { global: { plugins: [router, pinia] } })
  await flushPromises()
  return wrapper
}

describe('UsersView', () => {
  beforeEach(() => {
    getPage.mockReset().mockResolvedValue(pageOf([]))
    deactivate.mockReset()
    activate.mockReset()
  })

  it('shows active and deactivated accounts with their status', async () => {
    getPage.mockResolvedValue(
      pageOf([
        user(2),
        user(3, { isActive: false, deactivatedAt: '2026-12-01T10:00:00Z' }),
        user(4, { isLockedOut: true }),
        user(5, { role: 'Specialist', specialism: 'KNO' }),
      ]),
    )
    const wrapper = await mountView()

    expect(wrapper.get('[data-testid="user-status-2"]').text()).toBe('Actief')
    expect(wrapper.get('[data-testid="user-status-3"]').text()).toContain('Gedeactiveerd')
    expect(wrapper.get('[data-testid="user-status-3"]').text()).toContain('sinds')
    expect(wrapper.get('[data-testid="user-status-4"]').text()).toBe('Geblokkeerd')
    expect(wrapper.get('[data-testid="user-row-5"]').text()).toContain('Specialist (KNO)')
    expect(wrapper.get('[data-testid="user-toggle-2"]').text()).toBe('Deactiveren')
    expect(wrapper.get('[data-testid="user-toggle-3"]').text()).toBe('Activeren')
  })

  it('offers no delete button at all (AC-BEH-04_3)', async () => {
    getPage.mockResolvedValue(pageOf([user(2)]))
    const wrapper = await mountView()

    expect(wrapper.text().toLowerCase()).not.toContain('verwijderen')
  })

  it('does not let the administrator deactivate their own account', async () => {
    getPage.mockResolvedValue(pageOf([user(ADMIN_ID, { role: 'Systeembeheerder' }), user(2)]))
    const wrapper = await mountView()

    expect(wrapper.find(`[data-testid="user-toggle-${ADMIN_ID}"]`).exists()).toBe(false)
    expect(wrapper.find(`[data-testid="user-edit-${ADMIN_ID}"]`).exists()).toBe(true)
  })

  it('deactivates only after confirming, then reloads and says the data is kept (AC-BEH-04_1)', async () => {
    getPage.mockResolvedValue(pageOf([user(2)]))
    deactivate.mockResolvedValue(user(2, { isActive: false }))
    const wrapper = await mountView()
    const loads = getPage.mock.calls.length

    await wrapper.get('[data-testid="user-toggle-2"]').trigger('click')
    expect(deactivate).not.toHaveBeenCalled()
    expect(wrapper.get('[data-testid="users-confirm"]').text()).toContain('blijven bewaard')

    await wrapper.get('[data-testid="users-confirm-confirm"]').trigger('click')
    await flushPromises()

    expect(deactivate).toHaveBeenCalledWith(2)
    expect(getPage.mock.calls.length).toBe(loads + 1)
    expect(toast.success).toHaveBeenCalledWith(
      expect.stringContaining('alle gegevens blijven bewaard'),
      expect.objectContaining({ testId: 'users-message' }),
    )
  })

  it('cancelling the dialog changes nothing', async () => {
    getPage.mockResolvedValue(pageOf([user(2)]))
    const wrapper = await mountView()

    await wrapper.get('[data-testid="user-toggle-2"]').trigger('click')
    await wrapper.get('[data-testid="users-confirm-cancel"]').trigger('click')

    expect(deactivate).not.toHaveBeenCalled()
  })

  it('reactivates a deactivated account', async () => {
    getPage.mockResolvedValue(pageOf([user(3, { isActive: false })]))
    activate.mockResolvedValue(user(3))
    const wrapper = await mountView()

    await wrapper.get('[data-testid="user-toggle-3"]').trigger('click')
    await wrapper.get('[data-testid="users-confirm-confirm"]').trigger('click')
    await flushPromises()

    expect(activate).toHaveBeenCalledWith(3)
    expect(toast.success).toHaveBeenCalledWith(
      expect.stringContaining('weer actief'),
      expect.objectContaining({ testId: 'users-message' }),
    )
  })

  it('shows the reason when the server refuses', async () => {
    getPage.mockResolvedValue(pageOf([user(2)]))
    deactivate.mockRejectedValue(new Error('Niet toegestaan.'))
    const wrapper = await mountView()

    await wrapper.get('[data-testid="user-toggle-2"]').trigger('click')
    await wrapper.get('[data-testid="users-confirm-confirm"]').trigger('click')
    await flushPromises()

    expect(toast.error).toHaveBeenCalledWith(
      'Niet toegestaan.',
      expect.objectContaining({ testId: 'users-message' }),
    )
  })

  it('sends the role and status filters and starts at page 1', async () => {
    const wrapper = await mountView()

    await chooseOption(wrapper, '#users-role-filter', 'Huisarts')
    await chooseOption(wrapper, '#users-status-filter', 'inactive')
    await flushPromises()

    expect(lastQuery()).toMatchObject({ role: 'Huisarts', isActive: false, page: 1 })
  })

  it('sends the sort column', async () => {
    getPage.mockResolvedValue(pageOf([user(2)]))
    const wrapper = await mountView()

    await wrapper.get('[data-testid="users-sort-LastLoginAt"]').trigger('click')
    await flushPromises()

    expect(lastQuery()).toMatchObject({ sortBy: 'LastLoginAt', sortDescending: false })
  })

  it('shows an error when the list cannot be loaded', async () => {
    getPage.mockRejectedValue(new Error('down'))
    const wrapper = await mountView()

    expect(wrapper.find('[data-testid="users-error"]').exists()).toBe(true)
  })
})
