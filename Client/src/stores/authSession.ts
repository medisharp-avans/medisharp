import type { LoginResponse } from '@/types/authentication'

// The sessionStorage keys of the login session. Also used by the Lighthouse and axe scripts
// (e2e/auth.ts), which put a session in the browser before a page loads.
export const TOKEN_KEY = 'jwt_token'
export const EXPIRES_KEY = 'auth_expires_at'
export const REFRESH_KEY = 'refresh_token'
export const REFRESH_EXPIRES_KEY = 'refresh_expires_at'
export const USER_KEY = 'auth_user'
export const STORAGE_KEYS = [TOKEN_KEY, EXPIRES_KEY, REFRESH_KEY, REFRESH_EXPIRES_KEY, USER_KEY]

/** The sessionStorage entries (key and value) that store this login session. */
export function toStorageEntries(data: LoginResponse): Record<string, string> {
  return {
    [TOKEN_KEY]: data.token,
    [EXPIRES_KEY]: data.expiresAt,
    [REFRESH_KEY]: data.refreshToken,
    [REFRESH_EXPIRES_KEY]: data.refreshTokenExpiresAt,
    [USER_KEY]: JSON.stringify(data.user),
  }
}
