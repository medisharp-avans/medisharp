import type { VueWrapper } from '@vue/test-utils'

/** Picks an option in a SelectField the way a user does: open the button, click the option. */
export async function chooseOption(wrapper: VueWrapper, selector: string, value: string) {
  const button = wrapper.get(selector)
  await button.trigger('click')
  const listbox = wrapper.get(`#${button.attributes('aria-controls')}`)
  await listbox.get(`[data-value="${value}"]`).trigger('click')
}
