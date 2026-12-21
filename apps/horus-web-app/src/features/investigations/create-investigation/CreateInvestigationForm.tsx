import { AlertCircle, Loader2 } from 'lucide-react'
import { useState } from 'react'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Label } from '@/components/ui/label'
import { Textarea } from '@/components/ui/textarea'
import { ToggleGroup, ToggleGroupItem } from '@/components/ui/toggle-group'
import { errorMessage } from '@/shared/api/http'
import type { Channel } from '../model'
import { createInvestigation } from './api'

const channels: { value: Channel; label: string; placeholder: string }[] = [
  { value: 'Sms', label: 'SMS', placeholder: 'Paste the full text message, including sender name or number…' },
  { value: 'Email', label: 'Email', placeholder: 'Paste the email body, sender and any links…' },
  { value: 'Url', label: 'URL', placeholder: 'Paste the suspicious link…' },
]

const maxLength = 20_000

export function CreateInvestigationForm({ onCreated }: { onCreated: (id: string) => void }) {
  const [channel, setChannel] = useState<Channel>('Sms')
  const [content, setContent] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function submit(event: React.FormEvent) {
    event.preventDefault()
    if (!content.trim()) {
      setError('Paste the content you want to investigate.')
      return
    }
    setBusy(true)
    setError(null)
    try {
      const created = await createInvestigation(channel, content)
      setContent('')
      onCreated(created.id)
    } catch (e) {
      setError(errorMessage(e, 'Submission failed.'))
    } finally {
      setBusy(false)
    }
  }

  const active = channels.find((c) => c.value === channel)!

  return (
    <form onSubmit={submit} className="space-y-4" noValidate>
      <div className="space-y-2">
        <Label id="channel-label">Channel</Label>
        <ToggleGroup
          type="single"
          variant="outline"
          value={channel}
          // Radix allows deselecting; a channel is always required.
          onValueChange={(v) => v && setChannel(v as Channel)}
          aria-labelledby="channel-label"
          className="w-full"
        >
          {channels.map((c) => (
            <ToggleGroupItem
              key={c.value}
              value={c.value}
              className="flex-1 data-[state=on]:bg-primary data-[state=on]:text-primary-foreground"
            >
              {c.label}
            </ToggleGroupItem>
          ))}
        </ToggleGroup>
      </div>

      <div className="space-y-2">
        <Label htmlFor="content">Suspicious content</Label>
        <Textarea
          id="content"
          value={content}
          onChange={(e) => setContent(e.target.value)}
          maxLength={maxLength}
          rows={channel === 'Url' ? 2 : 6}
          placeholder={active.placeholder}
          aria-invalid={error ? true : undefined}
          aria-describedby="content-help"
          className="resize-y font-mono text-sm leading-relaxed"
        />
        <p id="content-help" className="text-xs text-muted-foreground">
          Treated as private evidence. Do not include passwords or OTPs you still use.
        </p>
      </div>

      {error && (
        <Alert variant="destructive">
          <AlertCircle />
          <AlertDescription>{error}</AlertDescription>
        </Alert>
      )}

      <Button type="submit" disabled={busy} className="h-11 w-full font-semibold">
        {busy && <Loader2 className="animate-spin" aria-hidden="true" />}
        {busy ? 'Investigating…' : 'Investigate'}
      </Button>
    </form>
  )
}
