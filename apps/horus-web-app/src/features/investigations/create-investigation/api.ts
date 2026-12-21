import { request } from '@/shared/api/http'
import type { Channel, RiskLevel, Status } from '../model'

export interface CreatedInvestigation {
  id: string
  status: Status
  riskLevel: RiskLevel | null
}

/** POST /api/v1/investigations. Never retried by XAPI: it creates data. */
export const createInvestigation = (channel: Channel, content: string) =>
  request<CreatedInvestigation>('/api/v1/investigations', {
    method: 'POST',
    body: JSON.stringify({ channel, content }),
  })
