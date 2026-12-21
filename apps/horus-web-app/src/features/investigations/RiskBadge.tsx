import { Badge } from '@/components/ui/badge'
import { cn } from '@/lib/utils'
import type { RiskLevel } from './model'

// Monochrome severity: inversion is the loudest signal, then border weight, then a dashed hairline.
const styles: Record<RiskLevel, string> = {
  High: 'border-transparent bg-foreground text-background',
  Medium: 'border-foreground text-foreground',
  Low: 'border-gray-300 text-gray-500',
  Undetermined: 'border-dashed border-gray-300 text-gray-500',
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
