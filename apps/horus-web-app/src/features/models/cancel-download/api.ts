import { request } from '@/shared/api/http'

/** DELETE /api/v1/models/downloads?tag=. A 'Cancelled' event follows on the download stream; downloading again resumes. */
export const cancelDownload = (tag: string) =>
  request<void>(`/api/v1/models/downloads?${new URLSearchParams({ tag })}`, { method: 'DELETE' })
