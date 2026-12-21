// Versão embutida neste build. A versão publicada fica em /version.json
// (public/version.json), servido junto com o app. O botão "Atualizar" em
// Configurações compara as duas e, se houver versão nova, limpa caches e
// service workers e recarrega — funciona no navegador, no PWA instalado e
// no APK (WebView que carrega o site publicado).
export const APP_VERSION = '1.1.0'

export const APK_RELEASE_URL = 'https://github.com/Sllinter/mediahubly/releases/latest'

export interface PublishedVersion {
  version: string
  notes?: string
}

/** Compara versões "x.y.z": retorna >0 se a > b, <0 se a < b, 0 se iguais. */
export function compareVersions(a: string, b: string): number {
  const pa = a.split('.').map((n) => Number.parseInt(n, 10) || 0)
  const pb = b.split('.').map((n) => Number.parseInt(n, 10) || 0)
  for (let i = 0; i < Math.max(pa.length, pb.length); i += 1) {
    const diff = (pa[i] ?? 0) - (pb[i] ?? 0)
    if (diff !== 0) return diff
  }
  return 0
}

/** Busca a versão publicada sem passar por cache nenhum. */
export async function fetchPublishedVersion(): Promise<PublishedVersion> {
  const res = await fetch(`/version.json?t=${Date.now()}`, {
    cache: 'no-store',
    headers: { 'cache-control': 'no-cache' },
  })
  if (!res.ok) throw new Error(`HTTP ${res.status}`)
  const data = (await res.json()) as Partial<PublishedVersion>
  if (!data.version || typeof data.version !== 'string') {
    throw new Error('version.json sem campo "version"')
  }
  return { version: data.version, notes: data.notes }
}

/**
 * Aplica a atualização: desregistra os service workers, apaga todos os
 * caches e recarrega a página buscando os arquivos novos do servidor.
 */
export async function applyUpdate(): Promise<void> {
  try {
    if ('serviceWorker' in navigator) {
      const registrations = await navigator.serviceWorker.getRegistrations()
      await Promise.all(registrations.map((r) => r.unregister()))
    }
  } catch {
    // segue mesmo se o navegador bloquear
  }
  try {
    if ('caches' in window) {
      const keys = await caches.keys()
      await Promise.all(keys.map((k) => caches.delete(k)))
    }
  } catch {
    // idem
  }
  const url = new URL(window.location.href)
  url.searchParams.set('atualizado', String(Date.now()))
  window.location.replace(url.toString())
}
