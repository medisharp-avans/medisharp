import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mount, RouterLinkStub } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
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

describe('MedicalFileView', () => {
  beforeEach(() => setActivePinia(createPinia()))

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
})
