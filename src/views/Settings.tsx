import { useState } from 'react'
import { getTmdbApiKey, setTmdbApiKey } from '../lib/search'
import {
  APK_RELEASE_URL,
  APP_VERSION,
  applyUpdate,
  compareVersions,
  fetchPublishedVersion,
} from '../lib/version'
import { Icon, PageHeader, useToast } from '../components/ui'

type UpdateState = 'idle' | 'checking' | 'updating' | 'current' | 'error'

export default function Settings() {
  const toast = useToast()
  const [tmdbKey, setTmdbKey] = useState(getTmdbApiKey() ?? '')
  const [saved, setSaved] = useState(Boolean(getTmdbApiKey()))
  const [notice, setNotice] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  const [updateState, setUpdateState] = useState<UpdateState>('idle')
  const [updateMessage, setUpdateMessage] = useState<string | null>(null)

  async function checkAndUpdate() {
    setUpdateState('checking')
    setUpdateMessage(null)
    try {
      const published = await fetchPublishedVersion()
      if (compareVersions(published.version, APP_VERSION) > 0) {
        setUpdateState('updating')
        setUpdateMessage(
          `Nova versão v${published.version} encontrada${published.notes ? ` — ${published.notes}` : ''}. Atualizando…`,
        )
        toast(`Atualizando para a v${published.version}…`, 'info')
        // Pequena pausa para a mensagem aparecer antes de recarregar.
        await new Promise((resolve) => setTimeout(resolve, 900))
        await applyUpdate()
      } else {
        setUpdateState('current')
        setUpdateMessage(`Você já está na versão mais recente (v${APP_VERSION}).`)
        toast(`Você já está na versão mais recente (v${APP_VERSION}).`)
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

  const updating = updateState === 'checking' || updateState === 'updating'

  return (
    <section>
      <PageHeader title="Configurações" subtitle="Atualização do app e integrações" />

      <div className="settings-stack">
        <div className="card update-card">
          <div className="update-head">
            <span className="update-icon">
              <Icon name="refresh" size={24} className={updating ? 'spin' : undefined} />
            </span>
            <div>
              <h3 style={{ margin: 0 }}>
                Atualização do app
                <span className="version-pill">v{APP_VERSION}</span>
              </h3>
              <p className="muted small">Você está usando a versão {APP_VERSION}</p>
            </div>
          </div>
          <p className="muted" style={{ marginBottom: 16 }}>
            Toque em <strong>Atualizar</strong> e o app verifica se há uma versão nova publicada.
            Se houver, ele se atualiza sozinho e recarrega — sem precisar reinstalar nada, no
            navegador, no app instalado ou no APK.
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
                : updateState === 'updating'
                  ? 'Atualizando…'
                  : 'Atualizar'}
            </button>
            <a
              className="btn"
              href={APK_RELEASE_URL}
              target="_blank"
              rel="noreferrer"
            >
              <Icon name="download" size={17} />
              Baixar APK mais recente
            </a>
          </div>
          <p className="muted small" style={{ marginTop: 12 }}>
            O APK só precisa ser baixado de novo quando o próprio aplicativo Android mudar; as
            novidades do app chegam pelo botão Atualizar.
          </p>
        </div>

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
