import { request } from '@/shared/api/http'
import type { Download } from '../model'

export interface ModelInfo {
  tag: string
  /** Null outside the built-in catalog. */
  description: string | null
  downloadBytes: number | null
  minMemoryBytes: number | null
  /** Null when unknown (outside the catalog). */
  fitsThisMachine: boolean | null
  installed: boolean
  sizeBytes: number | null
  active: boolean
  suggested: boolean
  download: Download | null
}

export interface Models {
  activeModel: string
  suggestedModel: string
  /** The machine the model runs on. No GPU detection: the suggestion assumes CPU. */
  specs: { memoryBytes: number; cpuCores: number }
  /** False when the model host is unreachable: installed models are then unknown. */
  runtimeAvailable: boolean
  models: ModelInfo[]
}

/** GET /api/v1/models. */
export const getModels = () => request<Models>('/api/v1/models')
