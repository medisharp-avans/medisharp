import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mount, RouterLinkStub } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { ref } from 'vue'
import routes from '@/router/routes'
import { useAuthStore } from '@/stores/auth'
import type { UserRole } from '@/types/authentication'
import ResearchResultStartView from '../ResearchResultStartView.vue'

const savedMessage = ref<string | null>(null)
const toastSpy = vi.fn<(message: unknown, tone: string, options: unknown) => void>()

vi.mock('@/composables/general/useHistoryNotice', () => ({
  useHistoryNotice: () => savedMessage,
}))

vi.mock('@/composables/general/useToastOnChange', () => ({
  useToastOnChange: (source: () => unknown, tone: string, options: unknown) => {
    toastSpy(source(), tone, options)
  },
}))

function openResearchResultsStart(
  role?: UserRole,
  options?: { hasChildComponent?: boolean },
) {
  const auth = useAuthStore()
  auth.user = role
    ? { id: 1, fullName: 'Fictieve specialist', email: 'specialist@example.test', role }
    : null

  const childComponent = options?.hasChildComponent
    ? { template: '<div data-testid="child-route-view">Kindroute actief</div>' }
    : null

  return mount(ResearchResultStartView, {
    global: {
      stubs: {
        RouterLink: RouterLinkStub,
        RouterView: {
          template: '<div><slot :Component="childComp" /></div>',
          data() {
            return { childComp: childComponent }
          },
        },
      },
    },
  })
}

describe('ResearchResultStartView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    savedMessage.value = null
    toastSpy.mockClear()
  })

  it('shows the specialist cards when there is no active child route', () => {
    const wrapper = openResearchResultsStart('Specialist')

    expect(wrapper.find('h1').text()).toBe('Onderzoeksresultaten')

    const links = wrapper.findAllComponents(RouterLinkStub)
    expect(links).toHaveLength(2)

    const [firstLink, secondLink] = links
    expect(firstLink).toBeDefined()
    expect(secondLink).toBeDefined()

    expect(firstLink!.text()).toContain('Aangemaakte onderzoeksresultaten')
    expect(firstLink!.props('to')).toEqual({ name: 'SpecialistResearchResults' })

    expect(secondLink!.text()).toContain('Nieuw onderzoeksresultaat')
    expect(secondLink!.props('to')).toEqual({ name: 'NewResearchResult' })
  })

  it('hides the start cards when the user is not a specialist', () => {
    const wrapper = openResearchResultsStart('Patient')

    expect(wrapper.find('section').exists()).toBe(false)
    expect(wrapper.findAllComponents(RouterLinkStub)).toHaveLength(0)
  })

  it('renders the active child component instead of the start cards', () => {
    const wrapper = openResearchResultsStart('Specialist', { hasChildComponent: true })

    expect(wrapper.find('[data-testid="child-route-view"]').exists()).toBe(true)
    expect(wrapper.find('section').exists()).toBe(false)
  })

  it('registers specialist child routes under ResearchResults', () => {
    const route = routes.find((candidate) => candidate.name === 'ResearchResults')
    const childNames = route?.children?.map((child) => child.name) ?? []

    expect(childNames).toContain('SpecialistResearchResults')
    expect(childNames).toContain('NewResearchResult')
  })

  it('wires the history notice message into useToastOnChange', () => {
    savedMessage.value = 'Onderzoeksresultaat (#12) is bijgewerkt als Concept.'

    openResearchResultsStart('Specialist')

    expect(toastSpy).toHaveBeenCalledWith(
      'Onderzoeksresultaat (#12) is bijgewerkt als Concept.',
      'success',
      { testId: 'message' },
    )
  })
})