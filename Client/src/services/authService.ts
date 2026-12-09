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
}
