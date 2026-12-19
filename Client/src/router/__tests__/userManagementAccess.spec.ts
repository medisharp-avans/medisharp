import { beforeAll, beforeEach, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { useAuthStore } from '@/stores/auth'
import type { UserRole } from '@/types/authentication'
import router from '..'

function logInAs(role: UserRole) {
  const auth = useAuthStore()
  auth.user = { id: 1, fullName: 'Fictieve gebruiker', email: 'fictief@example.test', role }
  auth.token = 'test-token'
  auth.expiresAt = new Date(Date.now() + 120_000).toISOString()
  return auth
}

// The route loads the page lazily. The first, uncached transform of the page can take longer than one
// test is allowed, so it is loaded once up front and the test itself only measures the navigation.
beforeAll(async () => {
  await import('@/views/admin/UsersView.vue')
}, 60_000)

beforeEach(async () => {
  sessionStorage.clear()
  setActivePinia(createPinia())
  await router.push('/400')
})

it.each([
  ['Systeembeheerder', 'Users'],
  ['Huisarts', '403'],
  ['Specialist', '403'],
  ['Patient', '403'],
  ['Ziekenhuismedewerker', '403'],
  ['Administratiemedewerker', '403'],
] as const)('opens user management for %s: %s (AC-BEH-04_4)', async (role, expected) => {
  const auth = logInAs(role)
  vi.spyOn(auth, 'checkAccountAccess').mockResolvedValue(true)

  await router.push('/gebruikers')

  expect(router.currentRoute.value.name).toBe(expected)
})

it('sends a user whose account was just deactivated to the login page (AC-BEH-04_1)', async () => {
  const auth = logInAs('Systeembeheerder')
  // The server refuses the JWT, the refresh fails as well and the store clears the session.
  vi.spyOn(auth, 'checkAccountAccess').mockImplementation(async () => {
    auth.token = null
    auth.expiresAt = null
    auth.user = null
    return true
  })

  await router.push('/gebruikers')

  expect(router.currentRoute.value.name).toBe('Login')
})
