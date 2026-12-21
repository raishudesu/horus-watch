import { Badge } from '@/components/ui/badge'
import { cn } from '@/lib/utils'
import type { RiskLevel } from './model'

const styles: Record<RiskLevel, string> = {
  High: 'border-red-500/40 bg-red-950/70 text-red-300',
  Medium: 'border-amber-500/40 bg-amber-950/70 text-amber-300',
  Low: 'border-sky-500/40 bg-sky-950/70 text-sky-300',
  Undetermined: 'border-slate-500/40 bg-slate-800/70 text-slate-300',
}

// The text label is always shown: color is never the only signal.
const labels: Record<RiskLevel, string> = {
  High: 'High risk',
  Medium: 'Medium risk',
  Low: 'Low risk',
  Undetermined: 'No signals found',
}

export function RiskBadge({ level, size = 'sm' }: { level: RiskLevel | null; size?: 'sm' | 'lg' }) {
  const value = level ?? 'Undetermined'
  return (
    <Badge variant="outline" className={cn(styles[value], size === 'lg' && 'px-3 py-1 text-sm')}>
      <span aria-hidden="true" className="size-1.5 rounded-full bg-current" />
      {labels[value]}
    </Badge>
  )
}
