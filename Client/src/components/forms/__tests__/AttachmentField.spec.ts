import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import AttachmentField from '@/components/forms/AttachmentField.vue'

function makeFile(name: string, sizeInBytes: number, type = 'application/pdf'): File {
  const file = new File(['x'], name, { type })
  Object.defineProperty(file, 'size', {
    value: sizeInBytes,
    configurable: true,
  })
  return file
}

function setInputFiles(input: HTMLInputElement, files: File[]) {
  Object.defineProperty(input, 'files', {
    value: files,
    configurable: true,
  })
}

describe('AttachmentField', () => {
  it('merges newly selected files with existing modelValue and clears error', async () => {
    const existing = makeFile('eerste.pdf', 1024)
    const wrapper = mount(AttachmentField, {
      props: {
        modelValue: [existing],
        error: 'Oude foutmelding',
        testid: 'attachments-field',
      },
    })

    const added = makeFile('tweede.png', 2048, 'image/png')
    const input = wrapper.find<HTMLInputElement>('[data-testid="attachments-field-input"]').element
    setInputFiles(input, [added])

    await wrapper.find('[data-testid="attachments-field-input"]').trigger('change')

    expect(wrapper.emitted('update:error')?.at(-1)).toEqual([''])
    expect(wrapper.emitted('update:modelValue')?.at(-1)).toEqual([[existing, added]])
  })

  it('emits validation error when merging exceeds 5 files', async () => {
    const currentFiles = Array.from({ length: 5 }, (_, i) =>
      makeFile(`bestand-${i + 1}.pdf`, 1024),
    )
    const wrapper = mount(AttachmentField, {
      props: {
        modelValue: currentFiles,
        testid: 'attachments-field',
      },
    })

    const input = wrapper.find<HTMLInputElement>('[data-testid="attachments-field-input"]').element
    setInputFiles(input, [makeFile('zesde.pdf', 1024)])

    await wrapper.find('[data-testid="attachments-field-input"]').trigger('change')

    expect(wrapper.emitted('update:error')?.at(-1)).toEqual([
      'Kies maximaal 5 PDF-, JPG- of PNG-bestanden, maximaal 10 MB per bestand en 25 MB samen.',
    ])
    expect(wrapper.emitted('update:modelValue')).toBeUndefined()
  })

  it('validates file extension, single file size limit (10 MB), empty files, and total size limit (25 MB)', () => {
    const wrapper = mount(AttachmentField, {
      props: { modelValue: [] },
    })

    expect(wrapper.vm.validateFiles([makeFile('script.exe', 1024)])).toContain('maximaal 5 PDF-')
    expect(wrapper.vm.validateFiles([makeFile('leeg.pdf', 0)])).toContain('maximaal 5 PDF-')
    expect(wrapper.vm.validateFiles([makeFile('te-groot.pdf', 10 * 1024 * 1024 + 1)])).toContain(
      'maximaal 5 PDF-',
    )
    expect(
      wrapper.vm.validateFiles([
        makeFile('deel1.pdf', 13 * 1024 * 1024),
        makeFile('deel2.pdf', 13 * 1024 * 1024),
      ]),
    ).toContain('maximaal 5 PDF-')

    expect(
      wrapper.vm.validateFiles([
        makeFile('scan.jpg', 5 * 1024 * 1024, 'image/jpeg'),
        makeFile('foto.jpeg', 5 * 1024 * 1024, 'image/jpeg'),
      ]),
    ).toBe('')
  })

  it('removes a file by index and emits updated list', async () => {
    const f1 = makeFile('a.pdf', 100)
    const f2 = makeFile('b.pdf', 200)
    const wrapper = mount(AttachmentField, {
      props: {
        modelValue: [f1, f2],
        error: 'Fout',
        testid: 'attachments-field',
      },
    })

    await wrapper.find('[data-testid="attachments-field-remove-0"]').trigger('click')

    expect(wrapper.emitted('update:error')?.at(-1)).toEqual([''])
    expect(wrapper.emitted('update:modelValue')?.at(-1)).toEqual([[f2]])
  })

  it('resets files and error when reset() is called', () => {
    const wrapper = mount(AttachmentField, {
      props: {
        modelValue: [makeFile('a.pdf', 100)],
        error: 'Foutmelding',
      },
    })

    wrapper.vm.reset()

    expect(wrapper.emitted('update:modelValue')?.at(-1)).toEqual([[]])
    expect(wrapper.emitted('update:error')?.at(-1)).toEqual([''])
  })
})