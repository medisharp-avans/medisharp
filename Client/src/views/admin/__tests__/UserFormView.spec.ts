import { describe, it, expect, vi, beforeEach } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { AxiosError, type AxiosResponse } from 'axios'
import { createPinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import { toast } from 'vue-sonner'
import { chooseOption } from '@/components/forms/__tests__/chooseOption'
import routes from '@/router/routes'
import { useAuthStore } from '@/stores/auth'
import { ROLE_REQUIRED_MESSAGE, type UserAccount } from '@/types/user'

vi.mock('@/services/userService', () => ({
  userService: {
    get: vi.fn<(...args: unknown[]) => unknown>(),
    create: vi.fn<(...args: unknown[]) => unknown>(),
    update: vi.fn<(...args: unknown[]) => unknown>(),
  },
}))

import { userService } from '@/services/userService'
import UserFormView from '@/views/admin/UserFormView.vue'

const ADMIN_ID = 1

const account = (overrides: Partial<UserAccount> = {}): UserAccount => ({
  id: 7,
  firstName: 'Sanne',
  lastName: 'de Wit',
  email: 'sanne@example.test',
  role: 'Ziekenhuismedewerker',
  specialism: null,
  isActive: true,
  deactivatedAt: null,
  isLockedOut: false,
  lastLoginAt: null,
  ...overrides,
})

const get = vi.mocked(userService.get)
const create = vi.mocked(userService.create)
const update = vi.mocked(userService.update)

async function mountAt(path: string) {
  const router = createRouter({ history: createMemoryHistory(), routes })
  const pinia = createPinia()
  useAuthStore(pinia).user = {
    id: ADMIN_ID,
    fullName: 'Fictieve Beheerder',
    email: 'beheerder@example.test',
    role: 'Systeembeheerder',
  }
  await router.push(path)
  const wrapper = mount(UserFormView, { global: { plugins: [router, pinia] } })
  await flushPromises()
  return wrapper
}

async function fillIn(wrapper: Awaited<ReturnType<typeof mountAt>>) {
  await wrapper.get('#user-first-name').setValue('Sanne')
  await wrapper.get('#user-last-name').setValue('de Wit')
  await wrapper.get('#user-email').setValue('sanne@example.test')
}

describe('UserFormView: new account (BEH-02)', () => {
  beforeEach(() => {
    get.mockReset()
    create.mockReset()
    update.mockReset()
  })

  it('without a role says a role is required and saves nothing (AC-BEH-02_2)', async () => {
    const wrapper = await mountAt('/gebruikers/nieuw')
    await fillIn(wrapper)

    await wrapper.get('[data-testid="user-form"]').trigger('submit')
    await flushPromises()

    expect(wrapper.text()).toContain(ROLE_REQUIRED_MESSAGE)
    expect(create).not.toHaveBeenCalled()
  })

  it('does not offer the patient role', async () => {
    const wrapper = await mountAt('/gebruikers/nieuw')

    const options = wrapper
      .get('#user-role-listbox')
      .findAll('[role="option"]')
      .map((o) => o.text())
    expect(options).toContain('Ziekenhuismedewerker')
    expect(options).not.toContain('Patiënt')
  })

  it('creates the account with the role and shows the first password once (AC-BEH-02_1)', async () => {
    create.mockResolvedValue({ user: account(), temporaryPassword: 'Tijdelijk-Wachtwoord-123' })
    const wrapper = await mountAt('/gebruikers/nieuw')
    await fillIn(wrapper)
    await chooseOption(wrapper, '#user-role', 'Ziekenhuismedewerker')

    await wrapper.get('[data-testid="user-form"]').trigger('submit')
    await flushPromises()

    expect(create).toHaveBeenCalledWith({
      firstName: 'Sanne',
      lastName: 'de Wit',
      email: 'sanne@example.test',
      role: 'Ziekenhuismedewerker',
      specialism: '',
    })
    expect(wrapper.get('[data-testid="user-temporary-password"]').text()).toBe(
      'Tijdelijk-Wachtwoord-123',
    )
    expect(wrapper.get('[data-testid="user-created"]').text()).toContain('direct inloggen')
    // Never kept in browser storage (DoD 18).
    const stored = [sessionStorage, localStorage].flatMap((storage) =>
      Object.keys(storage).map((key) => storage.getItem(key) ?? ''),
    )
    expect(stored.some((value) => value.includes('Tijdelijk-Wachtwoord-123'))).toBe(false)
  })

  it('asks for the specialism of a specialist', async () => {
    const wrapper = await mountAt('/gebruikers/nieuw')
    await fillIn(wrapper)
    expect(wrapper.find('[data-testid="user-specialism"]').exists()).toBe(false)

    await chooseOption(wrapper, '#user-role', 'Specialist')
    expect(wrapper.find('[data-testid="user-specialism"]').exists()).toBe(true)

    await wrapper.get('[data-testid="user-form"]').trigger('submit')
    await flushPromises()

    expect(wrapper.text()).toContain('Kies het specialisme.')
    expect(create).not.toHaveBeenCalled()
  })

  it('shows the reason when the server refuses, and keeps the input', async () => {
    create.mockRejectedValue(
      new AxiosError('Conflict', 'ERR_BAD_REQUEST', undefined, undefined, {
        status: 409,
        data: { detail: 'Er bestaat al een account met dit e-mailadres.' },
      } as AxiosResponse),
    )
    const wrapper = await mountAt('/gebruikers/nieuw')
    await fillIn(wrapper)
    await chooseOption(wrapper, '#user-role', 'Huisarts')

    await wrapper.get('[data-testid="user-form"]').trigger('submit')
    await flushPromises()

    expect(toast.error).toHaveBeenCalledWith(
      'Er bestaat al een account met dit e-mailadres.',
      expect.objectContaining({ testId: 'user-form-message' }),
    )
    expect((wrapper.get('#user-email').element as HTMLInputElement).value).toBe(
      'sanne@example.test',
    )
  })

  it('validates the fields before sending', async () => {
    const wrapper = await mountAt('/gebruikers/nieuw')
    await wrapper.get('#user-email').setValue('geen-email')

    await wrapper.get('[data-testid="user-form"]').trigger('submit')
    await flushPromises()

    expect(wrapper.text()).toContain('Vul de voornaam in.')
    expect(wrapper.text()).toContain('Vul een geldig e-mailadres in.')
    expect(create).not.toHaveBeenCalled()
  })
})

describe('UserFormView: change an account', () => {
  beforeEach(() => {
    get.mockReset()
    create.mockReset()
    update.mockReset()
  })

  it('loads the account and saves the changes', async () => {
    get.mockResolvedValue(account())
    update.mockResolvedValue(account({ role: 'Huisarts' }))
    const wrapper = await mountAt('/gebruikers/7')

    expect(get).toHaveBeenCalledWith(7)
    expect((wrapper.get('#user-email').element as HTMLInputElement).value).toBe(
      'sanne@example.test',
    )

    await chooseOption(wrapper, '#user-role', 'Huisarts')
    await wrapper.get('[data-testid="user-form"]').trigger('submit')
    await flushPromises()

    expect(update).toHaveBeenCalledWith(7, expect.objectContaining({ role: 'Huisarts' }))
    expect(toast.success).toHaveBeenCalledWith(
      'De wijzigingen zijn opgeslagen.',
      expect.objectContaining({ testId: 'user-form-message' }),
    )
    // The form keeps the saved values.
    expect(wrapper.get('[data-testid="user-role"]').text()).toBe('Huisarts')
  })

  it('locks the role of a patient account', async () => {
    get.mockResolvedValue(account({ role: 'Patient' }))
    const wrapper = await mountAt('/gebruikers/7')

    const role = wrapper.get('[data-testid="user-role"]')
    expect((role.element as HTMLButtonElement).disabled).toBe(true)
    expect(wrapper.text()).toContain('patiëntdossier')
  })

  it('locks the own role of the administrator', async () => {
    get.mockResolvedValue(account({ id: ADMIN_ID, role: 'Systeembeheerder' }))
    const wrapper = await mountAt(`/gebruikers/${ADMIN_ID}`)

    expect((wrapper.get('[data-testid="user-role"]').element as HTMLButtonElement).disabled).toBe(
      true,
    )
  })

  it('shows that a deactivated account cannot log in', async () => {
    get.mockResolvedValue(account({ isActive: false }))
    const wrapper = await mountAt('/gebruikers/7')

    expect(wrapper.get('[data-testid="user-form"]').text()).toContain('Gedeactiveerd')
  })

  it('shows an error when the account cannot be loaded', async () => {
    get.mockRejectedValue(new Error('Deze gebruiker bestaat niet.'))
    const wrapper = await mountAt('/gebruikers/7')

    expect(wrapper.find('[data-testid="user-form"]').exists()).toBe(false)
    expect(wrapper.get('[data-testid="user-form-message"]').text()).toContain('kon niet')
  })
})
