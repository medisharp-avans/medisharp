import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, RouterLinkStub } from '@vue/test-utils'
import { defineComponent, ref } from 'vue'
import { dossierService } from '@/services/dossierService'
import type { ResearchResultItem, UpdateResearchResultPayload } from '@/types/patient'
import EditResearchResultsView from '../EditResearchResultsView.vue'

const routeParams = ref<Record<string, string | string[]>>({ id: '42' })
const pushMock = vi.fn<() => Promise<undefined>>().mockResolvedValue(undefined)
const notifyErrorMock = vi.fn<(message: string, target?: unknown) => void>()
const notifyFailMock = vi.fn<(err: unknown, fallback: string, target?: unknown) => void>()
const dismissNotificationMock = vi.fn<() => void>()

vi.mock('vue-router', async (importOriginal) => ({
  ...(await importOriginal<typeof import('vue-router')>()),
  useRoute: () => ({ params: routeParams.value }),
  useRouter: () => ({ push: pushMock }),
}))

vi.mock('@/services/dossierService', () => ({
  dossierService: {
    getResearchResultById: vi.fn<(id: number) => Promise<ResearchResultItem>>(),
    updateResearchResult: vi.fn<
      (id: number, payload: UpdateResearchResultPayload) => Promise<ResearchResultItem>
    >(),
  },
}))

vi.mock('@/utils/notify', () => ({
  dismissNotification: () => dismissNotificationMock(),
  notifyError: (...args: Parameters<typeof notifyErrorMock>) => notifyErrorMock(...args),
  notifyFail: (...args: Parameters<typeof notifyFailMock>) => notifyFailMock(...args),
}))

function makeMockFile(name: string, size = 1024): File {
  return { name, size, type: 'application/pdf' } as File
}

const AttachmentFieldStub = defineComponent({
  name: 'AttachmentField',
  props: {
    modelValue: { type: Array as () => File[], default: () => [] },
    error: { type: String, default: '' },
  },
  emits: ['update:modelValue', 'update:error'],
  methods: {
    validateFiles() {
      return ''
    },
    reset() {
      this.$emit('update:modelValue', [])
      this.$emit('update:error', '')
    },
    addFiveFiles() {
      this.$emit('update:modelValue', [
        makeMockFile('a.pdf'),
        makeMockFile('b.pdf'),
        makeMockFile('c.pdf'),
        makeMockFile('d.pdf'),
        makeMockFile('e.pdf'),
      ])
    },
  },
  template: `
    <div>
      <button
        type="button"
        data-testid="mock-add-five-files"
        @click="addFiveFiles"
      >
        Kies 5 bestanden
      </button>
      <p v-if="error" data-testid="mock-attachment-error">{{ error }}</p>
    </div>
  `,
})

function makeSampleItem(overrides: Partial<ResearchResultItem> = {}): ResearchResultItem {
  return {
    id: 42,
    status: 'Concept',
    type: 'Bloedonderzoek',
    value: 'HbA1c: 40 mmol/mol',
    note: 'Nuchter afgenomen',
    releasedAt: '',
    enteredByName: 'Dr. Janssen',
    patient: { id: 7, name: 'Sanne de Vries' },
    attachments: [
      {
        id: 'att-1',
        fileName: 'uitslag.pdf',
        contentType: 'application/pdf',
        sizeInBytes: 2048,
        uploadedAt: '2026-12-20T10:00:00Z',
      },
    ],
    ...overrides,
  }
}

