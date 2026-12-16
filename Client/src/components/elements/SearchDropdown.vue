<script setup lang="ts" generic="T">
import { ref, watch, onBeforeUnmount } from 'vue';
import axios from 'axios';

interface Props<T> {
  modelValue: T | null;
  searchFn: (query: string, signal?: AbortSignal) => Promise<T[]>;
  getLabel: (item: T) => string;
  getSublabel?: (item: T) => string | undefined;
  getKey?: (item: T) => string | number;
  placeholder?: string;
  minChars?: number;
  debounceMs?: number;
  emptyText?: string;
}

const props = withDefaults(defineProps<Props<T>>(), {
  placeholder: 'Zoeken...',
  minChars: 2,
  debounceMs: 250,
  emptyText: 'Geen resultaten gevonden.'
});

const emit = defineEmits<{
  'update:modelValue': [value: T | null];
  'select': [item: T];
}>();

const query = ref('');
const results = ref<T[]>([]);
const isOpen = ref(false);
const isLoading = ref(false);
const activeIndex = ref(-1);

let debounceTimer: ReturnType<typeof setTimeout> | null = null;
let abortController: AbortController | null = null;

watch(query, (newVal) => {
  if (debounceTimer) clearTimeout(debounceTimer);

  if (props.modelValue && newVal !== props.getLabel(props.modelValue)) {
    emit('update:modelValue', null);
    }

  const trimmed = newVal.trim();
  if (trimmed.length < props.minChars) {
    abortController?.abort();
    results.value = [];
    isLoading.value = false;
    isOpen.value = false;
    activeIndex.value = -1;
    return;
  }

  isOpen.value = true;
  debounceTimer = setTimeout(() => {
    executeSearch(trimmed);
  }, props.debounceMs);
});

watch(
  () => props.modelValue,
  (newVal) => {
    if (!newVal) {
      query.value = '';
    } else {
      query.value = props.getLabel(newVal);
    }
  },
);

async function executeSearch(searchTerm: string) {
  abortController?.abort();
  abortController = new AbortController();
  isLoading.value = true;
  activeIndex.value = -1;

  try {
    results.value = await props.searchFn(searchTerm, abortController.signal);
  } catch (err: unknown) {
    if (axios.isCancel(err) || (err as { code?: string })?.code === 'ERR_CANCELED') {
      return;
    }
    results.value = [];
  } finally {
    isLoading.value = false;
  }
}

function selectItem(item: T) {
  emit('update:modelValue', item);
  emit('select', item);
  query.value = props.getLabel(item);
  isOpen.value = false;
  activeIndex.value = -1;
}

function onKeydown(e: KeyboardEvent) {
  if (!isOpen.value && (e.key === 'ArrowDown' || e.key === 'ArrowUp') && results.value.length > 0) {
    isOpen.value = true;
    return;
  }

  if (!isOpen.value) return;

  if (e.key === 'ArrowDown') {
    e.preventDefault();
    activeIndex.value = (activeIndex.value + 1) % Math.max(results.value.length, 1);
  } else if (e.key === 'ArrowUp') {
    e.preventDefault();
    activeIndex.value =
      activeIndex.value <= 0 ? results.value.length - 1 : activeIndex.value - 1;
  } else if (e.key === 'Enter' && activeIndex.value >= 0 && results.value[activeIndex.value]) {
    e.preventDefault();
    selectItem(results.value[activeIndex.value]);
  } else if (e.key === 'Escape') {
    isOpen.value = false;
  }
}

function onBlur() {
  setTimeout(() => {
    isOpen.value = false;
  }, 150);
}

onBeforeUnmount(() => {
  if (debounceTimer) clearTimeout(debounceTimer);
  abortController?.abort();
});
</script>

<template>
  <div class="relative w-full max-w-md">
    <input
      v-model="query"
      type="text"
      :placeholder="placeholder"
      autocomplete="off"
      role="combobox"
      :aria-expanded="isOpen"
      class="w-full rounded-lg border border-gray-300 px-3 py-2 text-sm focus:border-blue-500 focus:outline-none"
      @keydown="onKeydown"
      @blur="onBlur"
      @focus="query.trim().length >= minChars && (isOpen = true)"
    />

    <div
      v-if="isOpen"
      role="listbox"
      class="absolute z-20 mt-1 max-h-64 w-full overflow-y-auto rounded-lg border border-gray-200 bg-white shadow-lg"
    >
      <div v-if="isLoading" class="px-3 py-2 text-sm text-gray-500">
        Zoeken...
      </div>

      <template v-else-if="results.length > 0">
        <div
          v-for="(item, idx) in results"
          :key="getKey ? getKey(item) : idx"
          role="option"
          :aria-selected="idx === activeIndex"
          class="cursor-pointer px-3 py-2 text-sm transition-colors"
          :class="idx === activeIndex ? 'bg-blue-50 text-blue-900' : 'hover:bg-gray-100'"
          @mousedown.prevent="selectItem(item)"
        >
          <div class="font-medium">{{ getLabel(item) }}</div>
          <div v-if="getSublabel?.(item)" class="text-xs text-gray-500">
            {{ getSublabel(item) }}
          </div>
        </div>
      </template>

      <div v-else class="px-3 py-2 text-sm text-gray-500">
        {{ emptyText }}
      </div>
    </div>
  </div>
</template>