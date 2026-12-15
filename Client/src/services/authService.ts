import api from '@/services/api'
import type { LoginChallenge, LoginResponse } from '@/types/authentication'

/**
 * Auth-endpoints. Geen error-redirect (een 401 betekent hier "verkeerde gegevens" of
 * "sessie verlopen") en geen JWT/refresh, want deze endpoints regelen dat zelf.
 */
const AUTH_REQUEST = { skipErrorRedirect: true, skipAuthRefresh: true } as const

export const authService = {
  /** Stap 1: controleert e-mail en wachtwoord en stuurt een code naar de e-mail. */
  async login(email: string, password: string): Promise<LoginChallenge> {
    const { data } = await api.post<LoginChallenge>('login', { email, password }, AUTH_REQUEST)
    return data
  },

  /** Stap 2: controleert de code uit de e-mail en geeft het JWT en de refresh token terug. */
  async verifyCode(challengeId: string, code: string): Promise<LoginResponse> {
    const { data } = await api.post<LoginResponse>(
      'login/verify',
      { challengeId, code },
      AUTH_REQUEST,
    )
    return data
  },

  /** Vraagt een nieuw JWT en een nieuwe refresh token aan. */
  async refresh(refreshToken: string): Promise<LoginResponse> {
    const { data } = await api.post<LoginResponse>('login/refresh', { refreshToken }, AUTH_REQUEST)
    return data
  },

  /** Trekt de refresh token in op de server. */
  async logout(refreshToken: string): Promise<void> {
    await api.post('logout', { refreshToken }, AUTH_REQUEST)
  },

  /** Haalt de ingelogde gebruiker op; faalt met 403 als het account geblokkeerd is. Stuurt wel het JWT mee. */
  async me(): Promise<void> {
    await api.get('me', { skipErrorRedirect: true })
  },

  /** Vraagt een e-mail aan met een link om een nieuw wachtwoord in te stellen (BEH-03). */
  async forgotPassword(email: string): Promise<void> {
    await api.post('password/forgot', { email }, AUTH_REQUEST)
  },

  /** Stelt het nieuwe wachtwoord in met de token uit de link. */
  async resetPassword(token: string, newPassword: string): Promise<void> {
    await api.post('password/reset', { token, newPassword }, AUTH_REQUEST)
  },
}
