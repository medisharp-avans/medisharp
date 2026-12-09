import { computed, ref } from 'vue'
import axios from 'axios'
import { defineStore } from 'pinia'
import { authService } from '@/services/authService'
import type { AuthUser, LoginChallenge, LoginResponse, UserRole } from '@/types/authentication'
import {
  EXPIRES_KEY,
  REFRESH_EXPIRES_KEY,
  REFRESH_KEY,
  STORAGE_KEYS,
  TOKEN_KEY,
  USER_KEY,
  toStorageEntries,
} from './authSession'

export const ROLE_LABELS: Record<UserRole, string> = {
  Patient: 'Patiënt',
  Huisarts: 'Huisarts',
  Specialist: 'Specialist',
  Ziekenhuismedewerker: 'Ziekenhuismedewerker',
  Systeembeheerder: 'Systeembeheerder',
}

export { TOKEN_KEY } from './authSession'

/**
 * True als de server de request weigerde omdat het account geblokkeerd is (423 Locked, BEH-03).
 * Gebeurt na 5 foute wachtwoorden; een nieuw wachtwoord instellen heft de blokkade op.
 */
export function isAccountLockedError(err: unknown): boolean {
  return axios.isAxiosError(err) && err.response?.status === 423
}

/** Ververs het JWT als het binnen deze marge verloopt, zodat een request niet halverwege afloopt. */
const REFRESH_MARGIN_MS = 30_000

function readStorage(key: string): string | null {
  try {
    return sessionStorage.getItem(key)
  } catch {
    return null
  }
}

function readUser(): AuthUser | null {
  const raw = readStorage(USER_KEY)
  if (!raw) return null
  try {
    return JSON.parse(raw) as AuthUser
  } catch {
    return null
  }
}

function isFuture(date: string | null, marginMs = 0): boolean {
  return !!date && new Date(date).getTime() - marginMs > Date.now()
}

