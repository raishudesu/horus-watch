import { request } from '@/shared/api/http'

/** PUT /api/v1/models/active. New analyses use this model; it must be downloaded. */
export const setActiveModel = (tag: string) =>
  request<void>('/api/v1/models/active', { method: 'PUT', body: JSON.stringify({ tag }) })
