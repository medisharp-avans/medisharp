<script setup lang="ts">
// Shows the toasts of utils/notify.ts. A modal <dialog> (cancel, reschedule, claim details) is in the
// browser's top layer and hides everything behind it, so the toasts live in a popover, which is in the top
// layer as well. Showing it again when a toast comes in puts it on top of a dialog that opened later.
import { onMounted, ref, watch } from 'vue'
import { Toaster, useVueSonner } from 'vue-sonner'

const host = ref<HTMLElement | null>(null)
const { activeToasts } = useVueSonner()

function raise() {
  const element = host.value
  if (!element?.showPopover) return
  if (element.matches(':popover-open')) element.hidePopover()
  element.showPopover()
}

onMounted(raise)
watch(
  () => activeToasts.value.length,
  (count, before) => count > before && raise(),
  { flush: 'post' },
)
</script>

<template>
  <div ref="host" popover="manual" class="app-toaster">
    <Toaster position="bottom-right" close-button container-aria-label="Meldingen" />
  </div>
</template>

<style>
/* Reset of the browser's popover box: the host only carries the toasts, it must not be seen or block clicks. */
.app-toaster {
  position: fixed;
  inset: 0;
  width: 100%;
  height: 100%;
  margin: 0;
  padding: 0;
  border: 0;
  background: transparent;
  overflow: visible;
  pointer-events: none;
}

.app-toaster [data-sonner-toast] {
  pointer-events: auto;
}
</style>
