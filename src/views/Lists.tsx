import { useCallback, useEffect, useMemo, useState } from 'react'
import { supabase } from '../lib/supabase'
import {
  MEDIA_LABELS,
  MEDIA_TABLES,
  MEDIA_TYPE,
  kindFromMediaType,
  mediaCover,
  mediaTitle,
  type MediaKind,
  type MediaRow,
} from '../lib/types'
import {
  EmptyState,
  Icon,
  PageHeader,
  RatingBadge,
  SkeletonList,
  StatusChip,
  fmtDate,
  fmtNumber,
  useToast,
  type IconName,
} from '../components/ui'

interface CustomList {
  id: string
  name: string
  description: string | null
  created_at: string
}

interface ListItem {
  id: string
  media_entry_id: string
  media_type: string | null
}

const KINDS = Object.keys(MEDIA_TABLES) as MediaKind[]
const KIND_ICONS: Record<MediaKind, IconName> = {
  movies: 'film',
  series: 'tv',
  books: 'book',
  games: 'gamepad',
}
const ADD_PAGE = 12

export default function Lists({ userId }: { userId: string }) {
  const toast = useToast()
  const [lists, setLists] = useState<CustomList[]>([])
  const [itemCounts, setItemCounts] = useState<Record<string, number>>({})
  const [name, setName] = useState('')
  const [description, setDescription] = useState('')
  const [creating, setCreating] = useState(false)
  const [open, setOpen] = useState<CustomList | null>(null)
  const [items, setItems] = useState<ListItem[]>([])
  const [mediaById, setMediaById] = useState<Record<string, MediaRow>>({})
  const [kind, setKind] = useState<MediaKind>('movies')
  const [library, setLibrary] = useState<MediaRow[]>([])
  const [libraryQuery, setLibraryQuery] = useState('')
  const [showCount, setShowCount] = useState(ADD_PAGE)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)

  const load = useCallback(async () => {
    const { data, error } = await supabase
      .from('custom_lists')
      .select('*')
      .eq('user_id', userId)
      .order('created_at', { ascending: false })
    if (error) setError(error.message)
    const rows = (data ?? []) as CustomList[]
    setLists(rows)
    setLoading(false)
    if (rows.length > 0) {
      const { data: itemRows } = await supabase
        .from('custom_list_items')
        .select('list_id')
        .in(
          'list_id',
          rows.map((r) => r.id),
        )
      const counts: Record<string, number> = {}
      for (const row of itemRows ?? []) counts[row.list_id] = (counts[row.list_id] ?? 0) + 1
      setItemCounts(counts)
    }
  }, [userId])

  useEffect(() => {
    load()
  }, [load])

  async function create(event: React.FormEvent) {
    event.preventDefault()
    if (!name.trim() || creating) return
    setCreating(true)
    const { error } = await supabase.from('custom_lists').insert({
      user_id: userId,
      name: name.trim(),
      description: description.trim() || null,
    })
    setCreating(false)
    if (error) {
      setError(error.message)
      toast('Não consegui criar a lista.', 'error')
    } else {
      toast(`Lista "${name.trim()}" criada.`)
      setName('')
      setDescription('')
      load()
    }
  }

  async function removeList(list: CustomList) {
    if (!window.confirm(`Excluir a lista "${list.name}"?`)) return
    await supabase.from('custom_list_items').delete().eq('list_id', list.id)
    const { error } = await supabase.from('custom_lists').delete().eq('id', list.id)
    if (error) {
      toast('Não consegui excluir a lista.', 'error')
      return
    }
    if (open?.id === list.id) setOpen(null)
    toast(`Lista "${list.name}" excluída.`, 'info')
    load()
  }

  const loadItems = useCallback(async (list: CustomList) => {
    const { data } = await supabase
      .from('custom_list_items')
      .select('*')
      .eq('list_id', list.id)
      .order('added_at', { ascending: true })
    const rows = (data ?? []) as ListItem[]
    setItems(rows)
    const found: Record<string, MediaRow> = {}
    // 1) Resolve pelo media_type (mapa explícito + legados como 'serie').
    await Promise.all(
      KINDS.map(async (k) => {
        const ids = rows
          .filter((r) => kindFromMediaType(r.media_type) === k)
          .map((r) => r.media_entry_id)
        if (ids.length === 0) return
        const { data: media } = await supabase.from(MEDIA_TABLES[k]).select('*').in('id', ids)
        for (const row of (media ?? []) as MediaRow[]) found[row.id] = row
      }),
    )
    // 2) Fallback: ids não resolvidos são buscados nas 4 tabelas,
    // para nunca mostrar "Item" genérico se a mídia existir.
    const unresolved = rows.map((r) => r.media_entry_id).filter((id) => !found[id])
    if (unresolved.length > 0) {
      await Promise.all(
        KINDS.map(async (k) => {
          const { data: media } = await supabase
            .from(MEDIA_TABLES[k])
            .select('*')
            .in('id', unresolved)
          for (const row of (media ?? []) as MediaRow[]) found[row.id] = row
        }),
      )
    }
    setMediaById(found)
  }, [])

  function openList(list: CustomList) {
    setOpen(list)
    setLibraryQuery('')
    setShowCount(ADD_PAGE)
    loadItems(list)
  }

  useEffect(() => {
    if (!open) return
    supabase
      .from(MEDIA_TABLES[kind])
      .select('*')
      .eq('user_id', userId)
      .order('added_at', { ascending: false })
      .then(({ data }) => setLibrary((data ?? []) as MediaRow[]))
  }, [kind, open, userId])

  async function addItem(row: MediaRow) {
    if (!open) return
    const { error } = await supabase.from('custom_list_items').insert({
      list_id: open.id,
      media_entry_id: row.id,
      media_type: MEDIA_TYPE[kind],
    })
    if (error) {
      toast('Não consegui adicionar à lista.', 'error')
    } else {
      toast(`"${mediaTitle(row)}" entrou em "${open.name}".`)
      loadItems(open)
      load()
    }
  }

  async function removeItem(item: ListItem) {
    await supabase.from('custom_list_items').delete().eq('id', item.id)
    if (open) {
      loadItems(open)
      load()
    }
  }

  const inList = useMemo(() => new Set(items.map((i) => i.media_entry_id)), [items])
  const libraryVisible = useMemo(() => {
    const q = libraryQuery.trim().toLowerCase()
    return library.filter((row) => mediaTitle(row).toLowerCase().includes(q))
  }, [library, libraryQuery])

  const openPanel = open ? (
      <div className="card stack" style={{ marginTop: 18 }}>
        <div className="row">
          <h3 style={{ margin: 0 }}>{open.name}</h3>
          <span className="muted small">
            {items.length} {items.length === 1 ? 'item' : 'itens'}
          </span>
          <span className="spacer" />
          <button type="button" className="icon-btn" onClick={() => setOpen(null)} aria-label="Fechar lista">
            <Icon name="x" size={18} />
          </button>
        </div>

        {items.length === 0 ? (
          <EmptyState
            icon="list"
            title="Lista vazia"
            message="Adicione itens da sua biblioteca logo abaixo."
          />
        ) : (
          <ul className="simple-list">
            {items.map((item) => {
              const media = mediaById[item.media_entry_id]
              const cover = media ? mediaCover(media) : null
              return (
                <li key={item.id} className="simple-item">
                  {cover ? (
                    <img src={cover} alt="" loading="lazy" />
                  ) : (
                    <span className="no-cover">
                      {(media ? mediaTitle(media) : 'I').slice(0, 1)}
                    </span>
                  )}
                  <span className="grow">
                    <strong>{media ? mediaTitle(media) : 'Item'}</strong>
                    <span className="media-meta">
                      {kindFromMediaType(item.media_type) ? MEDIA_LABELS[kindFromMediaType(item.media_type)!] : ''}
                      {media?.year ? ` · ${media.year}` : ''}
                    </span>
                  </span>
                  {media && <StatusChip status={media.status} />}
                  {media && <RatingBadge rating={media.user_rating} />}
                  <button
                    type="button"
                    className="icon-btn"
                    onClick={() => removeItem(item)}
                    aria-label={`Remover ${media ? mediaTitle(media) : 'item'} da lista`}
                  >
                    <Icon name="x" size={16} />
                  </button>
                </li>
              )
            })}
          </ul>
        )}

        <h3 className="section-title" style={{ margin: '8px 0 0' }}>
          <Icon name="plus" size={19} />
          Adicionar da biblioteca
        </h3>

        <nav className="segmented" aria-label="Tipo de mídia" style={{ marginBottom: 12 }}>
          {KINDS.map((k) => (
            <button
              key={k}
              type="button"
              className={k === kind ? 'active' : ''}
              aria-pressed={k === kind}
              onClick={() => {
                setKind(k)
                setShowCount(ADD_PAGE)
              }}
            >
              <Icon name={KIND_ICONS[k]} size={16} />
              {MEDIA_LABELS[k]}
            </button>
          ))}
        </nav>

        <div className="search-box">
          <Icon name="search" size={17} />
          <input
            placeholder={`Buscar em ${MEDIA_LABELS[kind].toLowerCase()}…`}
            value={libraryQuery}
            onChange={(e) => {
              setLibraryQuery(e.target.value)
              setShowCount(ADD_PAGE)
            }}
            aria-label="Buscar na biblioteca"
          />
        </div>

        {libraryVisible.length === 0 ? (
          <p className="muted small">
            Nada em {MEDIA_LABELS[kind]} para adicionar
            {libraryQuery ? ` com "${libraryQuery}"` : ''}.
          </p>
        ) : (
          <>
            <ul className="simple-list">
              {libraryVisible.slice(0, showCount).map((row) => {
                const cover = mediaCover(row)
                const already = inList.has(row.id)
                return (
                  <li key={row.id} className="simple-item">
                    {cover ? (
                      <img src={cover} alt="" loading="lazy" />
                    ) : (
                      <span className="no-cover">{mediaTitle(row).slice(0, 1)}</span>
                    )}
                    <span className="grow">
                      <strong>{mediaTitle(row)}</strong>
                      <span className="media-meta">
                        {row.status ?? ''}
                        {row.year ? ` · ${row.year}` : ''}
                      </span>
                    </span>
                    <button
                      type="button"
                      className={`btn btn-sm${already ? '' : ' btn-primary'}`}
                      onClick={() => addItem(row)}
                      disabled={already}
                    >
                      <Icon name={already ? 'check' : 'plus'} size={15} />
                      {already ? 'Na lista' : 'Adicionar'}
                    </button>
                  </li>
                )
              })}
            </ul>
            {libraryVisible.length > showCount && (
              <div className="load-more" style={{ marginTop: 4 }}>
                <button
                  type="button"
                  className="btn"
                  onClick={() => setShowCount((c) => c + ADD_PAGE)}
                >
                  Mostrar mais ({libraryVisible.length - showCount} restantes)
                </button>
              </div>
            )}
          </>
        )}
      </div>
    
  ) : null

  return (
    <section>
      <PageHeader
        title="Listas"
        subtitle="Coleções do seu jeito: maratonas, favoritos, o que der vontade"
      />

      <form className="card stack" onSubmit={create} style={{ marginBottom: 18 }}>
        <h3>Nova lista</h3>
        <div className="field-grid">
          <label className="field">
            Nome
            <input
              value={name}
              onChange={(e) => setName(e.target.value)}
              placeholder="Ex.: Para maratonar no feriado"
              required
            />
          </label>
          <label className="field">
            Descrição (opcional)
            <input
              value={description}
              onChange={(e) => setDescription(e.target.value)}
              placeholder="Do que essa lista trata?"
            />
          </label>
        </div>
        <div>
          <button type="submit" className="btn btn-primary" disabled={creating || !name.trim()}>
            <Icon name="plus" size={16} />
            {creating ? 'Criando…' : 'Criar lista'}
          </button>
        </div>
      </form>

      {error && (
        <p className="error-text" style={{ marginBottom: 16 }}>
          {error}
        </p>
      )}

      {loading ? (
        <SkeletonList count={3} />
      ) : lists.length === 0 ? (
        <EmptyState
          icon="list"
          title="Nenhuma lista ainda"
          message="Crie sua primeira lista acima — favoritos do ano, fila do fim de semana, o que você quiser organizar."
        />
      ) : (
        <ul className="list-grid">
          {lists.map((list) => (
            <li key={list.id} style={open?.id === list.id ? { gridColumn: '1 / -1' } : undefined}>
              <div className="card list-card">
                <span className="list-icon">
                  <Icon name="list" size={22} />
                </span>
                <h3>{list.name}</h3>
                {list.description && <p className="muted small">{list.description}</p>}
                <p className="muted small">
                  {fmtNumber(itemCounts[list.id] ?? 0)}{' '}
                  {(itemCounts[list.id] ?? 0) === 1 ? 'item' : 'itens'} · criada em{' '}
                  {fmtDate(list.created_at)}
                </p>
                <div className="row" style={{ marginTop: 4 }}>
                  <button
                    type="button"
                    className={`btn btn-sm${open?.id === list.id ? '' : ' btn-primary'}`}
                    onClick={() => (open?.id === list.id ? setOpen(null) : openList(list))}
                  >
                    {open?.id === list.id ? 'Fechar' : 'Abrir'}
                  </button>
                  <button
                    type="button"
                    className="btn btn-sm btn-danger"
                    onClick={() => removeList(list)}
                  >
                    <Icon name="trash" size={15} />
                    Excluir
                  </button>
                </div>
              </div>
              {open?.id === list.id && openPanel}
            </li>
          ))}
        </ul>
      )}

    </section>
  )
}
