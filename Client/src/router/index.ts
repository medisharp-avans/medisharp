import { createRouter, createWebHistory } from 'vue-router'
import routes from './routes.ts'
import { useAuthStore } from '@/stores/auth'

const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes: routes,
})

// Een geblokkeerd account krijgt geen toegang tot pagina's achter de login, bv. het medisch dossier
router.beforeEach(async (to) => {
  if (!to.meta.requiresAuth) return true
  const auth = useAuthStore()
  if (auth.accountLocked) return { name: 'AccountLocked' }
  if (!auth.isAuthenticated) return true
  return (await auth.checkAccountAccess()) ? true : { name: 'AccountLocked' }
})

//TODO:
// router.BeforeEach, to intercept users for validation for authentication
// And possible rol defined meta information
export default router
