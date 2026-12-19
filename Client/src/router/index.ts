import { createRouter, createWebHistory } from 'vue-router'
import routes from './routes'
import { useAuthStore } from '@/stores/auth'
import type { UserRole } from '@/types/authentication'
import { isFeatureEnabled, type FeatureName } from '@/features'

declare module 'vue-router' {
  interface RouteMeta {
    roles?: UserRole[]
    /** Feature flag die aan moet staan; anders 404 en geen menu-item (zie `@/features`). */
    feature?: FeatureName
  }
}

const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes,
})

router.beforeEach(async (to) => {
  // Een pagina achter een uitgeschakelde feature bestaat niet, ook niet via de URL.
  if (to.meta.feature && !isFeatureEnabled(to.meta.feature)) {
    return { name: '404' }
  }

  const authStore = useAuthStore()

  // Een geblokkeerd account krijgt geen toegang tot pagina's achter de login.
  if (to.meta.requiresAuth) {
    if (authStore.accountLocked) {
      return { name: 'AccountLocked' }
    }

    if (!authStore.isAuthenticated) {
      return {
        name: 'Login',
        query: { redirect: to.fullPath },
      }
    }

    if (!(await authStore.checkAccountAccess())) {
      return { name: 'AccountLocked' }
    }
    if (!authStore.isAuthenticated) {
      return { name: 'Login', query: { redirect: to.fullPath } }
    }
  }

  // Controleer of de gebruiker de juiste rol heeft voor de pagina.
  const allowedRoles = to.meta.roles

  if (allowedRoles) {
    if (!authStore.user) {
      return { name: '403' }
    }

    if (!allowedRoles.includes(authStore.user.role)) {
      return { name: '403' }
    }
  }

  return true
})

// Every page gets its own browser tab title (WCAG 2.4.2), e.g. "Declaraties | MediSharp".
router.afterEach((to) => {
  document.title = to.meta.title ? `${to.meta.title} | MediSharp` : 'MediSharp'
})

export default router
