import { cn } from '@/lib/utils'

/** HORUS mark. Decorative: pair it with visible text. `watching` makes it blink and look side to side (a loader). */
export function HorusEye({ className, watching = false }: { className?: string; watching?: boolean }) {
  return (
    <svg viewBox="0 0 32 32" className={cn('size-7', className)} aria-hidden="true">
      <g className={cn(watching && 'animate-eye-blink')}>
        <path d="M3 15c4-5.3 8.3-8 13-8s9 2.7 13 8c-4 5.3-8.3 8-13 8S7 20.3 3 15Z" fill="none" stroke="currentColor" strokeWidth="2" />
        <circle cx="16" cy="15" r="3.8" fill="currentColor" className={cn(watching && 'animate-eye-look')} />
      </g>
      <path d="M13 23l-2.2 6M19 23c1.2 3.2 3.4 4.4 5.6 3.4" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" />
    </svg>
  )
}
