import { AlertCircle, Download as DownloadIcon, Trash2, X } from 'lucide-react'
import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Skeleton } from '@/components/ui/skeleton'
import { errorMessage } from '@/shared/api/http'
import { formatBytes } from '@/shared/lib/format'
import type { Download } from '../model'
import { getModels, type ModelInfo, type Models } from './api'

type DownloadEvent = Download & { tag: string }

interface Props {
  onDownload: (tag: string) => Promise<void>
  onCancelDownload: (tag: string) => Promise<void>
  onActivate: (tag: string) => Promise<void>
  onRemove: (tag: string) => Promise<void>
  /** Download progress stream; returns the unsubscribe function. */
  subscribeDownloads: (onEvent: (e: DownloadEvent) => void, onConnected: () => void) => () => void
}

/**
 * Model settings: the machine's specs and the suggestion they lead to, every catalog and installed model,
 * live download progress, and the actions to download, switch to and remove models.
 * Mounted only while its drawer is open, so it follows the download stream only then.
 */
export function ModelSettings({ onDownload, onCancelDownload, onActivate, onRemove, subscribeDownloads }: Props) {
  const [data, setData] = useState<Models | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [actionError, setActionError] = useState<string | null>(null)
  // Live progress by tag, newer than the last load. Failures and cancellations stay until the next download of that tag.
  const [live, setLive] = useState<Record<string, Download>>({})
  const [busy, setBusy] = useState<string | null>(null)
  const [confirmRemove, setConfirmRemove] = useState<string | null>(null)
  const [customTag, setCustomTag] = useState('')

  const load = useCallback(
    () =>
      getModels()
        .then((d) => {
          setData(d)
          setLoadError(null)
          setLive((prev) => Object.fromEntries(Object.entries(prev).filter(([, p]) => p.state === 'Failed' || p.state === 'Cancelled')))
        })
        .catch((e) => setLoadError(errorMessage(e, 'Could not load models.'))),
    [],
  )

  // Load now (the stream may be down), and again on every stream (re)connect to catch missed events.
  useEffect(() => {
    void load()
    return subscribeDownloads((e) => {
      setLive((prev) => ({ ...prev, [e.tag]: e }))
      if (e.state !== 'Downloading') void load()
    }, load)
  }, [subscribeDownloads, load])

  // The Cancelled event (or a reload) settles the row; no reload needed here.
  const cancel = async (tag: string) => {
    setActionError(null)
    try {
      await onCancelDownload(tag)
    } catch (e) {
      setActionError(errorMessage(e, 'Could not cancel the download.'))
    }
  }

  const run = async (tag: string, action: (tag: string) => Promise<void>) => {
    setBusy(tag)
    setActionError(null)
    setConfirmRemove(null)
    try {
      await action(tag)
    } catch (e) {
      setActionError(errorMessage(e, 'The action failed.'))
      // Drop the optimistic "starting" row here: the reload below fails too when XAPI is down.
      setLive((prev) => Object.fromEntries(Object.entries(prev).filter(([t]) => t !== tag)))
    } finally {
      await load()
      setBusy(null)
    }
  }

  const download = (tag: string) => {
    // A new attempt replaces an earlier failure.
    setLive((prev) => ({ ...prev, [tag]: { state: 'Downloading', status: 'starting', completedBytes: 0, totalBytes: 0, error: null } }))
    return run(tag, onDownload)
  }

  const submitCustom = (e: FormEvent) => {
    e.preventDefault()
    if (customTag.trim()) void download(customTag.trim()).then(() => setCustomTag(''))
  }

  if (loadError && !data)
    return (
      <Alert variant="destructive">
        <AlertCircle />
        <AlertDescription>{loadError}</AlertDescription>
      </Alert>
    )

  if (!data)
    return (
      <div className="space-y-4" aria-label="Loading models">
        <Skeleton className="h-10 w-1/2" />
        <Skeleton className="h-40 w-full" />
      </div>
    )

  const activeMissing = data.runtimeAvailable && data.models.some((m) => m.active && !m.installed)
  const known = new Set(data.models.map((m) => m.tag))
  // Downloads started from the custom field that the last load did not list yet (or that failed).
  const extra: ModelInfo[] = Object.keys(live)
    .filter((tag) => !known.has(tag))
    .map((tag) => ({
      tag,
      description: null,
      downloadBytes: null,
      minMemoryBytes: null,
      fitsThisMachine: null,
      installed: false,
      sizeBytes: null,
      active: false,
      suggested: false,
      download: null,
    }))

  return (
    <div className="stagger space-y-8">
      <header className="space-y-1">
        <h2 className="font-pixel text-2xl leading-none">ai model</h2>
        <p className="micro-label">
          Model host · {formatBytes(data.specs.memoryBytes)} memory · {data.specs.cpuCores} cores · CPU assumed
        </p>
      </header>

      {!data.runtimeAvailable && (
        <Alert variant="destructive">
          <AlertCircle />
          <AlertTitle>Model runtime unreachable</AlertTitle>
          <AlertDescription>Downloads and removal are unavailable. Analyses run on rules only until it is back.</AlertDescription>
        </Alert>
      )}

      {activeMissing && (
        <Alert variant="destructive">
          <AlertCircle />
          <AlertTitle>Model in use is not downloaded</AlertTitle>
          <AlertDescription>Analyses run on rules only until {data.activeModel} is downloaded or you switch to a downloaded model.</AlertDescription>
        </Alert>
      )}

      {actionError && (
        <Alert variant="destructive">
          <AlertCircle />
          <AlertDescription>{actionError}</AlertDescription>
        </Alert>
      )}

      <section aria-labelledby="suggestion-title" className="space-y-2 border-t pt-5">
        <h3 id="suggestion-title" className="section-label">01 — suggestion</h3>
        <p className="text-sm">
          For this machine: <span className="font-mono text-[13px]">{data.suggestedModel}</span>
          {data.suggestedModel === data.activeModel ? ' — already in use.' : ' — download or switch to it below.'}
        </p>
        <p className="text-sm text-muted-foreground">
          The largest model that fits the memory and cores above. Larger models judge better but analyse slower on CPU.
        </p>
      </section>

      <section aria-labelledby="models-title" className="space-y-2 border-t pt-5">
        <div className="flex items-baseline justify-between">
          <h3 id="models-title" className="section-label">02 — models</h3>
          <span className="micro-label">in use: {data.activeModel}</span>
        </div>
        <ul className="divide-y">
          {[...data.models, ...extra].map((m) => (
            <ModelRow
              key={m.tag}
              model={m}
              progress={live[m.tag] ?? m.download}
              disabled={busy !== null || !data.runtimeAvailable}
              busy={busy === m.tag}
              confirming={confirmRemove === m.tag}
              onDownload={() => download(m.tag)}
              onCancelDownload={() => cancel(m.tag)}
              onActivate={() => run(m.tag, onActivate)}
              onAskRemove={() => setConfirmRemove(m.tag)}
              onCancelRemove={() => setConfirmRemove(null)}
              onRemove={() => run(m.tag, onRemove)}
            />
          ))}
        </ul>
      </section>

      <section aria-labelledby="other-title" className="space-y-3 border-t pt-5">
        <h3 id="other-title" className="section-label">03 — other model</h3>
        <form onSubmit={submitCustom} className="flex gap-2">
          <Label htmlFor="custom-tag" className="sr-only">Ollama model name</Label>
          <Input
            id="custom-tag"
            value={customTag}
            onChange={(e) => setCustomTag(e.target.value)}
            placeholder="e.g. mistral:7b"
            autoComplete="off"
            spellCheck={false}
            disabled={!data.runtimeAvailable}
          />
          <Button type="submit" variant="outline" disabled={!customTag.trim() || busy !== null || !data.runtimeAvailable}>
            <DownloadIcon aria-hidden="true" />
            Download
          </Button>
        </form>
        <p className="text-sm text-muted-foreground">
          Any model from the Ollama library. Models outside the list above are not tested with HORUS and may not follow its answer format.
        </p>
      </section>
    </div>
  )
}

