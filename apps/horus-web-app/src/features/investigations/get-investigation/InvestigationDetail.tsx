import { AlertCircle, Info, Sparkles } from 'lucide-react'
import { useEffect, useState } from 'react'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { errorMessage } from '@/shared/api/http'
import { HorusEye } from '@/shared/components/HorusEye'
import { formatTime } from '@/shared/lib/format'
import { RiskBadge } from '../RiskBadge'
import { getInvestigation, type Investigation } from './api'

const pollMs = 2000

/**
 * Remount per id (key={id}) so state starts empty for each investigation.
 * Polls while the background analysis is Pending; onSettled fires once it finishes so the history can refresh.
 */
export function InvestigationDetail({ id, onSettled }: { id: string; onSettled?: () => void }) {
  const [data, setData] = useState<Investigation | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    let cancelled = false
    let timer: ReturnType<typeof setTimeout> | undefined
    let sawPending = false
    const load = () =>
      getInvestigation(id)
        .then((d) => {
          if (cancelled) return
          setData(d)
          if (d.status === 'Pending') {
            sawPending = true
            timer = setTimeout(load, pollMs)
          } else if (sawPending) onSettled?.()
        })
        .catch((e) => !cancelled && setError(errorMessage(e, 'Could not load investigation.')))
    load()
    return () => {
      cancelled = true
      clearTimeout(timer)
    }
  }, [id, onSettled])

  if (error)
    return (
      <div className="p-6">
        <Alert variant="destructive">
          <AlertCircle />
          <AlertDescription>{error}</AlertDescription>
        </Alert>
      </div>
    )

  if (!data)
    return (
      <div className="space-y-4 p-6" aria-live="polite" aria-label="Loading investigation">
        <Skeleton className="h-10 w-1/2" />
        <Skeleton className="h-24 w-full" />
        <Skeleton className="h-40 w-full" />
      </div>
    )

  const ai = data.aiAssessment
  return (
    <article className="stagger mx-auto max-w-2xl space-y-10 p-4 sm:p-8" aria-labelledby="detail-title">
      <header className="flex flex-wrap items-end justify-between gap-4">
        <div className="min-w-0">
          <p className="micro-label">
            {data.channel} · {formatTime(data.createdAt)} · {data.status}
          </p>
          <h2 id="detail-title" className="mt-2 font-pixel text-5xl leading-none">
            case <span className="text-gray-400">{data.id.slice(0, 8)}</span>
          </h2>
        </div>
        {data.status === 'Completed' && <RiskBadge level={data.riskLevel} size="lg" />}
      </header>

      <div className="space-y-3">
        <Alert>
          <Info />
          <AlertDescription>
            <p>
              Risk reflects the evidence below. <strong className="text-foreground">“No signals found” does not mean safe</strong>: new
              scams often have no prior reports. Rule findings are deterministic; the AI section is a hypothesis to verify.
            </p>
          </AlertDescription>
        </Alert>

        {data.status === 'Pending' && (
          <div role="status" className="flex items-center gap-4 rounded-lg border bg-card px-4 py-3 text-sm">
            <HorusEye watching className="size-10 shrink-0" />
            <div>
              <p className="font-medium">Analysing</p>
              <p className="text-muted-foreground">Running rules and the AI model. This usually takes under a minute; the page updates by itself.</p>
            </div>
          </div>
        )}

        {data.status === 'Failed' && (
          <Alert variant="destructive">
            <AlertCircle />
            <AlertTitle>Analysis did not complete</AlertTitle>
            <AlertDescription>{data.failureReason ?? 'Unknown error.'} The submission was saved.</AlertDescription>
          </Alert>
        )}
      </div>

      <Section n="01" title="submitted content">
        <pre className="max-h-64 overflow-auto rounded-lg border bg-gray-50 p-4 font-mono text-[13px] leading-relaxed break-words whitespace-pre-wrap">
          {data.content}
        </pre>
      </Section>

      {data.status === 'Completed' && (
        <>
          <Section n="02" title="indicators" meta={`${data.indicators.length} extracted`}>
            {data.indicators.length === 0 ? (
              <p className="text-sm text-muted-foreground">No phone numbers, emails, domains or links found.</p>
            ) : (
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead className="micro-label">Type</TableHead>
                    <TableHead className="micro-label">Value</TableHead>
                    <TableHead className="micro-label">Normalized</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {data.indicators.map((i) => (
                    <TableRow key={`${i.type}:${i.normalized}`}>
                      <TableCell className="text-muted-foreground">{i.type}</TableCell>
                      <TableCell className="font-mono text-[13px] break-all whitespace-normal">{i.value}</TableCell>
                      <TableCell className="font-mono text-[13px] break-all whitespace-normal text-muted-foreground">{i.normalized}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            )}
          </Section>

          <Section n="03" title="rule findings" meta="Deterministic · each cites its trigger">
            {data.ruleFindings.length === 0 ? (
              <p className="text-sm text-muted-foreground">No rule matched. This is not evidence that the content is legitimate.</p>
            ) : (
              <ul className="divide-y">
                {data.ruleFindings.map((f) => (
                  <li key={f.code + f.evidence} className="py-3 first:pt-0 last:pb-0">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <span className="text-sm font-medium">{f.description}</span>
                      <RiskBadge level={f.severity} />
                    </div>
                    <p className="mt-1.5 text-xs text-muted-foreground">
                      <span className="font-mono">{f.code}</span> · evidence:{' '}
                      <q className="font-mono break-all text-foreground underline decoration-foreground/25 underline-offset-2">{f.evidence}</q>
                    </p>
                  </li>
                ))}
              </ul>
            )}
          </Section>

          <Section n="04" title="ai assessment" meta="Unverified hypothesis">
            {/* Dashed frame: the one section that is a guess, not evidence. */}
            <div className="rounded-xl border border-dashed border-gray-300 p-5">
              {ai ? (
                <div className="space-y-3">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <span className="flex items-center gap-2 text-sm font-medium">
                      <Sparkles className="size-4" aria-hidden="true" />
                      {ai.category}
                    </span>
                    <RiskBadge level={ai.riskLevel} />
                  </div>
                  <p className="text-sm leading-relaxed">{ai.summary}</p>
                  {ai.tactics.length > 0 && (
                    <ul className="flex flex-wrap gap-1.5" aria-label="Tactics">
                      {ai.tactics.map((t) => (
                        <li key={t}>
                          <Badge variant="secondary">{t}</Badge>
                        </li>
                      ))}
                    </ul>
                  )}
                  <p className="micro-label">{ai.modelName}</p>
                </div>
              ) : (
                <p className="text-sm text-muted-foreground">{data.aiUnavailableReason ?? 'No model assessment.'}</p>
              )}
            </div>
          </Section>
        </>
      )}
    </article>
  )
}

/** Numbered section separated by a hairline: "01 — indicators". */
function Section({ n, title, meta, children }: { n: string; title: string; meta?: string; children: React.ReactNode }) {
  const id = `section-${n}`
  return (
    <section aria-labelledby={id} className="border-t pt-5">
      <div className="mb-4 flex items-baseline justify-between gap-4">
        <h3 id={id} className="section-label">
          {n} — {title}
        </h3>
        {meta && <span className="micro-label">{meta}</span>}
      </div>
      {children}
    </section>
  )
}
