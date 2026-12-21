// The only place that knows XAPI's base URL, error format and how requests are authenticated.
import { getToken, setToken } from './auth'

const baseUrl = import.meta.env.VITE_HORUS_API_BASE_URL.replace(/\/$/, '')

export class ApiError extends Error {}

/**
 * JSON request to XAPI with the access token. Throws ApiError with a readable message (field errors or ProblemDetails title).
 * A 401 on an authenticated call signs the user out, which brings back the login screen.
 */
export async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const token = getToken()
  const response = await fetch(`${baseUrl}${path}`, {
    ...init,
    headers: {
      'Content-Type': 'application/json',
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...init?.headers,
    },
  })
  if (response.status === 401 && token) setToken(null)
  if (!response.ok) {
    const problem = await response.json().catch(() => null)
    const fieldErrors = problem?.errors ? Object.values(problem.errors).flat().join(' ') : ''
    throw new ApiError(fieldErrors || problem?.title || `Request failed (${response.status})`)
  }
  return response.json() as Promise<T>
}

export const errorMessage = (e: unknown, fallback: string) => (e instanceof Error ? e.message : fallback)
