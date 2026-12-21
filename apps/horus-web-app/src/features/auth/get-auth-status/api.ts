import { request } from '@/shared/api/http'

/** GET /api/v1/auth/status (anonymous): false when XAPI runs with Auth__Enabled=false. */
export const getAuthStatus = () => request<{ enabled: boolean }>('/api/v1/auth/status')
