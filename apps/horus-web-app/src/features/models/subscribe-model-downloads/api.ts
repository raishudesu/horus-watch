import { subscribe } from '@/shared/api/http'
import type { Download } from '../model'

export interface DownloadEvent extends Download {
  tag: string
}

/**
 * GET /api/v1/models/downloads/events (server-sent events): progress a few times a second, then Completed or Failed.
 * Reconnects until unsubscribed; onConnected fires on every (re)connect. Returns the unsubscribe function.
 */
export const subscribeModelDownloads = (onEvent: (e: DownloadEvent) => void, onConnected: () => void) =>
  subscribe('/api/v1/models/downloads/events', onEvent, onConnected)
