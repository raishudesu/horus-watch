import { request } from '@/shared/api/http'

/** DELETE /api/v1/models?tag=. Frees disk on the model host; the active model is refused (409). */
export const deleteModel = (tag: string) =>
  request<void>(`/api/v1/models?${new URLSearchParams({ tag })}`, { method: 'DELETE' })
