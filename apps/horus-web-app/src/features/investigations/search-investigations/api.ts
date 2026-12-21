import { request } from '@/shared/api/http'
import type { Channel, RiskLevel, Status } from '../model'

export interface InvestigationSummary {
  id: string
  channel: Channel
  status: Status
  riskLevel: RiskLevel | null
  preview: string
  createdAt: string
}

/** GET /api/v1/investigations, newest first. */
export const searchInvestigations = (term: string, signal?: AbortSignal) => {
  const query = new URLSearchParams({ limit: '50' })
  if (term.trim()) query.set('term', term.trim())
  return request<{ items: InvestigationSummary[] }>(`/api/v1/investigations?${query}`, { signal })
}
