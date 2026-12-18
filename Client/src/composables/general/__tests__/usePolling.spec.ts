import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest'
import { mount } from '@vue/test-utils'
import { defineComponent } from 'vue'
import { usePolling } from '@/composables/general/usePolling'

const INTERVAL_MS = 1000

function mountWithPolling(callback: () => unknown) {
  return mount(
    defineComponent({
      setup() {
        usePolling(callback, INTERVAL_MS)
        return () => null
      },
    }),
  )
}

function setVisibility(state: DocumentVisibilityState) {
  Object.defineProperty(document, 'visibilityState', { configurable: true, value: state })
  document.dispatchEvent(new Event('visibilitychange'))
}

describe('usePolling', () => {
  beforeEach(() => {
    vi.useFakeTimers()
    setVisibility('visible')
  })

  afterEach(() => {
    vi.useRealTimers()
    setVisibility('visible')
  })

  it('calls the callback every interval while mounted', () => {
    const callback = vi.fn<() => void>()
    mountWithPolling(callback)

    vi.advanceTimersByTime(INTERVAL_MS * 3)

    expect(callback).toHaveBeenCalledTimes(3)
  })

  it('stops after the component is unmounted', () => {
    const callback = vi.fn<() => void>()
    const wrapper = mountWithPolling(callback)

    wrapper.unmount()
    vi.advanceTimersByTime(INTERVAL_MS * 3)

    expect(callback).not.toHaveBeenCalled()
  })

  it('pauses while the tab is hidden and refreshes at once when it is shown again', () => {
    const callback = vi.fn<() => void>()
    mountWithPolling(callback)

    setVisibility('hidden')
    vi.advanceTimersByTime(INTERVAL_MS * 3)
    expect(callback).not.toHaveBeenCalled()

    setVisibility('visible')
    expect(callback).toHaveBeenCalledTimes(1)

    vi.advanceTimersByTime(INTERVAL_MS)
    expect(callback).toHaveBeenCalledTimes(2)
  })
})
