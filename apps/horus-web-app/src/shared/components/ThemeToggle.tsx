import { Monitor, Moon, Sun } from 'lucide-react'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { getTheme, setTheme, type Theme } from '@/shared/lib/theme'

const next: Record<Theme, Theme> = { system: 'light', light: 'dark', dark: 'system' }
const icons = { system: Monitor, light: Sun, dark: Moon }

/** Cycles system → light → dark. Default is system. */
export function ThemeToggle() {
  const [theme, set] = useState(getTheme)
  const Icon = icons[theme]
  return (
    <Button
      variant="ghost"
      size="sm"
      aria-label={`Theme: ${theme}. Switch to ${next[theme]}`}
      onClick={() => {
        setTheme(next[theme])
        set(next[theme])
      }}
    >
      <Icon aria-hidden="true" />
      {theme}
    </Button>
  )
}
