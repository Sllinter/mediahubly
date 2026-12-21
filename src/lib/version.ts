// Versões do MediaTrackly.
//
// A atualização é do APP Android, não da web: a versão web é sempre a
// publicada. Dentro do app (APK WebView), o botão "Atualizar" em
// Configurações compara a versão nativa instalada (anunciada no
// User-Agent como "MediaTracklyApp/<versão>") com `apkVersion` de
// /version.json e, se houver APK novo, baixa o arquivo para instalar
// por cima. Na web, Configurações só oferece o download do APK.

export const APP_VERSION = '1.1.0'

export const APK_DOWNLOAD_URL = '/MediaTrackly.apk'

export interface PublishedVersion {
  version: string
  notes?: string
  apkVersion?: string
  apkUrl?: string
}

/**
 * Versão nativa do app Android quando rodando dentro do APK
 * (User-Agent contém "MediaTracklyApp/x.y.z"); null na web/PWA.
 */
export function nativeAppVersion(): string | null {
  const match = navigator.userAgent.match(/MediaTracklyApp\/(\d+\.\d+\.\d+)/)
  return match ? match[1] : null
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
  return {
    version: data.version,
    notes: data.notes,
    apkVersion: data.apkVersion,
    apkUrl: data.apkUrl,
  }
}
