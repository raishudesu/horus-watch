import { useSyncExternalStore } from 'react'

// shortcut: token in sessionStorage is readable by any script on the page (XSS); move to an
// HttpOnly cookie set by XAPI before HORUS serves untrusted HTML or third-party scripts.
const key = 'horus.accessToken'
const listeners = new Set<() => void>()

export const getToken = () => sessionStorage.getItem(key)

export function setToken(token: string | null) {
  if (token) sessionStorage.setItem(key, token)
  else sessionStorage.removeItem(key)
  listeners.forEach((l) => l())
}

const subscribe = (listener: () => void) => {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

/** Current access token; re-renders when the user signs in or out, or the token is rejected. */
export const useAuthToken = () => useSyncExternalStore(subscribe, getToken)
