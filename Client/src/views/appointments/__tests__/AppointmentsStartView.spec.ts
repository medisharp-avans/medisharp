import { expect, it } from 'vitest'
import { flushPromises, mount, RouterLinkStub } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { createRouter, createWebHistory, RouterView } from 'vue-router'
import { Feature, features } from '@/features'
import routes from '@/router/routes'
import { useAuthStore } from '@/stores/auth'
import type { UserRole } from '@/types/authentication'
import AppointmentsStartView from '../AppointmentsStartView.vue'
import { toast } from 'vue-sonner'

it.each([
  ['Specialist', ['Open afspraken', 'Nieuwe vervolgafspraak'], false],
  ['Patient', [], true],
  ['Ziekenhuismedewerker', [], true],
] as const)('toont %s de juiste startpagina', (role: UserRole, links, listShown) => {
  features[Feature.AppointmentPlanning] = true
  const pinia = createPinia()
  useAuthStore(pinia).user = { id: 1, fullName: 'Fictief', email: 'f@example.test', role }
  const wrapper = mount(AppointmentsStartView, {
    global: {
      plugins: [pinia],
      stubs: {
        RouterView: { template: '<div><slot :Component="null" /></div>' },
        RouterLink: RouterLinkStub,
        AppointmentsView: { template: '<p data-testid="list" />' },
      },
    },
  })

  expect(wrapper.findAllComponents(RouterLinkStub).map((link) => link.text())).toEqual(links)
  expect(wrapper.find('[data-testid="list"]').exists()).toBe(listShown)
})

it('toont eenmalig de melding van een nieuw aangemaakte afspraak', async () => {
  // Web history, because memory history has no history state.
  const router = createRouter({ history: createWebHistory(), routes })
  await router.push({ name: 'Appointments', state: { appointmentCreated: 'Afspraak ingepland.' } })
  const pinia = createPinia()
  useAuthStore(pinia).user = {
    id: 1,
    fullName: 'Fictief',
    email: 'f@example.test',
    role: 'Specialist',
  }
  // Mounted through the RouterView, like in the app, so the view renders only once.
  mount(RouterView, { global: { plugins: [router, pinia] } })
  await flushPromises()

  expect(toast.success).toHaveBeenCalledTimes(1)
  expect(toast.success).toHaveBeenCalledWith(
    'Afspraak ingepland.',
    expect.objectContaining({ testId: 'message' }),
  )
  expect(window.history.state.appointmentCreated).toBeUndefined()
})
