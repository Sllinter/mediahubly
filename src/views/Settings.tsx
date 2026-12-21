import { useState } from 'react'
import { getTmdbApiKey, setTmdbApiKey } from '../lib/search'

export default function Settings() {
  const [tmdbKey, setTmdbKey] = useState(getTmdbApiKey() ?? '')
  const [saved, setSaved] = useState(Boolean(getTmdbApiKey()))
  const [notice, setNotice] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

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
  }

  return (
    <section>
      <div className="card inline">
        <h2>Integrações</h2>
        <p className="muted">
          Conecte serviços externos usados pelo app. As chaves ficam salvas apenas neste
          navegador, nunca no banco nem no repositório.
        </p>

        <form onSubmit={testAndSave} className="stack integration">
          <h3>
            TMDB <span className="muted">— busca de filmes</span>
            {saved && <span className="badge">Conectado</span>}
          </h3>
          <label>
            API Key do TMDB
            <input
              type="password"
              autoComplete="off"
              placeholder="Cole sua API Key (v3) do TMDB"
              value={tmdbKey}
              onChange={(e) => setTmdbKey(e.target.value)}
            />
          </label>
          <p className="muted">
            Pegue a chave em themoviedb.org, em Configurações da conta, seção API. Use a{' '}
            <strong>API Key</strong> (v3), não o token de leitura.
          </p>
          {error && <p className="error">{error}</p>}
          {notice && <p className="notice">{notice}</p>}
          <div className="row actions">
            {saved && (
              <button type="button" className="danger" onClick={remove} disabled={busy}>
                Remover chave
              </button>
            )}
            <span className="spacer" />
            <button type="submit" className="primary" disabled={busy || !tmdbKey.trim()}>
              {busy ? 'Validando…' : 'Testar e salvar'}
            </button>
          </div>
        </form>
      </div>
    </section>
  )
}
