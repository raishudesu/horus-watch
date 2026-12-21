import { LogOut } from 'lucide-react'
import { useCallback, useEffect, useState } from 'react'
import { Button } from '@/components/ui/button'
import { Separator } from '@/components/ui/separator'
import { getAuthStatus } from '@/features/auth/get-auth-status/api'
import { LoginForm } from '@/features/auth/login/LoginForm'
import { CreateInvestigationForm } from '@/features/investigations/create-investigation/CreateInvestigationForm'
import { InvestigationDetail } from '@/features/investigations/get-investigation/InvestigationDetail'
import { InvestigationHistory } from '@/features/investigations/search-investigations/InvestigationHistory'
import { setToken, useAuthToken } from '@/shared/api/auth'
import { HorusEye } from '@/shared/components/HorusEye'

/** App shell: composes the slices and owns only cross-slice state (auth, selection, refresh). */
export default function App() {
  const token = useAuthToken()
  // null until XAPI answers; if it cannot be reached, assume sign-in is required.
  const [authEnabled, setAuthEnabled] = useState<boolean | null>(null)
  useEffect(() => {
    getAuthStatus()
      .then((s) => setAuthEnabled(s.enabled))
      .catch(() => setAuthEnabled(true))
  }, [])
  const signedIn = authEnabled === false || (authEnabled === true && token !== null)

  return (
    <div className="flex h-full flex-col">
      <header className="flex items-center gap-3 border-b bg-card px-4 py-3">
        <HorusEye className="text-primary" />
        <div className="flex-1">
          <h1 className="text-lg font-semibold tracking-[0.2em]">HORUS</h1>
          <p className="text-xs text-muted-foreground">See through deception. Protect what matters.</p>
        </div>
        {authEnabled && token && (
          <Button variant="ghost" size="sm" onClick={() => setToken(null)}>
            <LogOut aria-hidden="true" />
            Sign out
          </Button>
        )}
      </header>

      {authEnabled === null ? null : signedIn ? (
        <Workspace />
      ) : (
        <main className="flex flex-1 items-center justify-center p-4">
          <LoginForm />
        </main>
      )}
    </div>
  )
}

function Workspace() {
  const [selectedId, setSelectedId] = useState<string | null>(null)
  const [refreshKey, setRefreshKey] = useState(0)
  const refreshHistory = useCallback(() => setRefreshKey((n) => n + 1), [])

  return (
    <>

      <div className="flex min-h-0 flex-1 flex-col lg:flex-row">
        <aside className="flex min-h-0 flex-col gap-4 bg-card p-4 lg:w-[26rem] lg:shrink-0 lg:border-r">
          <section aria-labelledby="new-title">
            <h2 id="new-title" className="mb-3 font-semibold">New investigation</h2>
            <CreateInvestigationForm
              onCreated={(id) => {
                setSelectedId(id)
                refreshHistory()
              }}
            />
          </section>
          <Separator />
          <InvestigationHistory selectedId={selectedId} onSelect={setSelectedId} refreshKey={refreshKey} />
        </aside>

        <main className="min-h-0 flex-1 overflow-y-auto">
          {selectedId ? (
            <InvestigationDetail key={selectedId} id={selectedId} onSettled={refreshHistory} />
          ) : (
            <div className="flex h-full flex-col items-center justify-center gap-3 p-8 text-center text-muted-foreground">
              <HorusEye className="size-12 text-primary/60" />
              <p className="max-w-sm text-sm">Submit a suspicious SMS, email or link, or pick a past investigation to review its evidence.</p>
            </div>
          )}
        </main>
      </div>
    </>
  )
}
