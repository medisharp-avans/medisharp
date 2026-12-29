import axios, { AxiosError } from 'axios'
import router from '../router'
import { useAuthStore } from '@/stores/auth'

declare module 'axios' {
  interface AxiosRequestConfig {
    skipErrorRedirect?: boolean
    /** Laat beschermde verzoeken uitsluitend met een geldige sessie vertrekken. */
    requiresAuth?: boolean
    /** Geen JWT meesturen en niet verversen (voor de login-, refresh- en logout-endpoints zelf). */
    skipAuthRefresh?: boolean
    /** Intern: deze request is al een keer opnieuw geprobeerd na een refresh. */
    _authRetried?: boolean
  }
}

const ERROR_ROUTES = ['400', '401', '403', '404', '500', 'AccountLocked']

/** Sends the user to the 500 page and remembers where they were, so they can return when the server is back. */
function redirectToServerError(): void {
  const current = router.currentRoute.value
  if (ERROR_ROUTES.includes(String(current.name))) return

  router.push({ name: '500', query: { redirect: current.fullPath } })
}

const api = axios.create({
  baseURL: `/api`,
  timeout: 10000,
  headers: { 'Content-Type': 'application/json' },
})

// Stuur een geldig JWT mee met elke request.
api.interceptors.request.use(async (config) => {
  if (config.skipAuthRefresh) return config
  const auth = useAuthStore()
  const token = await auth.getValidToken()

  if (!token && auth.accountLocked) {
    if (!config.skipErrorRedirect) router.push({ name: 'AccountLocked' })
    return Promise.reject(new axios.CanceledError('Account geblokkeerd'))
  }
  if (!token && config.requiresAuth) throw new AxiosError('Inloggen vereist', 'ERR_AUTH_REQUIRED')
  if (token) config.headers.Authorization = `Bearer ${token}`
  return config
})

api.interceptors.response.use(
  (response) => response,
  async (error: unknown) => {
    if (!axios.isAxiosError(error)) return Promise.reject(error)

    // Een bewust afgebroken request (bijvoorbeeld een oude zoekopdracht) is geen serverfout.
    if (axios.isCancel(error)) return Promise.reject(error)

    // Geen response: netwerkfout of server is down
    if (!error.response) {
      if (error.request && !error.config?.skipErrorRedirect) redirectToServerError()
      return Promise.reject(error)
    }

    // JWT geweigerd (bv. verlopen op de server): één keer verversen en de request opnieuw proberen.
    const config = error.config
    if (
      error.response.status === 401 &&
      config &&
      !config.skipAuthRefresh &&
      !config._authRetried &&
      config.headers?.Authorization
    ) {
      config._authRetried = true
      if (await useAuthStore().refresh()) return api(config)
    }

    const status = error.response.status

    // Account geblokkeerd: de server weigert alles, ook met een geldig JWT. Sessie wissen.
    if (status === 423 && !config?.skipAuthRefresh) useAuthStore().markAccountLocked()

    if (config?.skipErrorRedirect) return Promise.reject(error)

    switch (status) {
      case 400:
        router.push({ name: '400' })
        break
      case 401:
        router.push({ name: '401' })
        break
      case 403:
        router.push({ name: '403' })
        break
      case 404:
        router.push({ name: '404' })
        break
      case 423:
        router.push({ name: 'AccountLocked' })
        break
      case 500:
        redirectToServerError()
        break
      default:
        console.error(`Onbekende foutcode (${status}):`, error.response.data)
    }

    return Promise.reject(error)
  },
)

export default api
