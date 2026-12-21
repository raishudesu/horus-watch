import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { fileURLToPath } from 'node:url'
import { defineConfig, loadEnv } from 'vite'

// VITE_ variables are baked in at build time, so a missing or invalid API URL must fail the build.
function requireApiBaseUrl(mode: string): void {
  const value = loadEnv(mode, process.cwd(), 'VITE_').VITE_HORUS_API_BASE_URL
  let ok = false
  try {
    ok = ['http:', 'https:'].includes(new URL(value ?? '').protocol)
  } catch {
    ok = false
  }
  if (!ok) {
    throw new Error(`VITE_HORUS_API_BASE_URL must be an absolute http(s) URL (got: ${JSON.stringify(value)})`)
  }
}

export default defineConfig(({ mode }) => {
  requireApiBaseUrl(mode)
  return {
    plugins: [react(), tailwindcss()],
    resolve: { alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) } },
  }
})
