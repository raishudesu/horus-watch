import { Cpu, LogOut } from 'lucide-react'
import { useCallback, useEffect, useRef, useState } from 'react'
import { Button } from '@/components/ui/button'
import { Drawer, DrawerContent, DrawerTitle, DrawerTrigger } from '@/components/ui/drawer'
import { getAuthStatus } from '@/features/auth/get-auth-status/api'
import { LoginForm } from '@/features/auth/login/LoginForm'
import { CreateInvestigationForm } from '@/features/investigations/create-investigation/CreateInvestigationForm'
import { InvestigationDetail } from '@/features/investigations/get-investigation/InvestigationDetail'
import { InvestigationHistory } from '@/features/investigations/search-investigations/InvestigationHistory'
import { subscribeInvestigations } from '@/features/investigations/subscribe-investigations/api'
import { cancelDownload } from '@/features/models/cancel-download/api'
import { deleteModel } from '@/features/models/delete-model/api'
import { downloadModel } from '@/features/models/download-model/api'
import { ModelSettings } from '@/features/models/get-models/ModelSettings'
import { setActiveModel } from '@/features/models/set-active-model/api'
import { subscribeModelDownloads } from '@/features/models/subscribe-model-downloads/api'
import { setToken, useAuthToken } from '@/shared/api/auth'
import { HorusEye } from '@/shared/components/HorusEye'
import { ThemeToggle } from '@/shared/components/ThemeToggle'
import { useMediaQuery } from '@/shared/lib/use-media-query'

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
        {signedIn && <ModelDrawer />}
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

/** Header button opening the model settings in a side drawer. The settings mount only while it is open. */
function ModelDrawer() {
  return (
    <Drawer swipeDirection="right">
      <DrawerTrigger render={<Button variant="ghost" size="sm" />}>
        <Cpu aria-hidden="true" />
        <span className="hidden sm:inline">Model</span>
        <span className="sr-only sm:hidden">AI model settings</span>
      </DrawerTrigger>
      <DrawerContent className="inset-y-0 h-dvh w-full max-w-md">
        <DrawerTitle className="sr-only">AI model settings</DrawerTitle>
        <div className="min-h-0 flex-1 overflow-y-auto p-4 sm:p-6">
          <ModelSettings
            onDownload={downloadModel}
            onCancelDownload={cancelDownload}
            onActivate={setActiveModel}
            onRemove={deleteModel}
            subscribeDownloads={subscribeModelDownloads}
          />
        </div>
      </DrawerContent>
    </Drawer>
  )
}

function Workspace() {
  const [selectedId, setSelectedId] = useState<string | null>(null)
  const [drawerOpen, setDrawerOpen] = useState(false)
  // Latest open state for onOpenChangeComplete: a pick during the close animation must not be cleared.
  const drawerOpenRef = useRef(false)
  const openDrawer = useCallback((open: boolean) => {
    drawerOpenRef.current = open
    setDrawerOpen(open)
  }, [])
  const select = useCallback(
    (id: string) => {
      setSelectedId(id)
      openDrawer(true)
    },
    [openDrawer],
  )
  const [refreshKey, setRefreshKey] = useState(0)
  const refresh = useCallback(() => setRefreshKey((n) => n + 1), [])
  // Live updates instead of polling: re-read history and the open detail whenever an analysis settles,
  // and on every (re)connect, since events sent while disconnected are lost.
  useEffect(() => subscribeInvestigations(refresh, refresh), [refresh])
  // Matches Tailwind's lg breakpoint, where the detail pane sits beside the sidebar.
  const wide = useMediaQuery('(min-width: 1024px)')

  return (
    <div className="flex min-h-0 flex-1 flex-col lg:flex-row">
      <aside className="flex min-h-0 flex-1 flex-col gap-6 p-4 lg:w-[26rem] lg:flex-none lg:shrink-0 lg:border-r lg:p-6">
        <section aria-labelledby="new-title">
          <h2 id="new-title" className="section-label mb-4">01 — new investigation</h2>
          <CreateInvestigationForm
            onCreated={(id) => {
              select(id)
              refresh()
            }}
          />
        </section>
        <InvestigationHistory selectedId={selectedId} onSelect={select} refreshKey={refreshKey} />
      </aside>

      {wide ? (
        <main className="min-h-0 flex-1 overflow-y-auto">
          {selectedId ? (
            <InvestigationDetail key={selectedId} id={selectedId} reloadKey={refreshKey} />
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
      ) : (
        // Below lg the sidebar fills the screen and the selected investigation opens in a bottom drawer.
        // The selection clears only after the close animation, so the content does not vanish mid-slide.
        <Drawer
          showSwipeHandle
          open={drawerOpen}
          onOpenChange={openDrawer}
          onOpenChangeComplete={(open) => !open && !drawerOpenRef.current && setSelectedId(null)}
        >
          <DrawerContent>
            <DrawerTitle className="sr-only">Investigation</DrawerTitle>
            <div className="min-h-0 flex-1 overflow-y-auto">
              {selectedId && <InvestigationDetail key={selectedId} id={selectedId} reloadKey={refreshKey} />}
            </div>
          </DrawerContent>
        </Drawer>
      )}
    </div>
  )
}
