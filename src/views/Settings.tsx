import { useState } from 'react'
import { getTmdbApiKey, setTmdbApiKey } from '../lib/search'
import {
  APK_DOWNLOAD_URL,
  APP_VERSION,
  compareVersions,
  fetchPublishedVersion,
  nativeAppVersion,
  nativeBridge,
} from '../lib/version'
import { Icon, PageHeader, useToast } from '../components/ui'

type UpdateState = 'idle' | 'checking' | 'downloading' | 'current' | 'error'

export default function Settings() {
  const toast = useToast()
  const [tmdbKey, setTmdbKey] = useState(getTmdbApiKey() ?? '')
  const [saved, setSaved] = useState(Boolean(getTmdbApiKey()))
  const [notice, setNotice] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  const nativeVersion = nativeAppVersion()
  const [updateState, setUpdateState] = useState<UpdateState>('idle')
  const [updateMessage, setUpdateMessage] = useState<string | null>(null)

  // Dentro do app Android: compara a versão nativa instalada com o APK
  // publicado e baixa a versão nova para instalar por cima.
  async function checkAndUpdate() {
    if (!nativeVersion) return
    setUpdateState('checking')
    setUpdateMessage(null)
    try {
      const published = await fetchPublishedVersion()
      const apkVersion = published.apkVersion ?? published.version
      if (compareVersions(apkVersion, nativeVersion) > 0) {
        setUpdateState('downloading')
        const apkUrl = published.apkUrl ?? APK_DOWNLOAD_URL
        const bridge = nativeBridge()
        if (bridge) {
          // Atualização automática: o próprio app baixa e abre o
          // instalador ao concluir, sem sair para o navegador.
          setUpdateMessage(
            `Nova versão do app v${apkVersion} encontrada${published.notes ? ` — ${published.notes}` : ''}. Baixando dentro do app… a instalação abre sozinha quando terminar; é só tocar em Instalar.`,
          )
          toast('Baixando a atualização… a instalação abre sozinha quando terminar.', 'info')
          bridge.update(apkUrl)
        } else {
          // App antigo, sem ponte nativa: baixa o arquivo (última vez
          // assim; a partir da v1.2.0 a atualização é automática).
          setUpdateMessage(
            `Nova versão do app v${apkVersion} encontrada${published.notes ? ` — ${published.notes}` : ''}. Baixando… quando o download terminar, abra o arquivo baixado e instale por cima do app atual.`,
          )
          toast(`Baixando a v${apkVersion}… abra o arquivo baixado para instalar.`, 'info')
          await new Promise((resolve) => setTimeout(resolve, 900))
          window.location.href = apkUrl
        }
      } else {
        setUpdateState('current')
        setUpdateMessage(`Você já está na versão mais recente do app (v${nativeVersion}).`)
        toast(`Você já está na versão mais recente do app (v${nativeVersion}).`)
      }
    } catch {
      setUpdateState('error')
      setUpdateMessage(
        'Não consegui verificar se há atualização. Confira sua conexão e tente de novo.',
      )
      toast('Falha ao verificar atualização.', 'error')
    }
  }

  async function testAndSave(event: React.FormEvent) {
    event.preventDefault()
    const key = tmdbKey.trim()
    if (!key) return
    setBusy(true)
    setError(null)
    setNotice(null)
    try {
      const res = await fetch(
        `https://api.themoviedb.org/3/configuration?api_key=${encodeURIComponent(key)}`,
      )
      if (!res.ok) throw new Error('O TMDB recusou essa chave. Confira se copiou a API Key certa.')
      setTmdbApiKey(key)
      setSaved(true)
      setNotice('Chave do TMDB salva e validada. A busca de filmes já está ativa em Descobrir.')
      toast('TMDB conectado. Busca de filmes ativa.')
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Não consegui validar a chave.')
    } finally {
      setBusy(false)
    }
  }

  function remove() {
    setTmdbApiKey(null)
    setTmdbKey('')
    setSaved(false)
    setNotice('Chave do TMDB removida deste navegador.')
    setError(null)
    toast('Chave do TMDB removida.', 'info')
  }

  const updating = updateState === 'checking' || updateState === 'downloading'

  return (
    <section>
      <PageHeader title="Configurações" subtitle="Atualização do app e integrações" />

      <div className="settings-stack">
        {nativeVersion ? (
          <div className="card update-card">
            <div className="update-head">
              <span className="update-icon">
                <Icon name="refresh" size={24} className={updating ? 'spin' : undefined} />
              </span>
              <div>
                <h3 style={{ margin: 0 }}>
                  Atualização do app
                  <span className="version-pill">v{nativeVersion}</span>
                </h3>
                <p className="muted small">Versão instalada neste celular: {nativeVersion}</p>
              </div>
            </div>
            <p className="muted" style={{ marginBottom: 16 }}>
              Toque em <strong>Atualizar</strong> e o app cuida de tudo: verifica se há uma
              versão nova, baixa dentro do próprio app e abre a instalação sozinho — você só
              toca em <strong>Instalar</strong> no final (o Android exige esse toque). Sua conta
              e sua biblioteca ficam intactas.
            </p>

            {updateMessage && (
              <p
                className={updateState === 'error' ? 'error-text' : 'notice-text'}
                style={{ marginBottom: 16 }}
                role="status"
              >
                {updateMessage}
              </p>
            )}

            <div className="row">
              <button
                type="button"
                className="btn btn-primary"
                onClick={checkAndUpdate}
                disabled={updating}
              >
                <Icon name="refresh" size={17} className={updating ? 'spin' : undefined} />
                {updateState === 'checking'
                  ? 'Verificando…'
                  : updateState === 'downloading'
                    ? 'Baixando…'
                    : 'Atualizar'}
              </button>
            </div>
          </div>
        ) : (
          <div className="card update-card">
            <div className="update-head">
              <span className="update-icon">
                <Icon name="download" size={24} />
              </span>
              <div>
                <h3 style={{ margin: 0 }}>
                  App Android
                  <span className="version-pill">v{APP_VERSION}</span>
                </h3>
                <p className="muted small">Você está usando a versão web {APP_VERSION}</p>
              </div>
            </div>
            <p className="muted" style={{ marginBottom: 16 }}>
              Baixe o aplicativo para o celular e use o MediaTrackly como app. Requer Android 8
              ou mais novo; ao abrir o arquivo baixado, permita a instalação quando o Android
              pedir.
            </p>
            <div className="row">
              <a className="btn btn-primary" href={APK_DOWNLOAD_URL} download>
                <Icon name="download" size={17} />
                Baixar app Android (APK)
              </a>
            </div>
          </div>
        )}

        <div className="card">
          <h3>Integrações</h3>
          <p className="muted" style={{ marginBottom: 16 }}>
            Conecte serviços externos usados pelo app. As chaves ficam salvas apenas neste
            navegador, nunca no banco nem no repositório.
          </p>

          <form onSubmit={testAndSave} className="stack">
            <h3 style={{ fontSize: '1rem' }}>
              TMDB <span className="muted">— busca de filmes</span>
              {saved && <span className="badge">Conectado</span>}
            </h3>
            <label className="field">
              API Key do TMDB
              <input
                type="password"
                autoComplete="off"
                placeholder="Cole sua API Key (v3) do TMDB"
                value={tmdbKey}
                onChange={(e) => setTmdbKey(e.target.value)}
              />
            </label>
            <p className="muted small">
              Pegue a chave em themoviedb.org, em Configurações da conta, seção API. Use a{' '}
              <strong>API Key</strong> (v3), não o token de leitura.
            </p>
            {error && <p className="error-text">{error}</p>}
            {notice && <p className="notice-text">{notice}</p>}
            <div className="row">
              {saved && (
                <button type="button" className="btn btn-danger" onClick={remove} disabled={busy}>
                  Remover chave
                </button>
              )}
              <span className="spacer" />
              <button
                type="submit"
                className="btn btn-primary"
                disabled={busy || !tmdbKey.trim()}
              >
                {busy ? 'Validando…' : 'Testar e salvar'}
              </button>
            </div>
          </form>
        </div>
      </div>
    </section>
  )
}
