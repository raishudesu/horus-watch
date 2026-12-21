import { LogOut } from 'lucide-react'
import { useCallback, useEffect, useState } from 'react'
import { Button } from '@/components/ui/button'
import { getAuthStatus } from '@/features/auth/get-auth-status/api'
import { LoginForm } from '@/features/auth/login/LoginForm'
import { CreateInvestigationForm } from '@/features/investigations/create-investigation/CreateInvestigationForm'
import { InvestigationDetail } from '@/features/investigations/get-investigation/InvestigationDetail'
import { InvestigationHistory } from '@/features/investigations/search-investigations/InvestigationHistory'
import { setToken, useAuthToken } from '@/shared/api/auth'
import { HorusEye } from '@/shared/components/HorusEye'
import { ThemeToggle } from '@/shared/components/ThemeToggle'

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
      <header className="flex items-center gap-3 border-b bg-background/90 px-4 py-3 backdrop-blur lg:px-6">
        <HorusEye className="size-6" />
        <div className="flex flex-1 flex-wrap items-baseline gap-x-3">
          <h1 className="font-pixel text-2xl leading-none">horus</h1>
          <p className="micro-label hidden sm:block">See through deception. Protect what matters.</p>
        </div>
        <ThemeToggle />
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
        <aside className="flex min-h-0 flex-col gap-6 border-b p-4 lg:w-[26rem] lg:shrink-0 lg:border-r lg:border-b-0 lg:p-6">
          <section aria-labelledby="new-title">
            <h2 id="new-title" className="section-label mb-4">01 — new investigation</h2>
            <CreateInvestigationForm
              onCreated={(id) => {
                setSelectedId(id)
                refreshHistory()
              }}
            />
          </section>
          <InvestigationHistory selectedId={selectedId} onSelect={setSelectedId} refreshKey={refreshKey} />
        </aside>

        <main className="min-h-0 flex-1 overflow-y-auto">
          {selectedId ? (
            <InvestigationDetail key={selectedId} id={selectedId} onSettled={refreshHistory} />
          ) : (
            <div className="relative flex h-full flex-col items-center justify-center gap-4 p-8 text-center">
              <div aria-hidden="true" className="halftone absolute inset-x-0 top-1/2 mx-auto h-72 max-w-xl -translate-y-1/2 opacity-40" />
              <HorusEye className="relative size-12" />
              <p className="relative max-w-sm text-sm text-muted-foreground">
                Submit a suspicious SMS, email or link, or pick a past investigation to review its evidence.
              </p>
            </div>
          )}
        </main>
      </div>
    </>
  )
}
