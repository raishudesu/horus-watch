// The only place that knows XAPI's base URL, error format and how requests are authenticated.
import { getToken, setToken } from './auth'

const baseUrl = import.meta.env.VITE_HORUS_API_BASE_URL.replace(/\/$/, '')

export class ApiError extends Error {}

/**
 * JSON request to XAPI with the access token. Throws ApiError with a readable message (field errors or ProblemDetails title).
 * A 401 on an authenticated call signs the user out, which brings back the login screen.
 */
export async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await send(path, { ...init, headers: { 'Content-Type': 'application/json', ...init?.headers } })
  // 202/204 commands answer with no body.
  const text = await response.text()
  return (text ? JSON.parse(text) : undefined) as T
}

const retryMs = 3000

/**
 * Follows a server-sent event stream until unsubscribed, reconnecting after drops.
 * onConnected fires on every (re)connect: events sent while disconnected are lost, so callers re-read then.
 * Returns the unsubscribe function.
 */
export function subscribe<T>(path: string, onEvent: (event: T) => void, onConnected: () => void) {
  const controller = new AbortController()
  void (async () => {
    while (!controller.signal.aborted) {
      try {
        const events = await openStream(path, controller.signal)
        onConnected()
        for await (const { event, data } of events) if (event !== 'ready') onEvent(JSON.parse(data) as T)
      } catch {
        // Network drop, XAPI restart or sign-out: retry below.
      }
      if (!controller.signal.aborted) await new Promise((r) => setTimeout(r, retryMs))
    }
  })()
  return () => controller.abort()
}

/**
 * Opens a server-sent event stream; resolves once connected (XAPI answers when its subscription is active), then yields each event.
 * fetch, not EventSource, so the token travels in the Authorization header instead of the URL.
 */
async function openStream(path: string, signal: AbortSignal): Promise<AsyncGenerator<{ event: string; data: string }>> {
  const response = await send(path, { headers: { Accept: 'text/event-stream' }, signal })
  const reader = response.body!.pipeThrough(new TextDecoderStream()).getReader()
  return (async function* () {
    let buffer = ''
    for (;;) {
      const { value, done } = await reader.read()
      if (done) return
      buffer += value.replace(/\r\n?/g, '\n')
      const events = buffer.split('\n\n')
      buffer = events.pop()!
      for (const event of events) {
        const lines = event.split('\n')
        const name = lines.find((l) => l.startsWith('event:'))?.slice(6).trim() ?? 'message'
        const data = lines.filter((l) => l.startsWith('data:')).map((l) => l.slice(5).trimStart())
        if (data.length) yield { event: name, data: data.join('\n') }
      }
    }
  })()
}

async function send(path: string, init: RequestInit): Promise<Response> {
  const token = getToken()
  const response = await fetch(`${baseUrl}${path}`, {
    ...init,
    headers: { ...(token ? { Authorization: `Bearer ${token}` } : {}), ...init.headers },
  })
  if (response.status === 401 && token) setToken(null)
  if (!response.ok) {
    const problem = await response.json().catch(() => null)
    const fieldErrors = problem?.errors ? Object.values(problem.errors).flat().join(' ') : ''
    throw new ApiError(fieldErrors || problem?.title || `Request failed (${response.status})`)
  }
  return response
}

export const errorMessage = (e: unknown, fallback: string) => (e instanceof Error ? e.message : fallback)
