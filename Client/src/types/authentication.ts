export interface AuthUser {
  id: number
  fullName: string
  email: string
  role: UserRole
}

export interface LoginResponse {
  token: string
  expiresAt: string
  refreshToken: string
  refreshTokenExpiresAt: string
  user: AuthUser
}

export interface LoginChallenge {
  challengeId: string
  expiresAt: string
  maskedEmail: string
}

export type UserRole =
  | 'Patient'
  | 'Huisarts'
  | 'Specialist'
  | 'Ziekenhuismedewerker'
  | 'Systeembeheerder'
  | 'Administratiemedewerker'
