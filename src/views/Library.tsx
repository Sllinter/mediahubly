import { useCallback, useEffect, useState } from 'react'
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

const KINDS = Object.keys(MEDIA_TABLES) as MediaKind[]

export default function Library({ userId }: { userId: string }) {
  const [kind, setKind] = useState<MediaKind>('movies')
  const [statusFilter, setStatusFilter] = useState<string>('Todos')
  const [query, setQuery] = useState('')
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

  const visible = items.filter(
    (item) =>
      (statusFilter === 'Todos' || item.status === statusFilter) &&
      mediaTitle(item).toLowerCase().includes(query.toLowerCase()),
  )

  return (
    <section>
      <nav className="tabs">
        {KINDS.map((k) => (
          <button
            key={k}
            type="button"
            className={k === kind ? 'active' : ''}
            onClick={() => {
              setKind(k)
              setStatusFilter('Todos')
            }}
          >
            {MEDIA_LABELS[k]}
            {counts[k] != null ? ` (${counts[k]})` : ''}
          </button>
        ))}
      </nav>

      <div className="toolbar">
        <input
          placeholder={`Buscar em ${MEDIA_LABELS[kind].toLowerCase()}…`}
          value={query}
          onChange={(e) => setQuery(e.target.value)}
        />
        <select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
          <option>Todos</option>
          {MEDIA_STATUSES[kind].map((s) => (
            <option key={s}>{s}</option>
          ))}
        </select>
      </div>

      {error && <p className="error">{error}</p>}
      {loading ? (
        <p>Carregando…</p>
      ) : visible.length === 0 ? (
        <p className="muted">
          Nada por aqui ainda. Use a aba Descobrir para adicionar{' '}
          {MEDIA_LABELS[kind].toLowerCase()}.
        </p>
      ) : (
        <ul className="grid">
          {visible.map((item) => {
            const cover = mediaCover(item)
            return (
              <li key={item.id}>
                <button type="button" className="media-card" onClick={() => setEditing(item)}>
                  {cover ? (
                    <img src={cover} alt="" loading="lazy" />
                  ) : (
                    <div className="no-cover">{mediaTitle(item).slice(0, 1)}</div>
                  )}
                  <strong>{mediaTitle(item)}</strong>
                  <span>
                    {item.status ?? ''}
                    {item.user_rating != null ? ` · ★ ${item.user_rating}/10` : ''}
                    {kind === 'series' && item.current_season != null
                      ? ` · T${item.current_season}E${item.current_episode ?? '?'}`
                      : ''}
                    {kind === 'books' && item.current_page != null
                      ? ` · pág. ${item.current_page}${item.total_pages ? `/${item.total_pages}` : ''}`
                      : ''}
                  </span>
                </button>
              </li>
            )
          })}
        </ul>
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
  const [status, setStatus] = useState(item.status ?? MEDIA_STATUSES[kind][0])
  const [rating, setRating] = useState(item.user_rating?.toString() ?? '')
  const [review, setReview] = useState(item.review ?? '')
  const [season, setSeason] = useState(item.current_season?.toString() ?? '')
  const [episode, setEpisode] = useState(item.current_episode?.toString() ?? '')
  const [page, setPage] = useState(item.current_page?.toString() ?? '')
  const [hours, setHours] = useState(item.hours_played?.toString() ?? '')
  const [platinum, setPlatinum] = useState(Boolean(item.platinum_earned))
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  const num = (v: string) => (v.trim() === '' ? null : Number(v))

  async function save(event: React.FormEvent) {
    event.preventDefault()
    setBusy(true)
    setError(null)
    const patch: Record<string, unknown> = {
      status,
      user_rating: num(rating),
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
    if (error) setError(error.message)
    else onSaved()
  }

  async function remove() {
    if (!window.confirm(`Remover "${mediaTitle(item)}" da sua biblioteca?`)) return
    setBusy(true)
    const { error } = await supabase.from(MEDIA_TABLES[kind]).delete().eq('id', item.id)
    setBusy(false)
    if (error) setError(error.message)
    else onSaved()
  }

  return (
    <div className="modal-backdrop" onClick={onClose}>
      <form className="modal" onClick={(e) => e.stopPropagation()} onSubmit={save}>
        <h2>{mediaTitle(item)}</h2>
        {item.genres && <p className="muted">{item.genres}</p>}
        <label>
          Status
          <select value={status} onChange={(e) => setStatus(e.target.value)}>
            {MEDIA_STATUSES[kind].map((s) => (
              <option key={s}>{s}</option>
            ))}
          </select>
        </label>
        <label>
          Nota (1 a 10)
          <input
            type="number"
            min={1}
            max={10}
            value={rating}
            onChange={(e) => setRating(e.target.value)}
          />
        </label>
        {kind === 'series' && (
          <div className="row">
            <label>
              Temporada atual
              <input type="number" min={0} value={season} onChange={(e) => setSeason(e.target.value)} />
            </label>
            <label>
              Episódio atual
              <input type="number" min={0} value={episode} onChange={(e) => setEpisode(e.target.value)} />
            </label>
          </div>
        )}
        {kind === 'books' && (
          <label>
            Página atual{item.total_pages ? ` (de ${item.total_pages})` : ''}
            <input type="number" min={0} value={page} onChange={(e) => setPage(e.target.value)} />
          </label>
        )}
        {kind === 'games' && (
          <>
            <label>
              Horas jogadas
              <input type="number" min={0} value={hours} onChange={(e) => setHours(e.target.value)} />
            </label>
            <label className="checkbox">
              <input
                type="checkbox"
                checked={platinum}
                onChange={(e) => setPlatinum(e.target.checked)}
              />
              Platina conquistada
            </label>
          </>
        )}
        <label>
          Review
          <textarea rows={3} value={review} onChange={(e) => setReview(e.target.value)} />
        </label>
        {error && <p className="error">{error}</p>}
        <div className="row actions">
          <button type="button" className="danger" onClick={remove} disabled={busy}>
            Remover
          </button>
          <span className="spacer" />
          <button type="button" onClick={onClose} disabled={busy}>
            Cancelar
          </button>
          <button type="submit" className="primary" disabled={busy}>
            {busy ? 'Salvando…' : 'Salvar'}
          </button>
        </div>
      </form>
    </div>
  )
}
