import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'
import { VitePWA } from 'vite-plugin-pwa'

export default defineConfig({
  plugins: [
    react(),
    tailwindcss(),
    VitePWA({
      // 'prompt' rather than 'autoUpdate': this app moves money, so a
      // silent background swap of the app shell mid-session (which
      // autoUpdate does on the next navigation) risks a stale open tab
      // suddenly talking to JS that doesn't match what the user is
      // looking at. registerSW.ts below listens for the update and shows
      // an explicit "new version available" toast instead.
      registerType: 'prompt',
      includeAssets: ['favicon.svg', 'apple-touch-icon.png'],
      manifest: {
        id: '/',
        name: 'جمعية | إدارة الجمعيات المالية',
        short_name: 'جمعية',
        description: 'إدارة الجمعيات المالية (ROSCA): الأعضاء، الأقساط، التحصيل، والصرفيات.',
        lang: 'ar',
        dir: 'rtl',
        start_url: '/',
        scope: '/',
        display: 'standalone',
        // Matches <meta name="theme-color"> in index.html and the
        // dark-teal brand color used across the SVG icons.
        theme_color: '#0E3B34',
        background_color: '#F7F3E8',
        icons: [
          { src: '/icon-192.png', sizes: '192x192', type: 'image/png', purpose: 'any' },
          { src: '/icon-512.png', sizes: '512x512', type: 'image/png', purpose: 'any' },
          { src: '/maskable-icon-512.png', sizes: '512x512', type: 'image/png', purpose: 'maskable' },
        ],
      },
      workbox: {
        // Precache only the app shell (JS/CSS/HTML/fonts/icons) so the
        // UI loads instantly and stays usable offline for navigation.
        // Deliberately NOT caching /api/** responses here (no
        // runtimeCaching entry is added for the API): this app displays
        // account balances, installment status, and payout state - all
        // of it needs to always reflect the server's current truth.
        // A cached "balance" or "installment paid" screen served while
        // offline (or from a stale cache when back online) could show a
        // member data that's actually wrong, which is worse for a money
        // app than simply failing the request and showing an error.
        globPatterns: ['**/*.{js,css,html,svg,png,woff2}'],
        navigateFallbackDenylist: [/^\/api\//],
        // push-notifications.js (served as-is from public/, not bundled)
        // adds this app's own `push`/`notificationclick` listeners on
        // top of the Workbox-generated service worker - see that file's
        // own comment for why a plain importScripts rather than
        // switching this plugin to the injectManifest strategy.
        importScripts: ['/push-notifications.js'],
      },
      devOptions: {
        // Service worker is disabled in `npm run dev` by default in this
        // plugin anyway, but this makes that explicit: PWA behavior is
        // only meaningful to test against a production build
        // (`npm run build && npm run preview`), since Vite's dev-mode
        // module graph doesn't map cleanly onto a precache manifest.
        enabled: false,
      },
    }),
  ],
  server: {
    port: 5173,
  },
})
