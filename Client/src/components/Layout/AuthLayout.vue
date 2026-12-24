<script setup lang="ts">
// Gedeelde opmaak voor de authenticatiepagina's (login, registreren).
// Slots: "title" = kop, "subtitle" = korte uitleg, default = formuliervelden,
// "actions" = knoppen onderaan het formulier, "footer" = link naar de andere pagina.
// Het formulier zit in de template; de view luistert naar @submit.
import IconLogo from '@/components/icons/IconLogo.vue'
import { useToastOnChange } from '@/composables/general/useToastOnChange'

const props = withDefaults(
  defineProps<{
    /** Algemene foutmelding boven het formulier (bv. ongeldige inloggegevens). */
    error?: string | null
    /** Algemene bevestiging boven het formulier (bv. nieuwe code verstuurd). */
    success?: string | null
  }>(),
  { error: null, success: null },
)

const emit = defineEmits<{ submit: [] }>()

// The general messages above the form are shown as a toast; the fields keep their own errors.
useToastOnChange(() => props.error, 'error', { testId: 'auth-error' })
useToastOnChange(() => props.success, 'success', { testId: 'auth-success' })
</script>

<template>
  <section
    class="flex items-center justify-center min-h-screen w-full bg-gray-100 p-6 text-gray-900"
    aria-labelledby="auth-title"
  >
    <div class="max-w-md w-full p-8 bg-white rounded-2xl border border-gray-200 shadow-sm">
      <div class="flex flex-col items-center text-center mb-8">
        <IconLogo class="size-10 text-blue-600 mb-4" />
        <h1 id="auth-title" class="text-2xl font-bold text-gray-900 leading-tight">
          <slot name="title"></slot>
        </h1>
        <p v-if="$slots.subtitle" class="mt-2 text-base text-gray-600 leading-relaxed">
          <slot name="subtitle"></slot>
        </p>
      </div>

      <form class="flex flex-col gap-5" novalidate @submit.prevent="emit('submit')">
        <slot></slot>

        <div class="flex flex-col gap-3 mt-2">
          <slot name="actions"></slot>
        </div>
      </form>

      <div v-if="$slots.footer" class="mt-8 text-center text-sm text-gray-600">
        <slot name="footer"></slot>
      </div>
    </div>
  </section>
</template>
