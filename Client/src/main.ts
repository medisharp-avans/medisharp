import './assets/main.css'
import 'vue-sonner/style.css'

import { createApp } from 'vue'
import { createPinia } from 'pinia'

import App from './App.vue'
import router from './router'
import { loadFeatures } from './features'

// Eerst de feature flags, zodat de router bij de eerste navigatie al weet wat aan staat.
loadFeatures().finally(() => {
  const app = createApp(App)

  app.use(createPinia())
  app.use(router)

  app.mount('#app')
})
