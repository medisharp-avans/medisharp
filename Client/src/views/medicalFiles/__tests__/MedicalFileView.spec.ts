import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { mount, RouterLinkStub } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { Feature, features } from '@/features'
import routes from '@/router/routes'
import { useAuthStore } from '@/stores/auth'
import type { UserRole } from '@/types/authentication'
import MedicalFileView from '../MedicalFileView.vue'

vi.mock('vue-router', async (importOriginal) => ({
  ...(await importOriginal<typeof import('vue-router')>()),
  useRoute: () => ({ name: 'MedicalFile' }),
}))

function openMedicalFile(role: UserRole) {
  const auth = useAuthStore()
  auth.user = { id: 1, fullName: 'Fictieve gebruiker', email: 'fictief@example.test', role }
  return mount(MedicalFileView, {
    global: { stubs: { RouterLink: RouterLinkStub, RouterView: true } },
  })
}

const prescriptionsLink = (wrapper: ReturnType<typeof openMedicalFile>) =>
  wrapper.findAllComponents(RouterLinkStub).find((link) => link.text() === 'Voorschrijvingen')

describe('MedicalFileView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    features[Feature.Prescriptions] = true
  })

  afterEach(() => {
    delete features[Feature.Prescriptions]
  })

  it('leads to the research results with a card, the same as the other start pages', () => {
    const wrapper = openMedicalFile('Patient')

    const link = wrapper.getComponent(RouterLinkStub)
    expect(link.text()).toBe('Onderzoeksresultaten')
    expect(link.props('to')).toEqual({ name: 'PatientMedicalResults' })
    expect(wrapper.find('article').text()).toContain('Je onderzoeksuitslagen')
  })

  it('describes the results as those of the patients for a general practitioner', () => {
    const wrapper = openMedicalFile('Huisarts')

    expect(wrapper.find('article').text()).toContain('onderzoeksuitslagen van je patiënten')
  })

  // PAT-02a: voorschrijvingen horen bij het medisch dossier
  it('has the prescriptions as a page inside the medical file', () => {
    const route = routes.find((candidate) => candidate.name === 'MedicalFile')

    expect(route?.children?.map((child) => child.name)).toContain('Prescriptions')
  })

  it('links to the prescriptions for a patient', () => {
    const link = prescriptionsLink(openMedicalFile('Patient'))

    expect(link?.props('to')).toEqual({ name: 'Prescriptions' })
  })

  it('hides the prescriptions for a role that cannot open them', () => {
    expect(prescriptionsLink(openMedicalFile('Huisarts'))).toBeUndefined()
  })

  it('hides the prescriptions when the feature is off', () => {
    features[Feature.Prescriptions] = false

    expect(prescriptionsLink(openMedicalFile('Patient'))).toBeUndefined()
  })
})
