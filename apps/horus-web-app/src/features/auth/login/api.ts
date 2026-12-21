import { request } from '@/shared/api/http'

export interface AccessToken {
  accessToken: string
  tokenType: 'Bearer'
  expiresAt: string
}

/** POST /api/v1/auth/token. Rate limited per IP. */
export const login = (username: string, password: string) =>
  request<AccessToken>('/api/v1/auth/token', { method: 'POST', body: JSON.stringify({ username, password }) })
