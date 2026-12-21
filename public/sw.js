// Service worker do MediaTrackly (v3).
// Regras para a autoatualização funcionar:
// - Navegação (index.html): sempre rede primeiro; cache só como reserva offline.
// - /version.json, /sw.js e *.apk: nunca cachear — checagem e download do app precisam ser frescos.
// - Assets com hash (/assets/*): cache primeiro (o nome muda a cada build).
// - Dados do Supabase e outras origens: nunca interceptar.
const CACHE = 'mediatrackly-v3'

self.addEventListener('install', (event) => {
  event.waitUntil(
    caches
      .open(CACHE)
      .then((cache) => cache.addAll(['/manifest.webmanifest', '/icons/icon-192.png'])),
  )
  self.skipWaiting()
})

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches
      .keys()
      .then((keys) => Promise.all(keys.filter((k) => k !== CACHE).map((k) => caches.delete(k)))),
  )
  self.clients.claim()
})

self.addEventListener('fetch', (event) => {
  const { request } = event
  if (request.method !== 'GET') return
  const url = new URL(request.url)
  if (url.origin !== self.location.origin) return

  // Versão e o próprio SW: sempre da rede, sem cache.
  if (url.pathname === '/version.json' || url.pathname === '/sw.js' || url.pathname.endsWith('.apk')) {
    event.respondWith(fetch(request, { cache: 'no-store' }))
    return
  }

  // Navegação: rede primeiro (HTML novo a cada deploy), cache como reserva.
  if (request.mode === 'navigate') {
    event.respondWith(
      fetch(request)
        .then((response) => {
          const copy = response.clone()
          caches.open(CACHE).then((cache) => cache.put('/', copy))
          return response
        })
        .catch(() => caches.match('/')),
    )
    return
  }

  // Assets estáticos com hash e ícones: cache primeiro.
  event.respondWith(
    caches.match(request).then(
      (cached) =>
        cached ??
        fetch(request).then((response) => {
          if (response.ok) {
            const copy = response.clone()
            caches.open(CACHE).then((cache) => cache.put(request, copy))
          }
          return response
        }),
    ),
  )
})
