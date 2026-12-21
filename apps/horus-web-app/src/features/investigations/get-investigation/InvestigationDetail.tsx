import { AlertCircle, Info, Loader2, Sparkles } from 'lucide-react'
import { useEffect, useState } from 'react'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { errorMessage } from '@/shared/api/http'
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
    <article className="space-y-5 p-4 sm:p-6" aria-labelledby="detail-title">
      <header className="flex flex-wrap items-start justify-between gap-4">
        <div className="min-w-0">
          <p className="text-xs uppercase tracking-wider text-muted-foreground">
            {data.channel} · {formatTime(data.createdAt)} · {data.status}
          </p>
          <h2 id="detail-title" className="mt-1 font-mono text-sm text-muted-foreground">
            Case {data.id.slice(0, 8)}
          </h2>
        </div>
        {data.status === 'Completed' && <RiskBadge level={data.riskLevel} size="lg" />}
      </header>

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
        <Alert aria-live="polite">
          <Loader2 className="animate-spin" />
          <AlertTitle>Analysing</AlertTitle>
          <AlertDescription>Running rules and the AI model. This usually takes under a minute; the page updates by itself.</AlertDescription>
        </Alert>
      )}

      {data.status === 'Failed' && (
        <Alert variant="destructive">
          <AlertCircle />
          <AlertTitle>Analysis did not complete</AlertTitle>
          <AlertDescription>{data.failureReason ?? 'Unknown error.'} The submission was saved.</AlertDescription>
        </Alert>
      )}

      <Card>
        <CardHeader>
          <CardTitle>Submitted content</CardTitle>
        </CardHeader>
        <CardContent>
          <pre className="max-h-64 overflow-auto rounded-md bg-background p-4 font-mono text-sm leading-relaxed break-words whitespace-pre-wrap ring-1 ring-border">
            {data.content}
          </pre>
        </CardContent>
      </Card>

      {data.status === 'Completed' && (
        <>
          <Card>
            <CardHeader>
              <CardTitle>Indicators</CardTitle>
              <CardDescription>{data.indicators.length} extracted</CardDescription>
            </CardHeader>
            <CardContent>
              {data.indicators.length === 0 ? (
                <p className="text-sm text-muted-foreground">No phone numbers, emails, domains or links found.</p>
              ) : (
                <Table>
                  <TableHeader>
                    <TableRow>
                      <TableHead>Type</TableHead>
                      <TableHead>Value</TableHead>
                      <TableHead>Normalized</TableHead>
                    </TableRow>
                  </TableHeader>
                  <TableBody>
                    {data.indicators.map((i) => (
                      <TableRow key={`${i.type}:${i.normalized}`}>
                        <TableCell className="text-muted-foreground">{i.type}</TableCell>
                        <TableCell className="font-mono break-all whitespace-normal">{i.value}</TableCell>
                        <TableCell className="font-mono break-all whitespace-normal text-muted-foreground">{i.normalized}</TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              )}
            </CardContent>
          </Card>

          <Card>
            <CardHeader>
              <CardTitle>Rule findings</CardTitle>
              <CardDescription>Deterministic · each cites the text that triggered it</CardDescription>
            </CardHeader>
            <CardContent>
              {data.ruleFindings.length === 0 ? (
                <p className="text-sm text-muted-foreground">No rule matched. This is not evidence that the content is legitimate.</p>
              ) : (
                <ul className="space-y-2">
                  {data.ruleFindings.map((f) => (
                    <li key={f.code + f.evidence} className="rounded-lg bg-muted p-3">
                      <div className="flex flex-wrap items-center justify-between gap-2">
                        <span className="text-sm font-medium">{f.description}</span>
                        <RiskBadge level={f.severity} />
                      </div>
                      <p className="mt-1.5 text-xs text-muted-foreground">
                        <span className="font-mono">{f.code}</span> · evidence: <q className="font-mono break-all text-primary">{f.evidence}</q>
                      </p>
                    </li>
                  ))}
                </ul>
              )}
            </CardContent>
          </Card>

          <Card className="border-dashed border-primary/40">
            <CardHeader>
              <CardTitle className="flex items-center gap-2">
                <Sparkles className="size-4 text-primary" aria-hidden="true" />
                AI assessment
              </CardTitle>
              <CardDescription>Unverified hypothesis</CardDescription>
            </CardHeader>
            <CardContent>
              {ai ? (
                <div className="space-y-3">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <span className="text-sm font-medium">{ai.category}</span>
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
                  <p className="font-mono text-xs text-muted-foreground">{ai.modelName}</p>
                </div>
              ) : (
                <p className="text-sm text-muted-foreground">{data.aiUnavailableReason ?? 'No model assessment.'}</p>
              )}
            </CardContent>
          </Card>
        </>
      )}
    </article>
  )
}
