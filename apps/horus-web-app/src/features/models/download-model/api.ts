import { request } from '@/shared/api/http'

/** POST /api/v1/models/downloads. Returns at once; progress arrives on the download events stream. */
export const downloadModel = (tag: string) =>
  request<void>('/api/v1/models/downloads', { method: 'POST', body: JSON.stringify({ tag }) })
