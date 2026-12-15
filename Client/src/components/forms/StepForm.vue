<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import StepProgress from './StepProgress.vue'
import PrimaryButton from '../elements/PrimaryButton.vue'

const props = withDefaults(
  defineProps<{
    steps: { id: string; title: string; description?: string }[]
    modelValue: number
    loading?: boolean
    submitLabel?: string
    /**
     * Controleert de velden van een stap voordat de gebruiker verder mag (of, op de laatste stap, opslaat).
     * Geeft `false` terug als er fouten zijn; de view toont die dan bij de velden.
     */
    validate?: (stepId: string) => boolean | Promise<boolean>
  }>(),
  { loading: false, submitLabel: 'Opslaan' },
)

const emit = defineEmits<{
  'update:modelValue': [index: number]
  submit: []
}>()

const headingRef = ref<HTMLElement | null>(null)
const formRef = ref<HTMLFormElement | null>(null)
const validating = ref(false)

const activeStep = computed(() => props.steps[props.modelValue])
const isFirst = computed(() => props.modelValue === 0)
const isLast = computed(() => props.modelValue === props.steps.length - 1)

function go(index: number) {
  emit('update:modelValue', Math.min(Math.max(index, 0), props.steps.length - 1))
}

// Alleen de velden van de huidige stap staan in de DOM, dus `validate` hoeft
// alleen die stap te controleren. Bij fouten blijft de gebruiker op deze stap
// en krijgt het eerste veld met een fout de focus.
async function onSubmit() {
  if (validating.value || !activeStep.value) return

  if (props.validate) {
    validating.value = true
    try {
      if (!(await props.validate(activeStep.value.id))) {
        await nextTick()
        formRef.value?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus()
        return
      }
    } finally {
      validating.value = false
    }
  }

  if (isLast.value) emit('submit')
  else go(props.modelValue + 1)
}

// Zet de focus op de kop van de nieuwe stap, zodat toetsenbord- en
// screenreadergebruikers weten dat er iets veranderd is.
watch(
  () => props.modelValue,
  async () => {
    await nextTick()
    headingRef.value?.focus()
  },
)
</script>

<template>
  <div>
    <StepProgress :steps="steps" :current="modelValue" @select="go" />

    <!-- novalidate: de view toont zelf duidelijke meldingen onder de velden in plaats van de browserballonnen. -->
    <form
      ref="formRef"
      class="mt-6 space-y-6"
      data-testid="step-form"
      :novalidate="!!validate"
      @submit.prevent="onSubmit"
    >
      <section
        v-if="activeStep"
        :aria-labelledby="`${activeStep.id}-heading`"
        :data-testid="`step-${activeStep.id}`"
        class="space-y-5"
      >
        <div>
          <h2
            :id="`${activeStep.id}-heading`"
            ref="headingRef"
            tabindex="-1"
            class="text-xl font-semibold focus:outline-none"
            data-testid="step-title"
          >
            {{ activeStep.title }}
          </h2>
          <p v-if="activeStep.description" class="mt-1 text-sm text-gray-600">
            {{ activeStep.description }}
          </p>
        </div>

        <slot :name="`step-${activeStep.id}`" />
      </section>

      <div class="flex items-center justify-between pt-2">
        <button
          v-if="!isFirst"
          type="button"
          data-testid="step-previous"
          class="cursor-pointer rounded-md border bg-white px-5 py-2 font-medium hover:bg-gray-50 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-blue-600"
          @click="go(modelValue - 1)"
        >
          Vorige
        </button>
        <span v-else />

        <PrimaryButton
          :data-testid="isLast ? 'submit' : 'step-next'"
          :loading="validating || (isLast && loading)"
          :loading-label="validating ? 'Controleren...' : undefined"
        >
          {{ isLast ? submitLabel : 'Volgende' }}
        </PrimaryButton>
      </div>
    </form>
  </div>
</template>
