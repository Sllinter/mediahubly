import { useState } from 'react'
import { supabase } from '../lib/supabase'
import { MOVIE_SEARCH_AVAILABLE, searchMedia, type SearchResult } from '../lib/search'
import { MEDIA_LABELS, MEDIA_STATUSES, MEDIA_TABLES, type MediaKind } from '../lib/types'

const KINDS = Object.keys(MEDIA_TABLES) as MediaKind[]

export default function Discover({ userId }: { userId: string }) {
  const [kind, setKind] = useState<MediaKind>('movies')
  const [query, setQuery] = useState('')
  const [results, setResults] = useState<SearchResult[]>([])
  const [status, setStatus] = useState(MEDIA_STATUSES.movies[0])
  const [manualTitle, setManualTitle] = useState('')
  const [manualCover, setManualCover] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  function changeKind(next: MediaKind) {
    setKind(next)
    setStatus(MEDIA_STATUSES[next][0])
    setResults([])
    setNotice(null)
    setError(null)
  }

  async function search(event: React.FormEvent) {
    event.preventDefault()
    setBusy(true)
    setError(null)
    setNotice(null)
    try {
      setResults(await searchMedia(kind, query))
    } catch {
      setError('A busca falhou. Tente de novo ou cadastre manualmente.')
    } finally {
      setBusy(false)
    }
  }

  async function add(result: SearchResult) {
    setBusy(true)
    setError(null)
    const base = {
      user_id: userId,
      title: result.title,
      status,
      genres: result.genres,
      media_type: kind.slice(0, -1),
    }
    const row =
      kind === 'movies'
        ? { ...base, omdb_id: result.externalId, poster_url: result.coverUrl, year: result.year }
        : kind === 'series'
          ? { ...base, omdb_id: result.externalId, poster_url: result.coverUrl, year: result.year }
          : kind === 'books'
            ? {
                ...base,
                google_books_id: result.externalId,
                cover_url: result.coverUrl,
                authors: result.authors ?? null,
                total_pages: result.totalPages ?? null,
              }
            : {
                ...base,
                game_name: result.title,
                game_cover_url: result.coverUrl,
                game_platforms: 'PC',
              }
    const { error } = await supabase
      .from(MEDIA_TABLES[kind])
      .insert(row as Record<string, unknown>)
    setBusy(false)
    if (error) setError(error.message)
    else setNotice(`"${result.title}" adicionado em ${MEDIA_LABELS[kind]} como ${status}.`)
  }

  async function addManual(event: React.FormEvent) {
    event.preventDefault()
    await add({
      externalId: '',
      title: manualTitle.trim(),
      coverUrl: manualCover.trim() || null,
      year: null,
      genres: null,
      subtitle: null,
    })
    setManualTitle('')
    setManualCover('')
  }

  const searchUnavailable = kind === 'movies' && !MOVIE_SEARCH_AVAILABLE

  return (
    <section>
      <nav className="tabs">
        {KINDS.map((k) => (
          <button
            key={k}
            type="button"
            className={k === kind ? 'active' : ''}
            onClick={() => changeKind(k)}
          >
            {MEDIA_LABELS[k]}
          </button>
        ))}
      </nav>

      <div className="toolbar">
        <label>
          Adicionar como
          <select value={status} onChange={(e) => setStatus(e.target.value)}>
            {MEDIA_STATUSES[kind].map((s) => (
              <option key={s}>{s}</option>
            ))}
          </select>
        </label>
      </div>

      {searchUnavailable ? (
        <p className="muted">
          A busca de filmes usa OMDb ou TMDB e precisa de uma chave gratuita no arquivo{' '}
          <code>.env.local</code> (<code>VITE_OMDB_API_KEY</code> ou{' '}
          <code>VITE_TMDB_API_KEY</code>). Enquanto isso, cadastre o filme manualmente abaixo —
          séries, livros e jogos já têm busca funcionando sem chave.
        </p>
      ) : (
        <form className="toolbar" onSubmit={search}>
          <input
            placeholder={`Buscar ${MEDIA_LABELS[kind].toLowerCase()}…`}
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            required
          />
          <button type="submit" className="primary" disabled={busy}>
            {busy ? 'Buscando…' : 'Buscar'}
          </button>
        </form>
      )}

      {error && <p className="error">{error}</p>}
      {notice && <p className="notice">{notice}</p>}

      {results.length > 0 && (
        <ul className="grid">
          {results.map((result) => (
            <li key={result.externalId + result.title} className="media-card static">
              {result.coverUrl ? (
                <img src={result.coverUrl} alt="" loading="lazy" />
              ) : (
                <div className="no-cover">{result.title.slice(0, 1)}</div>
              )}
              <strong>{result.title}</strong>
              {result.subtitle && <span>{result.subtitle}</span>}
              <button type="button" onClick={() => add(result)} disabled={busy}>
                Adicionar
              </button>
            </li>
          ))}
        </ul>
      )}

      <form className="card inline" onSubmit={addManual}>
        <h2>Cadastro manual</h2>
        <label>
          Título
          <input value={manualTitle} onChange={(e) => setManualTitle(e.target.value)} required />
        </label>
        <label>
          URL da capa (opcional)
          <input value={manualCover} onChange={(e) => setManualCover(e.target.value)} />
        </label>
        <button type="submit" disabled={busy}>
          Adicionar como {status}
        </button>
      </form>
    </section>
  )
}
