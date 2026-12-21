import { useState } from 'react'
import { Separator } from '@/components/ui/separator'
import { CreateInvestigationForm } from '@/features/investigations/create-investigation/CreateInvestigationForm'
import { InvestigationDetail } from '@/features/investigations/get-investigation/InvestigationDetail'
import { InvestigationHistory } from '@/features/investigations/search-investigations/InvestigationHistory'
import { HorusEye } from '@/shared/components/HorusEye'

/** App shell: composes the slices and owns only cross-slice state (selection, refresh). */
export default function App() {
  const [selectedId, setSelectedId] = useState<string | null>(null)
  const [refreshKey, setRefreshKey] = useState(0)

  return (
    <div className="flex h-full flex-col">
      <header className="flex items-center gap-3 border-b bg-card px-4 py-3">
        <HorusEye className="text-primary" />
        <div>
          <h1 className="text-lg font-semibold tracking-[0.2em]">HORUS</h1>
          <p className="text-xs text-muted-foreground">See through deception. Protect what matters.</p>
        </div>
      </header>

      <div className="flex min-h-0 flex-1 flex-col lg:flex-row">
        <aside className="flex min-h-0 flex-col gap-4 bg-card p-4 lg:w-[26rem] lg:shrink-0 lg:border-r">
          <section aria-labelledby="new-title">
            <h2 id="new-title" className="mb-3 font-semibold">New investigation</h2>
            <CreateInvestigationForm
              onCreated={(id) => {
                setSelectedId(id)
                setRefreshKey((n) => n + 1)
              }}
            />
          </section>
          <Separator />
          <InvestigationHistory selectedId={selectedId} onSelect={setSelectedId} refreshKey={refreshKey} />
        </aside>

        <main className="min-h-0 flex-1 overflow-y-auto">
          {selectedId ? (
            <InvestigationDetail key={selectedId} id={selectedId} />
          ) : (
            <div className="flex h-full flex-col items-center justify-center gap-3 p-8 text-center text-muted-foreground">
              <HorusEye className="size-12 text-primary/60" />
              <p className="max-w-sm text-sm">Submit a suspicious SMS, email or link, or pick a past investigation to review its evidence.</p>
            </div>
          )}
        </main>
      </div>
    </div>
  )
}
