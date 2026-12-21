import { request } from '@/shared/api/http'
import type { Channel, RiskLevel, Status } from '../model'

export interface Indicator {
  type: string
  value: string
  normalized: string
}

/** Deterministic rule match; evidence is the exact submitted text that triggered it. */
export interface RuleFinding {
  code: string
  severity: RiskLevel
  description: string
  evidence: string
}

/** Unverified model hypothesis. Category, tactics and modelName arrive as display text from the BFF. */
export interface AiAssessment {
  category: string
  riskLevel: RiskLevel
  tactics: string[]
  summary: string
  modelName: string
}

export interface Investigation {
  id: string
  channel: Channel
  content: string
  status: Status
  riskLevel: RiskLevel | null
  indicators: Indicator[]
  ruleFindings: RuleFinding[]
  aiAssessment: AiAssessment | null
  aiUnavailableReason: string | null
  failureReason: string | null
  createdAt: string
  completedAt: string | null
}

/** GET /api/v1/investigations/{id}. */
export const getInvestigation = (id: string) => request<Investigation>(`/api/v1/investigations/${id}`)