function mountEditView() {
  return mount(EditResearchResultsView, {
    global: {
      stubs: {
        BackLink: RouterLinkStub,
        BaseButton: {
          props: ['type', 'loading', 'loadingLabel'],
          template:
            '<button :type="type || \'button\'" :disabled="loading"><slot /></button>',
        },
        SelectField: {
          props: ['id', 'modelValue', 'error'],
          emits: ['update:modelValue'],
          template: `
            <div>
              <select
                :id="id"
                :aria-invalid="Boolean(error)"
                :value="modelValue"
                @change="$emit('update:modelValue', $event.target.value)"
              >
                <option value="Concept">Concept</option>
                <option value="Definitief">Definitief</option>
              </select>
              <span v-if="error">{{ error }}</span>
            </div>
          `,
        },
        TextAreaField: {
          props: ['id', 'modelValue', 'error'],
          emits: ['update:modelValue'],
          template: `
            <div>
              <textarea
                :id="id"
                :aria-invalid="Boolean(error)"
                :value="modelValue"
                @input="$emit('update:modelValue', $event.target.value)"
              />
              <span v-if="error">{{ error }}</span>
            </div>
          `,
        },
        AttachmentField: AttachmentFieldStub,
      },
    },
  })
}

describe('EditResearchResultsView', () => {
  beforeEach(() => {
    routeParams.value = { id: '42' }
    pushMock.mockClear()
    notifyErrorMock.mockClear()
    notifyFailMock.mockClear()
    dismissNotificationMock.mockClear()
    vi.mocked(dossierService.getResearchResultById).mockReset()
    vi.mocked(dossierService.updateResearchResult).mockReset()
  })

  it('shows an error when the route id is invalid', async () => {
    routeParams.value = { id: 'ongeldig' }

    const wrapper = mountEditView()
    await flushPromises()

    expect(wrapper.find('[data-testid="research-result-edit-load-error"]').text()).toContain(
      'Ongeldig onderzoeksresultaat-ID.',
    )
    expect(dossierService.getResearchResultById).not.toHaveBeenCalled()
  })

  it('loads and populates the research result fields and existing attachments', async () => {
    vi.mocked(dossierService.getResearchResultById).mockResolvedValue(makeSampleItem())

    const wrapper = mountEditView()
    await flushPromises()

    expect(dossierService.getResearchResultById).toHaveBeenCalledWith(42)
    expect(wrapper.find('[data-testid="edit-research-result-patient"]').text()).toContain(
      'Sanne de Vries',
    )
    expect(wrapper.find<HTMLTextAreaElement>('#edit-type').element.value).toBe('Bloedonderzoek')
    expect(wrapper.find('[data-testid="existing-attachment-att-1"]').text()).toContain('uitslag.pdf')
  })

  it('blocks saving when existing plus new attachments exceed 5', async () => {
    vi.mocked(dossierService.getResearchResultById).mockResolvedValue(makeSampleItem())

    const wrapper = mountEditView()
    await flushPromises()

    await wrapper.find('[data-testid="mock-add-five-files"]').trigger('click')
    await wrapper.find('[data-testid="edit-research-result-form"]').trigger('submit')
    await flushPromises()

    expect(dossierService.updateResearchResult).not.toHaveBeenCalled()
    expect(wrapper.text()).toContain('Een onderzoeksresultaat mag maximaal 5 bijlagen bevatten.')
  })

  it('sends removedAttachmentIds and updates the research result on valid submit', async () => {
    const sample = makeSampleItem()
    vi.mocked(dossierService.getResearchResultById).mockResolvedValue(sample)
    vi.mocked(dossierService.updateResearchResult).mockResolvedValue({
      ...sample,
      type: 'ECG',
      status: 'Definitief',
    })

    const wrapper = mountEditView()
    await flushPromises()

    await wrapper.find('[data-testid="toggle-remove-attachment-att-1"]').trigger('click')
    await wrapper.find('#edit-type').setValue('ECG')
    await wrapper.find('#edit-status').setValue('Definitief')
    await wrapper.find('[data-testid="edit-research-result-form"]').trigger('submit')
    await flushPromises()

    expect(dossierService.updateResearchResult).toHaveBeenCalledWith(42, {
      status: 'Definitief',
      type: 'ECG',
      value: 'HbA1c: 40 mmol/mol',
      note: 'Nuchter afgenomen',
      removeAttachmentIds: ['att-1'],
      attachments: [],
    })
    expect(pushMock).toHaveBeenCalledWith({
      name: 'ResearchResults',
      state: {
        researchResultSaved: 'Onderzoeksresultaat "ECG" (#42) is bijgewerkt als Definitief.',
      },
    })
  })
})