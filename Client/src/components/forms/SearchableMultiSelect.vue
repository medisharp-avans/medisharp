<script setup lang="ts">
// A list of items the user builds: pick suggestions from a searchable select, or add their own text.
// The model is the items joined by newlines. "None" and "unknown" are single answers that replace the list.
import { computed, ref, watch } from 'vue'
import SearchableSelect from './SearchableSelect.vue'

interface SearchOption {
  value: string
  label: string
}

const model = defineModel<string>({ default: '' })
const props = defineProps<{
  id: string
  label: string
  options: readonly (string | SearchOption)[]
  noneLabel?: string
  unknownLabel?: string
  hint?: string
  error?: string
}>()

const items = ref<string[]>([])
const typed = ref('')
const status = ref('')

const normalized = computed(() =>
  props.options.map((option) =>
    typeof option === 'string' ? { value: option, label: option } : option,
  ),
)

const specials = computed(() => [props.noneLabel, props.unknownLabel].filter(Boolean) as string[])

// The suggestions: the single answers first, then the options. Items already added are left out.
const suggestions = computed(() =>
  [...specials.value, ...normalized.value.map((option) => option.value)]
    .filter(
      (value) =>
        !items.value.some((item) => item.toLowerCase() === value.toLowerCase()) &&
        value !== status.value &&
        !(specials.value.includes(value) && items.value.length > 0),
    )
    .map((value) => ({ key: value, value })),
)

function updateValue() {
  model.value = status.value || items.value.join('\n')
}

function add(value: string) {
  const entry = value.trim()
  if (!entry || items.value.some((item) => item.toLowerCase() === entry.toLowerCase())) return
  status.value = ''
  items.value.push(entry)
  updateValue()
}

// Picking a suggestion (its exact text appears in the field) adds it and empties the field again.
watch(typed, (text) => {
  const suggestion = suggestions.value.find((option) => option.value === text)
  if (!suggestion) return
  typed.value = ''
  if (specials.value.includes(suggestion.value)) {
    // A single answer only fits an empty list
    if (items.value.length > 0) return
    status.value = suggestion.value
    updateValue()
  } else {
    add(suggestion.value)
  }
})

function addTyped() {
  add(typed.value)
  typed.value = ''
}

// Runs after the field's own Enter handling: when that picked a suggestion the event is already handled.
function onEnter(event: KeyboardEvent) {
  if (event.defaultPrevented) return
  event.preventDefault()
  if (typed.value.trim()) addTyped()
}

function remove(index: number) {
  items.value.splice(index, 1)
  updateValue()
}
</script>

<template>
  <div class="min-w-0" @keydown.enter="onEnter">
    <SearchableSelect
      :id="id"
      v-model="typed"
      :label="label"
      :hint="hint"
      :error="error"
      :options="suggestions"
      placeholder="Zoek of typ zelf een invoer"
      invalid-message="Klik op Toevoegen of maak dit veld leeg voordat je opslaat."
      data-pending-entry
    />
    <button
      type="button"
      class="mt-1 text-sm text-blue-700 underline disabled:text-gray-500"
      :disabled="!typed.trim()"
      @click="addTyped"
    >
      Toevoegen
    </button>
    <div aria-live="polite" class="mt-2">
      <p v-if="status">{{ status }}</p>
      <ul v-else-if="items.length" class="space-y-1">
        <li v-for="(item, index) in items" :key="item" class="flex flex-wrap items-center gap-2">
          <span class="break-all">{{ item }}</span>
          <button
            type="button"
            class="text-blue-700 underline"
            :aria-label="`Verwijder ${item}`"
            @click="remove(index)"
          >
            Verwijder
          </button>
        </li>
      </ul>
    </div>
  </div>
</template>
