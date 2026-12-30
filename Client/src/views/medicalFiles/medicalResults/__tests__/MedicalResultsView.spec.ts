import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, RouterLinkStub } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { dossierService } from '@/services/dossierService'
import { useAuthStore } from '@/stores/auth'
import type { UserRole } from '@/types/authentication'
import type { PagedResult } from '@/types/pagination'
import type { ResearchResultItem } from '@/types/patient'
import MedicalResultsView from '../MedicalResultsView.vue'

const pushMock = vi.fn<() => Promise<undefined>>().mockResolvedValue(undefined)

vi.mock('vue-router', async (importOriginal) => ({
  ...(await importOriginal<typeof import('vue-router')>()),
  useRouter: () => ({ push: pushMock }),
}))

vi.mock('@/services/dossierService', () => ({
  dossierService: {
    getResearchResults: vi.fn<() => Promise<PagedResult<ResearchResultItem>>>(),
    deleteResearchResult: vi.fn<(id: number) => Promise<void>>(),
    downloadAttachment: vi.fn<(id: string) => Promise<Blob>>(),
  },
}))

vi.mock('@/composables/general/useToastOnChange', () => ({
  useToastOnChange: () => {},
}))

const sampleItems: ResearchResultItem[] = [
  {
    id: 10,
    status: 'Concept',
    type: 'Bloedonderzoek',
    value: 'Hb: 8.9 mmol/L',
    note: 'Conceptuitslag',
    releasedAt: '',
    enteredByName: 'Dr. Janssen',
    patient: { id: 1, name: 'Jan Jansen', bsn: '123456782', email: 'jan@example.test' },
    attachments: [],
  },
  {
    id: 11,
    status: 'Definitief',
    type: 'ECG',
    value: 'Sinusritme',
    note: 'Definitieve uitslag',
    releasedAt: '2026-12-20T09:00:00Z',
    enteredByName: 'Dr. Janssen',
    patient: { id: 1, name: 'Jan Jansen', bsn: '123456782', email: 'jan@example.test' },
    attachments: [],
  },
]

function makePagedResult(items: ResearchResultItem[]): PagedResult<ResearchResultItem> {
  return {
    items,
    page: 1,
    pageSize: 10,
    totalCount: items.length,
    totalPages: items.length > 0 ? 1 : 0,
  }
}

function mountResultsView(role: UserRole = 'Specialist') {
  const auth = useAuthStore()
  auth.user = {
    id: 5,
    fullName: 'Dr. Janssen',
    email: 'specialist@example.test',
    role,
  }

  return mount(MedicalResultsView, {
    global: {
      stubs: {
        BackLink: RouterLinkStub,
        BaseButton: {
          props: ['disabled', 'type'],
          template:
            '<button :type="type || \'button\'" :disabled="disabled" @click="$emit(\'click\', $event)"><slot /></button>',
        },
        ConfirmDialog: {
          props: ['open', 'title', 'loading'],
          emits: ['confirm', 'cancel'],
          template: `
            <div v-if="open" data-testid="confirm-dialog-stub">
              <slot />
              <button type="button" data-testid="confirm-delete-btn" @click="$emit('confirm')">Bevestig</button>
              <button type="button" data-testid="cancel-delete-btn" @click="$emit('cancel')">Annuleer</button>
            </div>
          `,
        },
        ExpandableCard: {
          props: ['itemKey', 'expanded'],
          emits: ['toggle'],
          template: `
            <div>
              <slot name="summary" />
              <slot name="badge" />
              <slot name="details" />
            </div>
          `,
        },
        PaginationControls: true,
        ResetFiltersButton: true,
        SearchField: true,
        SelectField: true,
        StatusBadge: { template: '<span><slot /></span>' },
        TrashIcon: true,
        PencilIcon: true,
      },
    },
  })
}

describe('MedicalResultsView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    pushMock.mockClear()
    vi.mocked(dossierService.getResearchResults).mockReset()
    vi.mocked(dossierService.deleteResearchResult).mockReset()
  })

  it('renders research results and shows edit/delete actions only for drafts of a specialist', async () => {
    vi.mocked(dossierService.getResearchResults).mockResolvedValue(makePagedResult(sampleItems))

    const wrapper = mountResultsView('Specialist')
    await flushPromises()

    expect(dossierService.getResearchResults).toHaveBeenCalledTimes(1)
    expect(wrapper.find('[data-testid="results-count"]').text()).toContain('2 uitslagen')

    expect(wrapper.find('[data-testid="edit-research-result-10"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="delete-research-result-10"]').exists()).toBe(true)

    expect(wrapper.find('[data-testid="edit-research-result-11"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="delete-research-result-11"]').exists()).toBe(false)
  })

  it('navigates to EditResearchResult with id param when clicking edit on a draft', async () => {
    vi.mocked(dossierService.getResearchResults).mockResolvedValue(makePagedResult(sampleItems))

    const wrapper = mountResultsView('Specialist')
    await flushPromises()

    await wrapper.find('[data-testid="edit-research-result-10"]').trigger('click')

    expect(pushMock).toHaveBeenCalledWith({
      name: 'EditResearchResult',
      params: { id: 10 },
    })
  })

  it('opens confirmation dialog and deletes a draft research result, then reloads list', async () => {
    const remainingItem = sampleItems[1]
    expect(remainingItem).toBeDefined()

    vi.mocked(dossierService.getResearchResults)
      .mockResolvedValueOnce(makePagedResult(sampleItems))
      .mockResolvedValueOnce(makePagedResult([remainingItem!]))
    vi.mocked(dossierService.deleteResearchResult).mockResolvedValue(undefined)

    const wrapper = mountResultsView('Specialist')
    await flushPromises()

    await wrapper.find('[data-testid="delete-research-result-10"]').trigger('click')
    expect(wrapper.find('[data-testid="confirm-dialog-stub"]').exists()).toBe(true)

    await wrapper.find('[data-testid="confirm-delete-btn"]').trigger('click')
    await flushPromises()

    expect(dossierService.deleteResearchResult).toHaveBeenCalledWith(10)
    expect(dossierService.getResearchResults).toHaveBeenCalledTimes(2)
    expect(wrapper.find('[data-testid="confirm-dialog-stub"]').exists()).toBe(false)
  })

  it('shows empty state when no results are returned', async () => {
    vi.mocked(dossierService.getResearchResults).mockResolvedValue(makePagedResult([]))

    const wrapper = mountResultsView('Specialist')
    await flushPromises()

    expect(wrapper.find('[data-testid="empty-results-state"]').text()).toContain(
      'Je hebt nog geen onderzoeksresultaten aangemaakt.',
    )
  })
})
