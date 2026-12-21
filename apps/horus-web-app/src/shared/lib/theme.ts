export type Theme = 'light' | 'dark' | 'system'

// index.html applies the same rule before first paint; keep the key and logic in step.
const key = 'horus-theme'
const media = matchMedia('(prefers-color-scheme: dark)')

export function getTheme(): Theme {
  const saved = localStorage.getItem(key)
  return saved === 'light' || saved === 'dark' ? saved : 'system'
}

function apply() {
  const theme = getTheme()
  document.documentElement.classList.toggle('dark', theme === 'dark' || (theme === 'system' && media.matches))
}

export function setTheme(theme: Theme) {
  if (theme === 'system') localStorage.removeItem(key)
  else localStorage.setItem(key, theme)
  // Crossfade where the browser supports view transitions; reduced motion disables it in CSS.
  if (document.startViewTransition) document.startViewTransition(apply)
  else apply()
}

media.addEventListener('change', apply)
