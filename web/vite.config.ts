import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

// In development the page and the Api share one origin through this proxy, so the Api needs no CORS.
// The address is the Api "http" profile (src/XAgent.Api/Properties/launchSettings.json).
const api = 'http://localhost:5192'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],
  server: {
    proxy: {
      '/api': api,
      '/health': api,
    },
  },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
  },
})
