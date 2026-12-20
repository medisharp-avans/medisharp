import { onMounted, onUnmounted } from 'vue'

/**
 * Calls `callback` every `intervalMs` while the component is mounted and the browser tab is visible,
 * so a page shows changes made on the server (e.g. by a background worker) without a manual refresh.
 * A hidden tab sends no requests; when it becomes visible again, the callback runs at once.
 */
export function usePolling(callback: () => unknown, intervalMs: number) {
  let timer: ReturnType<typeof setInterval> | undefined

  function stop() {
    clearInterval(timer)
    timer = undefined
  }

  function start() {
    stop()
    timer = setInterval(() => void callback(), intervalMs)
  }

  function onVisibilityChange() {
    if (document.visibilityState === 'visible') {
      void callback()
      start()
    } else {
      stop()
    }
  }

  onMounted(() => {
    if (document.visibilityState === 'visible') start()
    document.addEventListener('visibilitychange', onVisibilityChange)
  })

  onUnmounted(() => {
    stop()
    document.removeEventListener('visibilitychange', onVisibilityChange)
  })
}
