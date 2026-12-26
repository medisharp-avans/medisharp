import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import { Feature, features } from '@/features'
import routes from '@/router/routes'
import { useAuthStore } from '@/stores/auth'
import type { UserRole } from '@/types/authentication'
import MedicalFileView from '@/views/medicalFiles/MedicalFileView.vue'

const LINK = '#PrescriptionsRoute-link'

/** Zonder de guards van de app, alleen de routes. */
const createTestRouter = () => createRouter({ history: createMemoryHistory(), routes })

async function mountAs(role: UserRole) {
  const store = useAuthStore()
  store.user = { role } as typeof store.user
  const router = createTestRouter()
  await router.push('/medisch-dossier')
  return mount(MedicalFileView, { global: { plugins: [router], stubs: { RouterView: true } } })
}

// PAT-02a: voorschrijvingen horen bij het medisch dossier
describe('MedicalFileView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    features[Feature.Prescriptions] = true
  })

  afterEach(() => {
    delete features[Feature.Prescriptions]
  })

  it('has the prescriptions as a page inside the medical file', () => {
    const route = createTestRouter().resolve('/medisch-dossier/voorschrijvingen')

    expect(route.matched.map((match) => match.name)).toEqual(['MedicalFile', 'Prescriptions'])
  })

  it('links to the prescriptions for a patient', async () => {
    const wrapper = await mountAs('Patient')

    expect(wrapper.find(LINK).attributes('href')).toBe('/medisch-dossier/voorschrijvingen')
  })

  it('hides the link for a role that cannot open it', async () => {
    const wrapper = await mountAs('Huisarts')

    expect(wrapper.find(LINK).exists()).toBe(false)
  })

  it('hides the link when the feature is off', async () => {
    features[Feature.Prescriptions] = false

    const wrapper = await mountAs('Patient')

    expect(wrapper.find(LINK).exists()).toBe(false)
  })
})
