import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { toast } from 'vue-sonner'
import AuthLayout from '@/components/Layout/AuthLayout.vue'

const slots = { title: 'Inloggen' }

describe('AuthLayout', () => {
  it('shows the general error as a toast and not in the page', () => {
    const wrapper = mount(AuthLayout, { props: { error: 'Ongeldige inloggegevens.' }, slots })

    expect(toast.error).toHaveBeenCalledWith(
      'Ongeldige inloggegevens.',
      expect.objectContaining({ testId: 'auth-error' }),
    )
    expect(wrapper.find('[role="alert"]').exists()).toBe(false)
  })

  it('shows the confirmation as a toast', () => {
    mount(AuthLayout, { props: { success: 'Er is een nieuwe code verstuurd.' }, slots })

    expect(toast.success).toHaveBeenCalledWith(
      'Er is een nieuwe code verstuurd.',
      expect.objectContaining({ testId: 'auth-success' }),
    )
  })

  it('shows nothing without a message', () => {
    mount(AuthLayout, { slots })

    expect(toast.error).not.toHaveBeenCalled()
    expect(toast.success).not.toHaveBeenCalled()
  })
})
