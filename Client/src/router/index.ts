import { createRouter, createWebHistory } from 'vue-router'
import routes from './routes'
import { useAuthStore } from '@/stores/auth'
import type { UserRole } from '@/types/authentication'

const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes,
})

router.beforeEach(async (to) => {
  const authStore = useAuthStore()

  if (to.meta.requiresAuth && !authStore.isAuthenticated) {
    return {
      name: 'Login',
      query: { redirect: to.fullPath },
    }
  }

  const allowedRoles = to.meta.roles as UserRole[] | undefined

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
  const title = to.meta.title as string | undefined
  document.title = title ? `${title} | MediSharp` : 'MediSharp'
})

//TODO:
// router.BeforeEach, to intercept users for validation for authentication
// And possible rol defined meta information
export default router
