import fs from 'node:fs'
import path from 'node:path'
import tailwindcss from '@tailwindcss/vite'
import { tanstackRouter } from '@tanstack/router-plugin/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// Same-origin model (D-004): the SPA dev server proxies /api and /health to Kestrel, so session
// cookies are first-party. HTTPS uses the exported ASP.NET Core dev certificate (D-005).
const certDir = path.resolve(import.meta.dirname, '../infra/certs')
const certFile = path.join(certDir, 'nexora-dev.pem')
const keyFile = path.join(certDir, 'nexora-dev.key')
const https =
  fs.existsSync(certFile) && fs.existsSync(keyFile)
    ? { cert: fs.readFileSync(certFile), key: fs.readFileSync(keyFile) }
    : undefined

const apiTarget = process.env.NEXORA_API_URL ?? 'https://localhost:5001'

export default defineConfig({
  plugins: [tanstackRouter({ target: 'react', autoCodeSplitting: true }), react(), tailwindcss()],
  resolve: {
    alias: { '@': path.resolve(import.meta.dirname, 'src') },
  },
  server: {
    port: 5173,
    strictPort: true,
    ...(https ? { https } : {}),
    proxy: {
      '/api': { target: apiTarget, changeOrigin: false, secure: false },
      '/health': { target: apiTarget, changeOrigin: false, secure: false },
    },
  },
  build: {
    outDir: 'dist',
    sourcemap: true,
  },
})
