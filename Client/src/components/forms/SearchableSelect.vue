<script setup lang="ts">
// A text field with a list of suggestions that filters while typing (the ARIA combobox pattern).
// Replaces the native <datalist>, which becomes unreadable with many options.
// Attributes such as data-testid, placeholder and disabled end up on the <input>.
import { computed, nextTick, ref, watchEffect } from 'vue'
import FormField from './FormField.vue'

defineOptions({ inheritAttrs: false })

type Option = { key: string | number; value: string; description?: string }

const props = defineProps<{
  id: string
  label: string
  modelValue: string
  options: Option[]
  hint?: string
  error?: string
  optional?: boolean
  required?: boolean
  /** The text does not have to be one of the options, e.g. a search box where the user may type anything. */
  allowFreeText?: boolean
  /** Shown by the browser when the text is not an option, so the form cannot be submitted. */
  invalidMessage?: string
}>()

const emit = defineEmits<{ 'update:modelValue': [value: string] }>()

/** More suggestions than this are not readable; the user narrows them down by typing. */
const MAX_SHOWN = 50

const inputRef = ref<HTMLInputElement | null>(null)
const listRef = ref<HTMLElement | null>(null)
const open = ref(false)
/** Only filter on what the user typed; after choosing, opening the list shows everything again. */
const filtering = ref(false)
const active = ref(-1)

const listId = computed(() => `${props.id}-listbox`)

/** Every typed word must occur in the value or the description, in any order. */
const matches = computed(() => {
  const words = filtering.value ? props.modelValue.toLocaleLowerCase('nl').split(/\s+/) : []
  return props.options.filter((option) => {
    const text = `${option.value} ${option.description ?? ''}`.toLocaleLowerCase('nl')
    return words.every((word) => text.includes(word))
  })
})
const shown = computed(() => matches.value.slice(0, MAX_SHOWN))

watchEffect(
  () => {
    const text = props.modelValue
    const isOption = props.options.some((option) => option.value === text)
    inputRef.value?.setCustomValidity(
      text !== '' && !isOption && !props.allowFreeText
        ? (props.invalidMessage ?? 'Kies een optie uit de lijst.')
        : '',
    )
  },
  { flush: 'post' },
)

function show() {
  open.value = true
}

function close() {
  open.value = false
  active.value = -1
}

function onInput(event: Event) {
  filtering.value = true
  active.value = -1
  show()
  emit('update:modelValue', (event.target as HTMLInputElement).value)
}

function choose(option: Option) {
  emit('update:modelValue', option.value)
  filtering.value = false
  close()
}

async function move(step: number) {
  show()
  const count = shown.value.length
  if (count === 0) return
  active.value = active.value < 0 && step < 0 ? count - 1 : (active.value + step + count) % count
  await nextTick()
  listRef.value?.children[active.value]?.scrollIntoView?.({ block: 'nearest' })
}

function onEnter(event: KeyboardEvent) {
  const option = open.value ? shown.value[active.value] : undefined
  if (!option) return
  event.preventDefault()
  choose(option)
}

function onEscape(event: KeyboardEvent) {
  if (!open.value) return
  event.preventDefault()
  event.stopPropagation()
  close()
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
      <input
        v-bind="$attrs"
        :id="fieldId"
        ref="inputRef"
        :value="modelValue"
        :required="required"
        :aria-describedby="describedBy"
        :aria-invalid="invalid || undefined"
        type="text"
        role="combobox"
        aria-autocomplete="list"
        :aria-expanded="open"
        :aria-controls="listId"
        :aria-activedescendant="active >= 0 ? `${listId}-${active}` : undefined"
        autocomplete="off"
        class="mt-1 h-10 w-full rounded-xl border border-gray-300 bg-white px-3 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600 disabled:bg-gray-100 disabled:text-gray-500 aria-[invalid=true]:border-red-600"
        @focus="show"
        @click="show"
        @blur="close"
        @input="onInput"
        @keydown.down.prevent="move(1)"
        @keydown.up.prevent="move(-1)"
        @keydown.enter="onEnter"
        @keydown.esc="onEscape"
      />

      <!-- mousedown.prevent keeps the focus in the input, so the list does not close before the click. -->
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
            v-for="(option, index) in shown"
            :id="`${listId}-${index}`"
            :key="option.key"
            role="option"
            :aria-selected="option.value === modelValue"
            :data-value="option.value"
            class="cursor-pointer px-3 py-2 hover:bg-blue-50"
            :class="index === active ? 'bg-blue-100' : ''"
            @click="choose(option)"
          >
            <span class="block font-medium text-gray-900">{{ option.value }}</span>
            <span v-if="option.description" class="block text-sm text-gray-600">
              {{ option.description }}
            </span>
          </li>
        </ul>
        <p v-if="matches.length === 0" role="status" class="px-3 py-2 text-sm text-gray-600">
          Geen resultaten.
        </p>
        <p
          v-else-if="matches.length > shown.length"
          role="status"
          class="border-t border-gray-200 bg-gray-50 px-3 py-2 text-sm text-gray-600"
        >
          Nog {{ matches.length - shown.length }} resultaten. Typ om verder te zoeken.
        </p>
      </div>
    </div>
  </FormField>
</template>
