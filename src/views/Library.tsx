import { useCallback, useEffect, useMemo, useState } from 'react'
import { supabase } from '../lib/supabase'
import {
  MEDIA_LABELS,
  MEDIA_STATUSES,
  MEDIA_TABLES,
  mediaCover,
  mediaTitle,
  type MediaKind,
  type MediaRow,
} from '../lib/types'
import {
  EmptyState,
  Icon,
  PageHeader,
  Pagination,
  ProgressBar,
  RatingBadge,
  SkeletonGrid,
  StatusChip,
  fmtDate,
  fmtNumber,
  statusClass,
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
const PAGE_SIZE = 24
const IN_PROGRESS = ['Assistindo', 'Lendo', 'Jogando']
const DONE = ['Finalizado', 'Assistido', 'Zerado', 'Platinado']

type SortKey = 'recent' | 'title' | 'rating' | 'status'

const SORTS: { id: SortKey; label: string }[] = [
  { id: 'recent', label: 'Mais recentes' },
  { id: 'title', label: 'Título (A–Z)' },
  { id: 'rating', label: 'Melhor nota' },
  { id: 'status', label: 'Status' },
]

function progressOf(kind: MediaKind, item: MediaRow): { pct: number; label: string } | null {
  if (kind === 'books' && item.total_pages && item.current_page != null) {
    return {
      pct: (item.current_page / item.total_pages) * 100,
      label: `Página ${fmtNumber(item.current_page)} de ${fmtNumber(item.total_pages)}`,
    }
  }
  return null
}

function metaOf(kind: MediaKind, item: MediaRow): string[] {
  const parts: string[] = []
  if (item.year) parts.push(item.year)
  if (kind === 'series' && item.current_season != null) {
    parts.push(`T${item.current_season} · E${item.current_episode ?? '?'}`)
  }
  if (kind === 'books' && item.current_page != null && !item.total_pages) {
    parts.push(`Página ${fmtNumber(item.current_page)}`)
  }
  if (kind === 'books' && item.authors) parts.push(item.authors)
  if (kind === 'games' && item.hours_played) {
    parts.push(`${fmtNumber(item.hours_played)} h jogadas`)
  }
  if (kind === 'games' && item.platinum_earned) parts.push('Platina')
  return parts
}

export default function Library({
  userId,
  onDiscover,
}: {
  userId: string
  onDiscover?: () => void
}) {
  const [kind, setKind] = useState<MediaKind>('movies')
  const [statusFilter, setStatusFilter] = useState<string>('Todos')
  const [query, setQuery] = useState('')
  const [sort, setSort] = useState<SortKey>('recent')
  const [page, setPage] = useState(1)
  const [items, setItems] = useState<MediaRow[]>([])
  const [counts, setCounts] = useState<Record<string, number>>({})
  const [editing, setEditing] = useState<MediaRow | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)

  const load = useCallback(async () => {
    setLoading(true)
    const { data, error } = await supabase
      .from(MEDIA_TABLES[kind])
      .select('*')
      .eq('user_id', userId)
      .order('added_at', { ascending: false })
    if (error) setError(error.message)
    else setError(null)
    setItems((data ?? []) as MediaRow[])
    setLoading(false)
  }, [kind, userId])

  useEffect(() => {
    load()
  }, [load])

  useEffect(() => {
    ;(async () => {
      const entries = await Promise.all(
        KINDS.map(async (k) => {
          const { count } = await supabase
            .from(MEDIA_TABLES[k])
            .select('id', { count: 'exact', head: true })
            .eq('user_id', userId)
          return [k, count ?? 0] as const
        }),
      )
      setCounts(Object.fromEntries(entries))
    })()
  }, [userId, items.length])

  const statusCounts = useMemo(() => {
    const map = new Map<string, number>()
    for (const item of items) {
      if (item.status) map.set(item.status, (map.get(item.status) ?? 0) + 1)
    }
    return map
  }, [items])

  const stats = useMemo(() => {
    const rated = items.filter((i) => i.user_rating != null)
    const avg = rated.length
      ? rated.reduce((sum, i) => sum + (i.user_rating ?? 0), 0) / rated.length
      : null
    return {
      total: items.length,
      done: items.filter((i) => i.status && DONE.includes(i.status)).length,
      inProgress: items.filter((i) => i.status && IN_PROGRESS.includes(i.status)).length,
      avg,
    }
  }, [items])

  const continueItems = useMemo(
    () => items.filter((i) => i.status && IN_PROGRESS.includes(i.status)),
    [items],
  )

  const visible = useMemo(() => {
    const q = query.trim().toLowerCase()
    const filtered = items.filter(
      (item) =>
        (statusFilter === 'Todos' || item.status === statusFilter) &&
        mediaTitle(item).toLowerCase().includes(q),
    )
    const sorted = [...filtered]
    if (sort === 'title') {
      sorted.sort((a, b) => mediaTitle(a).localeCompare(mediaTitle(b), 'pt-BR'))
    } else if (sort === 'rating') {
      sorted.sort((a, b) => (b.user_rating ?? -1) - (a.user_rating ?? -1))
    } else if (sort === 'status') {
      const order = MEDIA_STATUSES[kind]
      sorted.sort(
        (a, b) =>
          order.indexOf(a.status ?? '') - order.indexOf(b.status ?? '') ||
          mediaTitle(a).localeCompare(mediaTitle(b), 'pt-BR'),
      )
    }
    return sorted
  }, [items, statusFilter, query, sort, kind])

  const pageCount = Math.max(1, Math.ceil(visible.length / PAGE_SIZE))
  const safePage = Math.min(page, pageCount)
  const pageItems = visible.slice((safePage - 1) * PAGE_SIZE, safePage * PAGE_SIZE)

  function resetPage() {
    setPage(1)
  }

  const totalAll = KINDS.reduce((sum, k) => sum + (counts[k] ?? 0), 0)

  return (
    <section>
      <PageHeader
        title="Biblioteca"
        subtitle={
          totalAll > 0
            ? `${fmtNumber(totalAll)} ${totalAll === 1 ? 'item' : 'itens'} na sua coleção`
            : 'Tudo que você assiste, lê e joga, num lugar só'
        }
        action={
          onDiscover ? (
            <button type="button" className="btn btn-primary" onClick={onDiscover}>
              <Icon name="plus" size={17} />
              Adicionar
            </button>
          ) : undefined
        }
      />

      <div className="stats-row">
        <div className="stat-card">
          <span className="stat-icon">
            <Icon name={KIND_ICONS[kind]} size={20} />
          </span>
          <span className="stat-value">{fmtNumber(stats.total)}</span>
          <span className="stat-label">{MEDIA_LABELS[kind]}</span>
        </div>
        <div className="stat-card">
          <span className="stat-icon">
            <Icon name="check" size={20} />
          </span>
          <span className="stat-value">{fmtNumber(stats.done)}</span>
          <span className="stat-label">Finalizados</span>
        </div>
        <div className="stat-card">
          <span className="stat-icon">
            <Icon name="play" size={20} />
          </span>
          <span className="stat-value">{fmtNumber(stats.inProgress)}</span>
          <span className="stat-label">Em andamento</span>
        </div>
        <div className="stat-card">
          <span className="stat-icon">
            <Icon name="star" size={20} />
          </span>
          <span className="stat-value">
            {stats.avg != null
              ? stats.avg.toLocaleString('pt-BR', {
                  minimumFractionDigits: 1,
                  maximumFractionDigits: 1,
                })
              : '—'}
          </span>
          <span className="stat-label">Nota média</span>
        </div>
      </div>

      <nav className="segmented" aria-label="Tipo de mídia">
        {KINDS.map((k) => (
          <button
            key={k}
            type="button"
            className={k === kind ? 'active' : ''}
            aria-pressed={k === kind}
            onClick={() => {
              setKind(k)
              setStatusFilter('Todos')
              setQuery('')
              resetPage()
            }}
          >
            <Icon name={KIND_ICONS[k]} size={17} />
            {MEDIA_LABELS[k]}
            {counts[k] != null && <span className="count">{fmtNumber(counts[k])}</span>}
          </button>
        ))}
      </nav>

      {!loading && continueItems.length > 0 && statusFilter === 'Todos' && !query && (
        <>
          <h3 className="section-title" style={{ marginTop: 4 }}>
            <Icon name="play" size={19} />
            Continuar
            <span className="muted">
              {continueItems.length} em andamento
            </span>
          </h3>
          <div className="continue-rail">
            {continueItems.map((item) => {
              const cover = mediaCover(item)
              const progress = progressOf(kind, item)
              return (
                <button
                  key={item.id}
                  type="button"
                  className="continue-card"
                  onClick={() => setEditing(item)}
                >
                  {cover ? (
                    <img src={cover} alt="" loading="lazy" />
                  ) : (
                    <span className="no-cover">{mediaTitle(item).slice(0, 1)}</span>
                  )}
                  <span className="continue-body">
                    <span className="media-title">{mediaTitle(item)}</span>
                    <span className="media-meta">{metaOf(kind, item).join(' · ') || item.status}</span>
                    {progress && (
                      <>
                        <ProgressBar value={progress.pct} label={progress.label} />
                        <span className="progress-label">
                          {progress.label} ({Math.round(progress.pct)}%)
                        </span>
                      </>
                    )}
                  </span>
                </button>
              )
            })}
          </div>
        </>
      )}

      <div className="toolbar">
        <div className="search-box">
          <Icon name="search" size={17} />
          <input
            placeholder={`Buscar em ${MEDIA_LABELS[kind].toLowerCase()}…`}
            value={query}
            onChange={(e) => {
              setQuery(e.target.value)
              resetPage()
            }}
            aria-label={`Buscar em ${MEDIA_LABELS[kind]}`}
          />
        </div>
        <select
          className="sort-select"
          value={sort}
          onChange={(e) => {
            setSort(e.target.value as SortKey)
            resetPage()
          }}
          aria-label="Ordenar por"
        >
          {SORTS.map((s) => (
            <option key={s.id} value={s.id}>
              {s.label}
            </option>
          ))}
        </select>
      </div>

      <div className="chip-row" role="group" aria-label="Filtrar por status">
        <button
          type="button"
          className={`filter-chip${statusFilter === 'Todos' ? ' active' : ''}`}
          onClick={() => {
            setStatusFilter('Todos')
            resetPage()
          }}
        >
          Todos <span className="count">{fmtNumber(items.length)}</span>
        </button>
        {MEDIA_STATUSES[kind].map((s) => (
          <button
            key={s}
            type="button"
            className={`filter-chip${statusFilter === s ? ' active' : ''}`}
            onClick={() => {
              setStatusFilter(s)
              resetPage()
            }}
          >
            {s} <span className="count">{fmtNumber(statusCounts.get(s) ?? 0)}</span>
          </button>
        ))}
      </div>

      {error && <p className="error-text">{error}</p>}

      {loading ? (
        <SkeletonGrid count={12} />
      ) : visible.length === 0 ? (
        items.length === 0 ? (
          <EmptyState
            icon={KIND_ICONS[kind]}
            title={`Nenhum item em ${MEDIA_LABELS[kind]} ainda`}
            message="Sua coleção começa com o primeiro título. Busque algo que você ama ou quer conhecer."
            action={
              onDiscover ? (
                <button type="button" className="btn btn-primary" onClick={onDiscover}>
                  <Icon name="compass" size={17} />
                  Descobrir {MEDIA_LABELS[kind].toLowerCase()}
                </button>
              ) : undefined
            }
          />
        ) : (
          <EmptyState
            icon="search"
            title="Nada encontrado"
            message="Nenhum item bate com essa busca e filtro. Tente outro termo ou limpe os filtros."
            action={
              <button
                type="button"
                className="btn"
                onClick={() => {
                  setQuery('')
                  setStatusFilter('Todos')
                  resetPage()
                }}
              >
                Limpar filtros
              </button>
            }
          />
        )
      ) : (
        <>
          <ul className="media-grid">
            {pageItems.map((item) => {
              const cover = mediaCover(item)
              const progress = progressOf(kind, item)
              const meta = metaOf(kind, item)
              return (
                <li key={item.id}>
                  <button type="button" className="media-card" onClick={() => setEditing(item)}>
                    <span className="media-poster" style={{ display: 'block' }}>
                      {cover ? (
                        <img src={cover} alt="" loading="lazy" />
                      ) : (
                        <span className="no-cover">{mediaTitle(item).slice(0, 1)}</span>
                      )}
                      <span className="poster-badges">
                        <StatusChip status={item.status} />
                        <RatingBadge rating={item.user_rating} />
                      </span>
                    </span>
                    <span className="media-info">
                      <span className="media-title">{mediaTitle(item)}</span>
                      {meta.length > 0 && <span className="media-meta">{meta.join(' · ')}</span>}
                      {progress && (
                        <>
                          <ProgressBar value={progress.pct} label={progress.label} />
                          <span className="progress-label">
                            {progress.label} · {Math.round(progress.pct)}%
                          </span>
                        </>
                      )}
                    </span>
                  </button>
                </li>
              )
            })}
          </ul>
          <Pagination
            page={safePage}
            pageCount={pageCount}
            total={visible.length}
            pageSize={PAGE_SIZE}
            onPage={(p) => {
              setPage(p)
              window.scrollTo({ top: 0, behavior: 'smooth' })
            }}
          />
        </>
      )}

      {editing && (
        <EditMedia
          kind={kind}
          item={editing}
          onClose={() => setEditing(null)}
          onSaved={() => {
            setEditing(null)
            load()
          }}
        />
      )}
    </section>
  )

}