interface RowProps {
  model: ModelInfo
  progress: Download | null | undefined
  disabled: boolean
  busy: boolean
  confirming: boolean
  onDownload: () => void
  onCancelDownload: () => void
  onActivate: () => void
  onAskRemove: () => void
  onCancelRemove: () => void
  onRemove: () => void
}

function ModelRow({ model: m, progress, disabled, busy, confirming, onDownload, onCancelDownload, onActivate, onAskRemove, onCancelRemove, onRemove }: RowProps) {
  const downloading = progress?.state === 'Downloading'
  const meta = [
    m.installed && m.sizeBytes !== null ? `${formatBytes(m.sizeBytes)} on disk` : null,
    !m.installed && m.downloadBytes !== null ? `~${formatBytes(m.downloadBytes)} download` : null,
    m.minMemoryBytes !== null ? `needs ${formatBytes(m.minMemoryBytes)} memory` : null,
    m.fitsThisMachine === false ? 'too large for this machine' : null,
  ].filter(Boolean)

  return (
    <li className="space-y-2 py-4 first:pt-2">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="min-w-0 space-y-1">
          <div className="flex flex-wrap items-center gap-2">
            <span className="font-mono text-[13px] break-all">{m.tag}</span>
            {m.active && <Badge>In use</Badge>}
            {m.suggested && <Badge variant="outline">Suggested</Badge>}
            {m.installed && !m.active && <Badge variant="secondary">Downloaded</Badge>}
          </div>
          {m.description && <p className="text-sm text-muted-foreground">{m.description}</p>}
          {meta.length > 0 && <p className="micro-label">{meta.join(' · ')}</p>}
        </div>

        {downloading && (
          <Button size="sm" variant="ghost" onClick={onCancelDownload} aria-label={`Cancel download of ${m.tag}`}>
            <X aria-hidden="true" />
            Cancel
          </Button>
        )}

        {!downloading && !(m.active && m.installed) && (
          <div className="flex shrink-0 gap-2">
            {m.installed ? (
              confirming ? (
                <>
                  <Button size="sm" variant="outline" onClick={onRemove} disabled={disabled}>
                    Confirm remove
                  </Button>
                  <Button size="sm" variant="ghost" onClick={onCancelRemove}>
                    Cancel
                  </Button>
                </>
              ) : (
                <>
                  <Button size="sm" variant="outline" onClick={onActivate} disabled={disabled}>
                    {busy ? 'Working…' : 'Use'}
                  </Button>
                  <Button size="sm" variant="ghost" onClick={onAskRemove} disabled={disabled} aria-label={`Remove ${m.tag}`}>
                    <Trash2 aria-hidden="true" />
                    Remove
                  </Button>
                </>
              )
            ) : (
              <Button size="sm" variant="outline" onClick={onDownload} disabled={disabled}>
                <DownloadIcon aria-hidden="true" />
                {progress?.state === 'Failed' ? 'Retry' : progress?.state === 'Cancelled' ? 'Resume' : 'Download'}
              </Button>
            )}
          </div>
        )}
      </div>

      {confirming && <p className="text-sm text-muted-foreground">Removes the model files from the model host. You can download it again later.</p>}
      {downloading && <Progress tag={m.tag} progress={progress} />}
      {progress?.state === 'Cancelled' && (
        <p className="text-sm text-muted-foreground">
          Download cancelled at {progress.totalBytes > 0 ? `${formatBytes(progress.completedBytes)} of ${formatBytes(progress.totalBytes)}` : 'the start'}. Downloading again resumes from there.
        </p>
      )}
      {progress?.state === 'Failed' && (
        <p className="flex items-center gap-1.5 text-sm text-destructive">
          <AlertCircle className="size-4 shrink-0" aria-hidden="true" />
          Download failed: {progress.error ?? 'unknown error'}
        </p>
      )}
    </li>
  )
}

function Progress({ tag, progress }: { tag: string; progress: Download }) {
  const { completedBytes, totalBytes, status } = progress
  const percent = totalBytes > 0 ? Math.floor((completedBytes / totalBytes) * 100) : null
  return (
    <div className="space-y-1.5">
      <div
        role="progressbar"
        aria-label={`Downloading ${tag}`}
        aria-valuemin={0}
        aria-valuemax={100}
        aria-valuenow={percent ?? undefined}
        className="h-1 overflow-hidden rounded-full bg-gray-200"
      >
        <div
          className={percent === null ? 'animate-status h-full w-full bg-gray-400' : 'h-full bg-foreground transition-[width] duration-300'}
          style={percent === null ? undefined : { width: `${percent}%` }}
        />
      </div>
      <p className="micro-label">
        {status}
        {totalBytes > 0 && ` · ${formatBytes(completedBytes)} / ${formatBytes(totalBytes)} · ${percent}%`}
      </p>
    </div>
  )
}
