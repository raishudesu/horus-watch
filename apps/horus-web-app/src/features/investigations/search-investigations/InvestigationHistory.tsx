import { AlertCircle, Search } from 'lucide-react'
import { useEffect, useState } from 'react'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { ScrollArea } from '@/components/ui/scroll-area'
import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'
import { errorMessage } from '@/shared/api/http'
import { formatTime } from '@/shared/lib/format'
import { RiskBadge } from '../RiskBadge'
import { searchInvestigations, type InvestigationSummary } from './api'

interface Props {
  selectedId: string | null
  onSelect: (id: string) => void
  /** Bump to reload, e.g. after a new investigation is created. */
  refreshKey: number
}

export function InvestigationHistory({ selectedId, onSelect, refreshKey }: Props) {
  const [term, setTerm] = useState('')
  const [items, setItems] = useState<InvestigationSummary[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [tick, setTick] = useState(0)

  useEffect(() => {
    const controller = new AbortController()
    let poll: ReturnType<typeof setTimeout> | undefined
    // Debounce typing; abort stale requests so results never arrive out of order.
    const timer = setTimeout(() => {
      searchInvestigations(term, controller.signal)
        .then((r) => {
          setItems(r.items)
          setError(null)
          // Poll while any row is still analysing, so it settles even when no detail view is open.
          if (r.items.some((i) => i.status === 'Pending')) poll = setTimeout(() => setTick((n) => n + 1), 2000)
        })
        .catch((e) => !controller.signal.aborted && setError(errorMessage(e, 'Could not load history.')))
    }, 250)
    return () => {
      clearTimeout(timer)
      clearTimeout(poll)
      controller.abort()
    }
  }, [term, refreshKey, tick])

  return (
    <div className="flex min-h-0 flex-1 flex-col gap-3">
      <div className="flex items-baseline justify-between">
        <h2 className="section-label">02 — history</h2>
        {items && <span className="micro-label">{items.length} shown</span>}
      </div>

      <div className="relative">
        <Label htmlFor="search" className="sr-only">Search investigations</Label>
        <Search className="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
        <Input
          id="search"
          type="search"
          value={term}
          onChange={(e) => setTerm(e.target.value)}
          placeholder="Search content, number, domain…"
          className="h-10 pl-9"
        />
      </div>

      {error && (
        <Alert variant="destructive">
          <AlertCircle />
          <AlertDescription>{error}</AlertDescription>
        </Alert>
      )}

      <ScrollArea className="min-h-0 flex-1">
        {items === null && !error ? (
          <div className="space-y-2" aria-label="Loading history">
            {[0, 1, 2].map((i) => <Skeleton key={i} className="h-16 w-full" />)}
          </div>
        ) : (
          <ul className="space-y-1 pr-3">
            {items?.map((item) => (
              <li key={item.id}>
                <button
                  type="button"
                  onClick={() => onSelect(item.id)}
                  aria-current={selectedId === item.id}
                  className={cn(
                    'w-full cursor-pointer rounded-lg px-3 py-2.5 text-left transition-colors outline-none focus-visible:ring-[3px] focus-visible:ring-ring/50',
                    selectedId === item.id ? 'bg-accent ring-1 ring-gray-300' : 'hover:bg-accent/60',
                  )}
                >
                  <div className="flex items-center justify-between gap-2">
                    <span className="micro-label">
                      {item.channel} · {formatTime(item.createdAt)}
                    </span>
                    {item.status === 'Failed' ? (
                      <span className="micro-label text-destructive">Failed</span>
                    ) : item.status === 'Pending' ? (
                      <span className="micro-label flex items-center gap-1.5">
                        <span aria-hidden="true" className="animate-status size-1.5 rounded-full bg-current" />
                        Analysing
                      </span>
                    ) : (
                      <RiskBadge level={item.riskLevel} />
                    )}
                  </div>
                  <p className="mt-1 line-clamp-2 font-mono text-xs leading-relaxed text-foreground/80">{item.preview}</p>
                </button>
              </li>
            ))}
            {items?.length === 0 && (
              <li className="px-1 text-sm text-muted-foreground">{term ? 'No matching investigations.' : 'No investigations yet.'}</li>
            )}
          </ul>
        )}
      </ScrollArea>
    </div>
  )
}