function EditMedia({
  kind,
  item,
  onClose,
  onSaved,
}: {
  kind: MediaKind
  item: MediaRow
  onClose: () => void
  onSaved: () => void
}) {
  const toast = useToast()
  const [status, setStatus] = useState(item.status ?? MEDIA_STATUSES[kind][0])
  const [rating, setRating] = useState<number | null>(item.user_rating)
  const [review, setReview] = useState(item.review ?? '')
  const [season, setSeason] = useState(item.current_season?.toString() ?? '')
  const [episode, setEpisode] = useState(item.current_episode?.toString() ?? '')
  const [page, setPage] = useState(item.current_page?.toString() ?? '')
  const [hours, setHours] = useState(item.hours_played?.toString() ?? '')
  const [platinum, setPlatinum] = useState(Boolean(item.platinum_earned))
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose()
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [onClose])

  const num = (v: string) => (v.trim() === '' ? null : Number(v))
  const cover = mediaCover(item)

  async function save(event: React.FormEvent) {
    event.preventDefault()
    setBusy(true)
    setError(null)
    const patch: Record<string, unknown> = {
      status,
      user_rating: rating,
      review: review.trim() || null,
      status_marked_at: new Date().toISOString(),
      updated_at: new Date().toISOString(),
    }
    if (kind === 'series') {
      patch.current_season = num(season)
      patch.current_episode = num(episode)
    }
    if (kind === 'books') {
      patch.current_page = num(page)
      patch.pages_read = num(page)
    }
    if (kind === 'games') {
      patch.hours_played = num(hours)
      patch.platinum_earned = platinum
    }
    const { error } = await supabase.from(MEDIA_TABLES[kind]).update(patch).eq('id', item.id)
    setBusy(false)
    if (error) {
      setError(error.message)
      toast('Não consegui salvar. Tente de novo.', 'error')
    } else {
      toast(`"${mediaTitle(item)}" atualizado.`)
      onSaved()
    }
  }

  async function remove() {
    if (!window.confirm(`Remover "${mediaTitle(item)}" da sua biblioteca?`)) return
    setBusy(true)
    const { error } = await supabase.from(MEDIA_TABLES[kind]).delete().eq('id', item.id)
    setBusy(false)
    if (error) {
      setError(error.message)
      toast('Não consegui remover. Tente de novo.', 'error')
    } else {
      toast(`"${mediaTitle(item)}" removido da biblioteca.`, 'info')
      onSaved()
    }
  }

  return (
    <div className="modal-backdrop" onClick={onClose} role="presentation">
      <form
        className="modal"
        onClick={(e) => e.stopPropagation()}
        onSubmit={save}
        role="dialog"
        aria-modal="true"
        aria-label={`Editar ${mediaTitle(item)}`}
      >
        <div className="modal-hero">
          {cover ? (
            <img src={cover} alt="" />
          ) : (
            <span className="no-cover">{mediaTitle(item).slice(0, 1)}</span>
          )}
          <div className="modal-hero-body">
            <h2>{mediaTitle(item)}</h2>
            <div className="row" style={{ gap: 8 }}>
              <StatusChip status={status} />
              <RatingBadge rating={rating} />
            </div>
            {item.genres && <p className="muted small">{item.genres}</p>}
            <p className="muted small">
              {item.year ? `${item.year} · ` : ''}Adicionado em {fmtDate(item.added_at)}
            </p>
          </div>
          <button
            type="button"
            className="icon-btn modal-close"
            onClick={onClose}
            aria-label="Fechar"
          >
            <Icon name="x" size={18} />
          </button>
        </div>

        <div className="modal-body">
          <div>
            <p className="field" style={{ marginBottom: 8 }}>
              Status
            </p>
            <div className="status-picker" role="group" aria-label="Status">
              {MEDIA_STATUSES[kind].map((s) => (
                <button
                  key={s}
                  type="button"
                  className={`${statusClass(s)}${status === s ? ' selected' : ''}`}
                  aria-pressed={status === s}
                  onClick={() => setStatus(s)}
                >
                  {s}
                </button>
              ))}
            </div>
          </div>

          <div>
            <p className="field" style={{ marginBottom: 4 }}>
              Sua nota
            </p>
            <div className="rating-picker" role="group" aria-label="Nota de 1 a 10">
              {Array.from({ length: 10 }, (_, i) => i + 1).map((n) => (
                <button
                  key={n}
                  type="button"
                  className={rating != null && n <= rating ? 'on' : ''}
                  aria-label={`Nota ${n}`}
                  aria-pressed={rating === n}
                  onClick={() => setRating(n)}
                >
                  <Icon name="star" size={22} filled={rating != null && n <= rating} />
                </button>
              ))}
              {rating != null && (
                <>
                  <span className="rating-value">{rating}/10</span>
                  <button type="button" className="rating-clear" onClick={() => setRating(null)}>
                    limpar
                  </button>
                </>
              )}
            </div>
          </div>

          {kind === 'series' && (
            <div className="field-grid">
              <label className="field">
                Temporada atual
                <input
                  type="number"
                  min={0}
                  value={season}
                  onChange={(e) => setSeason(e.target.value)}
                />
              </label>
              <label className="field">
                Episódio atual
                <input
                  type="number"
                  min={0}
                  value={episode}
                  onChange={(e) => setEpisode(e.target.value)}
                />
              </label>
            </div>
          )}

          {kind === 'books' && (
            <label className="field">
              Página atual{item.total_pages ? ` (de ${fmtNumber(item.total_pages)})` : ''}
              <input
                type="number"
                min={0}
                max={item.total_pages ?? undefined}
                value={page}
                onChange={(e) => setPage(e.target.value)}
              />
              {item.total_pages && page !== '' && (
                <>
                  <ProgressBar
                    value={(Number(page) / item.total_pages) * 100}
                    label="Progresso de leitura"
                  />
                  <span className="progress-label">
                    {Math.min(100, Math.round((Number(page) / item.total_pages) * 100))}% do livro
                  </span>
                </>
              )}
            </label>
          )}

          {kind === 'games' && (
            <>
              <label className="field">
                Horas jogadas
                <input
                  type="number"
                  min={0}
                  value={hours}
                  onChange={(e) => setHours(e.target.value)}
                />
              </label>
              <label className="checkbox-field">
                <input
                  type="checkbox"
                  checked={platinum}
                  onChange={(e) => setPlatinum(e.target.checked)}
                />
                <Icon name="trophy" size={18} />
                Platina conquistada
              </label>
            </>
          )}

          <label className="field">
            Review
            <textarea
              rows={3}
              value={review}
              onChange={(e) => setReview(e.target.value)}
              placeholder="O que você achou?"
            />
          </label>

          {error && <p className="error-text">{error}</p>}

          <div className="modal-actions">
            <button type="button" className="btn btn-danger" onClick={remove} disabled={busy}>
              <Icon name="trash" size={16} />
              Remover
            </button>
            <span className="spacer" />
            <button type="button" className="btn" onClick={onClose} disabled={busy}>
              Cancelar
            </button>
            <button type="submit" className="btn btn-primary" disabled={busy}>
              {busy ? 'Salvando…' : 'Salvar'}
            </button>
          </div>
        </div>
      </form>
    </div>
  )
}
