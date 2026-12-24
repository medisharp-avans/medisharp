import { mount } from '@vue/test-utils'
import { defineComponent, h, nextTick, ref } from 'vue'
import { describe, expect, it, vi } from 'vitest'
import { toast } from 'vue-sonner'
import { useToastOnChange } from '@/composables/general/useToastOnChange'

function setup(kind: 'error' | 'success', initial: string | null = null) {
  const text = ref<string | null>(initial)
  mount(
    defineComponent({
      setup() {
        useToastOnChange(text, kind, { testId: 'the-toast' })
        return () => h('div')
      },
    }),
  )
  return text
}

describe('useToastOnChange', () => {
  it('shows an error toast when the text is set', async () => {
    const text = setup('error')
    expect(toast.error).not.toHaveBeenCalled()

    text.value = 'Er ging iets mis.'
    await nextTick()

    expect(toast.error).toHaveBeenCalledWith(
      'Er ging iets mis.',
      expect.objectContaining({ testId: 'the-toast' }),
    )
  })

  it('shows a success toast for kind success', async () => {
    const text = setup('success')

    text.value = 'Opgeslagen.'
    await nextTick()

    expect(toast.success).toHaveBeenCalledWith('Opgeslagen.', expect.any(Object))
    expect(toast.error).not.toHaveBeenCalled()
  })

  it('shows a toast for a text that is already there on mount', () => {
    setup('error', 'Dit was er al.')

    expect(toast.error).toHaveBeenCalledWith('Dit was er al.', expect.any(Object))
  })

  it('shows nothing when the text is cleared', async () => {
    const text = setup('error', 'Fout.')
    vi.mocked(toast.error).mockClear()

    text.value = null
    await nextTick()

    expect(toast.error).not.toHaveBeenCalled()
  })

  it('closes the toast of the previous text when the text is cleared or replaced', async () => {
    vi.mocked(toast.error).mockReturnValueOnce('first').mockReturnValueOnce('second')
    const text = setup('error', 'Fout.')

    text.value = null
    await nextTick()
    expect(toast.dismiss).toHaveBeenCalledWith('first')

    text.value = 'Weer fout.'
    await nextTick()
    text.value = 'Nog een fout.'
    await nextTick()
    expect(toast.dismiss).toHaveBeenLastCalledWith('second')
  })

  it('shows the same text again after it was cleared in between', async () => {
    const text = setup('error', 'Fout.')

    text.value = null
    await nextTick()
    text.value = 'Fout.'
    await nextTick()

    expect(toast.error).toHaveBeenCalledTimes(2)
  })
})
