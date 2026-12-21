import { Badge } from '@/components/ui/badge'
import { cn } from '@/lib/utils'
import type { RiskLevel } from './model'

// The risk scale is the only color in the UI. Blue, not green, for "no signals": absence of evidence is not safety.
const styles: Record<RiskLevel, string> = {
  High: 'border-risk-high/40 bg-risk-high/10 text-risk-high',
  Medium: 'border-risk-medium/40 bg-risk-medium/10 text-risk-medium',
  Low: 'border-risk-low/40 bg-risk-low/10 text-risk-low',
  Undetermined: 'border-dashed border-risk-none/40 bg-risk-none/10 text-risk-none',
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
    <Badge variant="outline" className={cn(styles[value], size === 'lg' && 'px-3 py-1 text-[11px]')}>
      <span aria-hidden="true" className="size-1.5 rounded-full bg-current" />
      {labels[value]}
    </Badge>
  )
}
