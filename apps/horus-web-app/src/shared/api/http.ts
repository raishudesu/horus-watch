// The only place that knows XAPI's base URL and error format.
const baseUrl = import.meta.env.VITE_HORUS_API_BASE_URL.replace(/\/$/, '')

export class ApiError extends Error {}

/** JSON request to XAPI. Throws ApiError with a readable message (field errors or ProblemDetails title). */
export async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`${baseUrl}${path}`, {
    ...init,
    headers: { 'Content-Type': 'application/json', ...init?.headers },
  })
  if (!response.ok) {
    const problem = await response.json().catch(() => null)
    const fieldErrors = problem?.errors ? Object.values(problem.errors).flat().join(' ') : ''
    throw new ApiError(fieldErrors || problem?.title || `Request failed (${response.status})`)
  }
  return response.json() as Promise<T>
}

export const errorMessage = (e: unknown, fallback: string) => (e instanceof Error ? e.message : fallback)