export const useAuthStore = defineStore('auth', () => {
  const token = ref<string | null>(readStorage(TOKEN_KEY))
  const expiresAt = ref<string | null>(readStorage(EXPIRES_KEY))
  const refreshToken = ref<string | null>(readStorage(REFRESH_KEY))
  const refreshExpiresAt = ref<string | null>(readStorage(REFRESH_EXPIRES_KEY))
  const user = ref<AuthUser | null>(readUser())
  /** Gezet als de server meldt dat het account geblokkeerd is; de sessie is dan al gewist. */
  const accountLocked = ref(false)

  const pendingResetEmail = ref<string | null>(null)

  /** Geeft het doorgegeven e-mailadres één keer terug en wist het daarna. */
  function takePendingResetEmail(): string {
    const value = pendingResetEmail.value ?? ''
    pendingResetEmail.value = null
    return value
  }

  const hasValidAccessToken = computed(
    () => !!token.value && (!expiresAt.value || isFuture(expiresAt.value)),
  )

  /** Ingelogd zolang het JWT geldig is, of zolang het met de refresh token vernieuwd kan worden. */
  const isAuthenticated = computed(
    () => hasValidAccessToken.value || (!!refreshToken.value && isFuture(refreshExpiresAt.value)),
  )

  const roleLabel = computed(() => (user.value ? (ROLE_LABELS[user.value.role] ?? null) : null))

  function applySession(data: LoginResponse): void {
    token.value = data.token
    expiresAt.value = data.expiresAt
    refreshToken.value = data.refreshToken
    refreshExpiresAt.value = data.refreshTokenExpiresAt
    user.value = data.user
    accountLocked.value = false
    try {
      for (const [key, value] of Object.entries(toStorageEntries(data))) {
        sessionStorage.setItem(key, value)
      }
    } catch {
      // Opslag niet beschikbaar: alleen ingelogd zolang de pagina open is.
    }
  }

  function clearSession(): void {
    token.value = null
    expiresAt.value = null
    refreshToken.value = null
    refreshExpiresAt.value = null
    user.value = null
    try {
      STORAGE_KEYS.forEach((key) => sessionStorage.removeItem(key))
    } catch {
      // negeren
    }
  }

  /** Stap 1: geeft de challenge terug; nog niet ingelogd. */
  function login(email: string, password: string): Promise<LoginChallenge> {
    return authService.login(email, password)
  }

  /** Stap 2: controleert de code uit de e-mail en slaat het JWT en de refresh token op. */
  async function verifyCode(challengeId: string, code: string): Promise<void> {
    applySession(await authService.verifyCode(challengeId, code))
  }

  let pendingRefresh: Promise<boolean> | null = null

  /**
   * Vraagt een nieuw JWT aan met de refresh token. Elke refresh verlengt de sessie met 30 minuten.
   */
  function refresh(): Promise<boolean> {
    if (pendingRefresh) return pendingRefresh
    const current = refreshToken.value
    if (!current || !isFuture(refreshExpiresAt.value)) {
      clearSession()
      return Promise.resolve(false)
    }

    pendingRefresh = authService
      .refresh(current)
      .then((data) => {
        applySession(data)
        return true
      })
      .catch((err: unknown) => {
        clearSession()
        if (isAccountLockedError(err)) accountLocked.value = true
        return false
      })
      .finally(() => {
        pendingRefresh = null
      })
    return pendingRefresh
  }

  /** Geeft een geldig JWT terug (vernieuwt het eerst als het bijna verlopen is), of `null`. */
  async function getValidToken(): Promise<string | null> {
    if (token.value && isFuture(expiresAt.value, REFRESH_MARGIN_MS)) return token.value
    if (!refreshToken.value) return hasValidAccessToken.value ? token.value : null
    return (await refresh()) ? token.value : null
  }

  /** Het account is geblokkeerd (423): wis de sessie, de server heeft hem ook beëindigd (AC-BEH-03_3). */
  function markAccountLocked(): void {
    clearSession()
    accountLocked.value = true
  }

  /**
   * Controleert bij de server of het account nog toegang heeft. Geeft `false` als het geblokkeerd is.
   * Andere fouten (netwerk, verlopen sessie) worden hier niet behandeld en geven `true`.
   */
  async function checkAccountAccess(): Promise<boolean> {
    try {
      await authService.me()
    } catch (err) {
      if (isAccountLockedError(err)) {
        markAccountLocked()
        return false
      }
    }
    return !accountLocked.value
  }

  /** Vraagt een e-mail aan met een link om een nieuw wachtwoord in te stellen (BEH-03). */
  async function forgotPassword(email: string): Promise<void> {
    await authService.forgotPassword(email)
  }

  /** Stelt het nieuwe wachtwoord in met de token uit de link; heft ook een blokkade op (AC-BEH-03_2). */
  async function resetPassword(token: string, newPassword: string): Promise<void> {
    await authService.resetPassword(token, newPassword)
    // Alle sessies zijn op de server beëindigd; een eventuele oude sessie hier ook.
    clearSession()
    accountLocked.value = false
  }

  /** Beëindigt de sessie, ook op de server: de refresh token werkt daarna niet meer. */
  async function logout(): Promise<void> {
    const current = refreshToken.value
    clearSession()
    if (!current) return
    try {
      await authService.logout(current)
    } catch {
      // Lokaal is de sessie al gewist; de token verloopt anders vanzelf.
    }
  }

  return {
    token,
    expiresAt,
    refreshToken,
    refreshExpiresAt,
    user,
    accountLocked,
    pendingResetEmail,
    takePendingResetEmail,
    isAuthenticated,
    roleLabel,
    login,
    verifyCode,
    refresh,
    getValidToken,
    markAccountLocked,
    checkAccountAccess,
    forgotPassword,
    resetPassword,
    logout,
  }
})
