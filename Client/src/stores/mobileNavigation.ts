import { defineStore } from 'pinia'

export const useMobileNavigationStore = defineStore('mobileNavigation', {
  state: () => ({ isOpen: false }),
  actions: {
    close() {
      this.isOpen = false
    },
    toggle() {
      this.isOpen = !this.isOpen
    },
  },
})
