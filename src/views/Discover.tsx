import { useState } from 'react'
import { supabase } from '../lib/supabase'
import { movieSearchAvailable, searchMedia, type SearchResult } from '../lib/search'
import { MEDIA_LABELS, MEDIA_STATUSES, MEDIA_TABLES, MEDIA_TYPE, type MediaKind } from '../lib/types'
import {
  EmptyState,
  Icon,
  PageHeader,
  Pagination,
  SkeletonGrid,
  useToast,
  type IconName,
} from '../components/ui'

const KINDS = Object.keys(MEDIA_TABLES) as MediaKind[]
const KIND_ICONS: Record<MediaKind, IconName> = {
  movies: 'film',
  series: 'tv',
  books: 'book',
  games: 'gamepad',
}
const PAGE_SIZE = 12

export default function Discover({ userId }: { userId: string }) {
  const toast = useToast()
  const [kind, setKind] = useState<MediaKind>('movies')
  const [query, setQuery] = useState('')
  const [results, setResults] = useState<SearchResult[]>([])
  const [searched, setSearched] = useState(false)
  const [page, setPage] = useState(1)
  const [status, setStatus] = useState(MEDIA_STATUSES.movies[0])
  const [added, setAdded] = useState<Set<string>>(new Set())
  const [addingKey, setAddingKey] = useState<string | null>(null)
  const [manualTitle, setManualTitle] = useState('')
  const [manualCover, setManualCover] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  function changeKind(next: MediaKind) {
    setKind(next)
    setStatus(MEDIA_STATUSES[next][0])
    setResults([])
    setSearched(false)
    setPage(1)
    setError(null)
  }

  async function search(event: React.FormEvent) {
    event.preventDefault()
    setBusy(true)
    setError(null)
    try {
      const found = await searchMedia(kind, query)
      setResults(found)
      setSearched(true)
      setPage(1)
      if (found.length === 0) toast('Nenhum resultado para essa busca.', 'info')
    } catch {
      setError('A busca falhou. Tente de novo ou cadastre manualmente abaixo.')
    } finally {
      setBusy(false)
    }
  }

  async function add(result: SearchResult): Promise<boolean> {
    const key = result.externalId + result.title
    setAddingKey(key)
    setError(null)
    const base = {
      user_id: userId,
      title: result.title,
      status,
      genres: result.genres,
      media_type: MEDIA_TYPE[kind],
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
    setAddingKey(null)
    if (error) {
      setError(error.message)
      toast('Não consegui adicionar. Tente de novo.', 'error')
      return false
    }
    setAdded((prev) => new Set(prev).add(key))
    toast(`"${result.title}" adicionado em ${MEDIA_LABELS[kind]} como ${status}.`)
    return true
  }

  async function addManual(event: React.FormEvent) {
    event.preventDefault()
    const ok = await add({
      externalId: `manual-${Date.now()}`,
      title: manualTitle.trim(),
      coverUrl: manualCover.trim() || null,
      year: null,
      genres: null,
      subtitle: null,
    })
    if (ok) {
      setManualTitle('')
      setManualCover('')
    }
  }

  const searchUnavailable = kind === 'movies' && !movieSearchAvailable()
  const pageCount = Math.max(1, Math.ceil(results.length / PAGE_SIZE))
  const safePage = Math.min(page, pageCount)
  const pageResults = results.slice((safePage - 1) * PAGE_SIZE, safePage * PAGE_SIZE)

  return (
    <section>
      <PageHeader
        title="Descobrir"
        subtitle="Busque e adicione à sua biblioteca em um toque"
      />

      <nav className="segmented" aria-label="Tipo de mídia">
        {KINDS.map((k) => (
          <button
            key={k}
            type="button"
            className={k === kind ? 'active' : ''}
            aria-pressed={k === kind}
            onClick={() => changeKind(k)}
          >
            <Icon name={KIND_ICONS[k]} size={17} />
            {MEDIA_LABELS[k]}
          </button>
        ))}
      </nav>

      <p className="field" style={{ marginBottom: 8 }}>
        Adicionar como
      </p>
      <div className="chip-row" role="group" aria-label="Status ao adicionar">
        {MEDIA_STATUSES[kind].map((s) => (
          <button
            key={s}
            type="button"
            className={`filter-chip${status === s ? ' active' : ''}`}
            aria-pressed={status === s}
            onClick={() => setStatus(s)}
          >
            {s}
          </button>
        ))}
      </div>

      {searchUnavailable ? (
        <div className="card" style={{ marginBottom: 18 }}>
          <h3>Busca de filmes via TMDB</h3>
          <p className="muted">
            Cole sua chave gratuita em <strong>Configurações → Integrações → TMDB</strong> para
            ativar a busca de filmes. Enquanto isso, cadastre o filme manualmente abaixo — séries,
            livros e jogos já têm busca funcionando sem chave.
          </p>
        </div>
      ) : (
        <form className="toolbar" onSubmit={search}>
          <div className="search-box">
            <Icon name="search" size={17} />
            <input
              placeholder={`Buscar ${MEDIA_LABELS[kind].toLowerCase()}…`}
              value={query}
              onChange={(e) => setQuery(e.target.value)}
              aria-label={`Buscar ${MEDIA_LABELS[kind]}`}
              required
            />
          </div>
          <button type="submit" className="btn btn-primary" disabled={busy}>
            <Icon name="search" size={16} />
            {busy ? 'Buscando…' : 'Buscar'}
          </button>
        </form>
      )}

      {error && (
        <p className="error-text" style={{ marginBottom: 16 }}>
          {error}
        </p>
      )}

      {busy ? (
        <SkeletonGrid count={8} />
      ) : results.length > 0 ? (
        <>
          <p className="muted small" style={{ marginBottom: 12 }}>
            {results.length} {results.length === 1 ? 'resultado' : 'resultados'} — tocando em
            Adicionar, entra como <strong>{status}</strong>.
          </p>
          <ul className="media-grid">
            {pageResults.map((result) => {
              const key = result.externalId + result.title
              const isAdded = added.has(key)
              return (
                <li key={key} className="media-card">
                  <span className="media-poster" style={{ display: 'block' }}>
                    {result.coverUrl ? (
                      <img src={result.coverUrl} alt="" loading="lazy" />
                    ) : (
                      <span className="no-cover">{result.title.slice(0, 1)}</span>
                    )}
                  </span>
                  <span className="media-info">
                    <span className="media-title">{result.title}</span>
                    {result.subtitle && <span className="media-meta">{result.subtitle}</span>}
                    {result.genres && <span className="media-meta">{result.genres}</span>}
                  </span>
                  <div className="card-add">
                    <button
                      type="button"
                      className={`btn btn-sm btn-block${isAdded ? '' : ' btn-primary'}`}
                      onClick={() => add(result)}
                      disabled={addingKey === key || isAdded}
                    >
                      <Icon name={isAdded ? 'check' : 'plus'} size={15} />
                      {isAdded
                        ? 'Na biblioteca'
                        : addingKey === key
                          ? 'Adicionando…'
                          : 'Adicionar'}
                    </button>
                  </div>
                </li>
              )
            })}
          </ul>
          <Pagination
            page={safePage}
            pageCount={pageCount}
            total={results.length}
            pageSize={PAGE_SIZE}
            onPage={setPage}
          />
        </>
      ) : searched && !searchUnavailable ? (
        <EmptyState
          icon="search"
          title="Nenhum resultado"
          message={`Não achei nada para "${query}". Confira a grafia ou cadastre manualmente abaixo.`}
        />
      ) : (
        !searchUnavailable && (
          <EmptyState
            icon="compass"
            title={`O que você quer ${kind === 'books' ? 'ler' : kind === 'games' ? 'jogar' : 'assistir'}?`}
            message="Digite um título acima e adicione direto à sua biblioteca, já com o status escolhido."
          />
        )
      )}

      <h3 className="section-title">
        <Icon name="plus" size={19} />
        Cadastro manual
      </h3>
      <form className="card stack" onSubmit={addManual}>
        <label className="field">
          Título
          <input
            value={manualTitle}
            onChange={(e) => setManualTitle(e.target.value)}
            placeholder="Nome do título"
            required
          />
        </label>
        <label className="field">
          URL da capa (opcional)
          <input
            value={manualCover}
            onChange={(e) => setManualCover(e.target.value)}
            placeholder="https://…"
            inputMode="url"
          />
        </label>
        <div>
          <button type="submit" className="btn" disabled={addingKey != null}>
            <Icon name="plus" size={16} />
            Adicionar como {status}
          </button>
        </div>
      </form>
    </section>
  )
}
