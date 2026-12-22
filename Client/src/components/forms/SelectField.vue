<script setup lang="ts" generic="T extends string | number">
// A dropdown for a short, fixed list: a button that opens a list of options (the ARIA select-only combobox).
// Looks like SearchableSelect, but the user cannot type their own text. Use SearchableSelect for long lists.
// Attributes such as data-testid and disabled end up on the button.
import { computed, nextTick, ref } from 'vue'
import { HugeiconsIcon } from '@hugeicons/vue'
import { ArrowDown02Icon } from '@hugeicons/core-free-icons'
import FormField from './FormField.vue'

defineOptions({ inheritAttrs: false })

const props = defineProps<{
  id: string
  label: string
  modelValue: T | ''
  options: { value: T; label: string }[]
  /** Shown in grey while nothing is chosen, e.g. "Kies een tijdslot". */
  placeholder?: string
  /** Text of a selectable first option with value '', e.g. "Alle statussen". */
  emptyLabel?: string
  hint?: string
  error?: string
  optional?: boolean
  required?: boolean
}>()

const emit = defineEmits<{ 'update:modelValue': [value: T | ''] }>()

const listRef = ref<HTMLElement | null>(null)
const open = ref(false)
const active = ref(-1)

const listId = computed(() => `${props.id}-listbox`)

/** All choices in the list, the empty option first. */
const choices = computed<{ value: T | ''; label: string }[]>(() => [
  ...(props.emptyLabel ? [{ value: '' as const, label: props.emptyLabel }] : []),
  ...props.options,
])

const selectedIndex = computed(() => choices.value.findIndex((c) => c.value === props.modelValue))
const shownLabel = computed(() => {
  const chosen = props.options.find((option) => option.value === props.modelValue)
  if (chosen) return chosen.label
  return props.emptyLabel && props.modelValue === '' ? props.emptyLabel : ''
})

function show() {
  if (open.value) return
  open.value = true
  active.value = selectedIndex.value >= 0 ? selectedIndex.value : 0
  void scrollToActive()
}

function close() {
  open.value = false
  active.value = -1
}

function choose(index: number) {
  const choice = choices.value[index]
  if (choice) emit('update:modelValue', choice.value)
  close()
}

async function scrollToActive() {
  await nextTick()
  listRef.value?.children[active.value]?.scrollIntoView?.({ block: 'nearest' })
}

async function move(index: number) {
  const count = choices.value.length
  if (count === 0) return
  show()
  active.value = (index + count) % count
  await scrollToActive()
}

// Typing letters jumps to the next option that starts with them.
let typed = ''
let typedTimer: ReturnType<typeof setTimeout> | undefined

function typeAhead(key: string) {
  clearTimeout(typedTimer)
  typed += key.toLocaleLowerCase('nl')
  typedTimer = setTimeout(() => (typed = ''), 700)
  const count = choices.value.length
  // Starting after the active option makes pressing the same letter again go to the next match.
  const start = typed.length === 1 ? active.value + 1 : Math.max(active.value, 0)
  for (let step = 0; step < count; step++) {
    const index = (start + step) % count
    if (choices.value[index]!.label.toLocaleLowerCase('nl').startsWith(typed)) {
      void move(index)
      return
    }
  }
}

function onKeydown(event: KeyboardEvent) {
  switch (event.key) {
    case 'ArrowDown':
      event.preventDefault()
      void move(open.value ? active.value + 1 : (show(), active.value))
      break
    case 'ArrowUp':
      event.preventDefault()
      void move(open.value ? active.value - 1 : (show(), active.value))
      break
    case 'Home':
      if (open.value) {
        event.preventDefault()
        void move(0)
      }
      break
    case 'End':
      if (open.value) {
        event.preventDefault()
        void move(choices.value.length - 1)
      }
      break
    case 'Enter':
    case ' ':
      event.preventDefault()
      if (open.value && active.value >= 0) choose(active.value)
      else show()
      break
    case 'Escape':
      if (open.value) {
        event.preventDefault()
        event.stopPropagation()
        close()
      }
      break
    case 'Tab':
      close()
      break
    default:
      if (event.key.length === 1 && !event.ctrlKey && !event.metaKey && !event.altKey) {
        typeAhead(event.key)
      }
  }
}

function toggle() {
  if (open.value) close()
  else show()
}
</script>

<template>
  <FormField
    :id="id"
    :label="label"
    :hint="hint"
    :error="error"
    :optional="optional"
    v-slot="{ id: fieldId, describedBy, invalid }"
  >
    <div class="relative">
      <button
        v-bind="$attrs"
        :id="fieldId"
        type="button"
        role="combobox"
        aria-haspopup="listbox"
        :aria-expanded="open"
        :aria-controls="listId"
        :aria-activedescendant="active >= 0 ? `${listId}-${active}` : undefined"
        :aria-describedby="describedBy"
        :aria-invalid="invalid || undefined"
        :aria-required="required || undefined"
        class="mt-1 flex h-10 w-full cursor-pointer items-center justify-between gap-2 rounded-xl border border-gray-300 bg-white px-3 text-left focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600 disabled:cursor-not-allowed disabled:bg-gray-100 disabled:text-gray-500 aria-[invalid=true]:border-red-600"
        @click="toggle"
        @blur="close"
        @keydown="onKeydown"
      >
        <span class="truncate" :class="shownLabel ? '' : 'text-gray-500'">
          {{ shownLabel || placeholder || '' }}
        </span>
        <HugeiconsIcon
          :icon="ArrowDown02Icon"
          class="h-4 w-4 shrink-0 text-gray-500"
          aria-hidden="true"
        />
      </button>

      <!-- Keeps the browser's own "required" check, which a button does not have. -->
      <input
        v-if="required"
        :value="String(modelValue)"
        required
        tabindex="-1"
        aria-hidden="true"
        class="pointer-events-none absolute inset-x-0 bottom-0 h-px w-full opacity-0"
      />

      <!-- mousedown.prevent keeps the focus on the button, so the list does not close before the click. -->
      <div
        v-show="open"
        class="absolute z-20 mt-1 w-full overflow-hidden rounded-xl border border-gray-200 bg-white shadow-lg"
        @mousedown.prevent
      >
        <ul
          :id="listId"
          ref="listRef"
          role="listbox"
          :aria-label="label"
          class="max-h-72 divide-y divide-gray-100 overflow-y-auto"
        >
          <li
            v-for="(choice, index) in choices"
            :id="`${listId}-${index}`"
            :key="String(choice.value) + index"
            role="option"
            :aria-selected="index === selectedIndex"
            :data-value="String(choice.value)"
            class="cursor-pointer px-3 py-2 hover:bg-blue-50"
            :class="[
              index === active ? 'bg-blue-100' : '',
              index === selectedIndex ? 'font-semibold text-gray-900' : 'text-gray-900',
            ]"
            @click="choose(index)"
          >
            {{ choice.label }}
          </li>
        </ul>
      </div>
    </div>
  </FormField>
</template>
