import { subscribe } from '@/shared/api/http'
import type { Status } from '../model'

/** An investigation left Pending; re-read it to get the result. */
export interface SettledEvent {
  id: string
  status: Status
}

/**
 * GET /api/v1/investigations/events (server-sent events). Reconnects until unsubscribed; onConnected fires on every
 * (re)connect, since events sent while disconnected are lost. Returns the unsubscribe function.
 */
export const subscribeInvestigations = (onSettled: (e: SettledEvent) => void, onConnected: () => void) =>
  subscribe('/api/v1/investigations/events', onSettled, onConnected)
