import { AxiosError } from 'axios'
import { describe, expect, it, vi } from 'vitest'
import { toast } from 'vue-sonner'
import { dismissNotification, notifyError, notifyFail, notifySuccess } from '@/utils/notify'

describe('notify', () => {
  it('shows a success toast and passes the options on', () => {
    notifySuccess('Opgeslagen.', { testId: 'saved' })

    expect(toast.success).toHaveBeenCalledWith(
      'Opgeslagen.',
      expect.objectContaining({ testId: 'saved', duration: expect.any(Number) }),
    )
  })

  it('shows an error toast that stays longer than a success toast', () => {
    notifySuccess('Gelukt.')
    notifyError('Mislukt.')

    const success = vi.mocked(toast.success).mock.calls[0]?.[1]?.duration ?? 0
    const error = vi.mocked(toast.error).mock.calls[0]?.[1]?.duration ?? 0
    expect(error).toBeGreaterThan(success)
  })

  it('lets the options override the duration', () => {
    notifyError('Mislukt.', { duration: Infinity })

    expect(toast.error).toHaveBeenCalledWith(
      'Mislukt.',
      expect.objectContaining({ duration: Infinity }),
    )
  })

  it('uses the text of the server for a failed request', () => {
    const error = new AxiosError('Request failed', 'ERR_BAD_REQUEST', undefined, undefined, {
      status: 409,
      data: 'Dit tijdstip is niet meer vrij.',
    } as never)

    notifyFail(error, 'Opslaan mislukt.', { testId: 'failed' })

    expect(toast.error).toHaveBeenCalledWith(
      'Dit tijdstip is niet meer vrij.',
      expect.objectContaining({ testId: 'failed' }),
    )
  })

  it('falls back to the given text when the server gave none', () => {
    notifyFail(new Error('boom'), 'Opslaan mislukt.')

    expect(toast.error).toHaveBeenCalledWith('Opslaan mislukt.', expect.any(Object))
  })

  it('dismisses toasts', () => {
    dismissNotification('abc')

    expect(toast.dismiss).toHaveBeenCalledWith('abc')
  })
})
