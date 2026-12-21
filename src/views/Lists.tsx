import { useCallback, useEffect, useState } from 'react'
import { supabase } from '../lib/supabase'
import {
  MEDIA_LABELS,
  MEDIA_TABLES,
  mediaTitle,
  type MediaKind,
  type MediaRow,
} from '../lib/types'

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

export default function Lists({ userId }: { userId: string }) {
  const [lists, setLists] = useState<CustomList[]>([])
  const [name, setName] = useState('')
  const [description, setDescription] = useState('')
  const [open, setOpen] = useState<CustomList | null>(null)
  const [items, setItems] = useState<ListItem[]>([])
  const [titles, setTitles] = useState<Record<string, string>>({})
  const [kind, setKind] = useState<MediaKind>('movies')
  const [library, setLibrary] = useState<MediaRow[]>([])
  const [error, setError] = useState<string | null>(null)

  const load = useCallback(async () => {
    const { data, error } = await supabase
      .from('custom_lists')
      .select('*')
      .eq('user_id', userId)
      .order('created_at', { ascending: false })
    if (error) setError(error.message)
    setLists((data ?? []) as CustomList[])
  }, [userId])

  useEffect(() => {
    load()
  }, [load])

  async function create(event: React.FormEvent) {
    event.preventDefault()
    const { error } = await supabase.from('custom_lists').insert({
      user_id: userId,
      name: name.trim(),
      description: description.trim() || null,
    })
    if (error) setError(error.message)
    else {
      setName('')
      setDescription('')
      load()
    }
  }

  async function removeList(list: CustomList) {
    if (!window.confirm(`Excluir a lista "${list.name}"?`)) return
    await supabase.from('custom_list_items').delete().eq('list_id', list.id)
    await supabase.from('custom_lists').delete().eq('id', list.id)
    if (open?.id === list.id) setOpen(null)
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
    const found: Record<string, string> = {}
    await Promise.all(
      KINDS.map(async (k) => {
        const ids = rows
          .filter((r) => r.media_type === k.slice(0, -1) || r.media_type === k)
          .map((r) => r.media_entry_id)
        if (ids.length === 0) return
        const { data: media } = await supabase
          .from(MEDIA_TABLES[k])
          .select('id,title,game_name')
          .in('id', ids)
        for (const row of (media ?? []) as MediaRow[]) found[row.id] = mediaTitle(row)
      }),
    )
    setTitles(found)
  }, [])

  async function openList(list: CustomList) {
    setOpen(list)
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
      media_type: kind.slice(0, -1),
    })
    if (error) setError(error.message)
    else loadItems(open)
  }

  async function removeItem(item: ListItem) {
    await supabase.from('custom_list_items').delete().eq('id', item.id)
    if (open) loadItems(open)
  }

  return (
    <section>
      <form className="card inline" onSubmit={create}>
        <h2>Nova lista</h2>
        <label>
          Nome
          <input value={name} onChange={(e) => setName(e.target.value)} required />
        </label>
        <label>
          Descrição (opcional)
          <input value={description} onChange={(e) => setDescription(e.target.value)} />
        </label>
        <button type="submit" className="primary">
          Criar lista
        </button>
      </form>

      {error && <p className="error">{error}</p>}

      {lists.length === 0 ? (
        <p className="muted">Você ainda não tem listas.</p>
      ) : (
        <ul className="posts">
          {lists.map((list) => (
            <li key={list.id} className="post">
              <div className="post-head">
                <strong>{list.name}</strong>
                <span className="spacer" />
                <button type="button" onClick={() => openList(list)}>
                  Abrir
                </button>
                <button type="button" className="danger" onClick={() => removeList(list)}>
                  Excluir
                </button>
              </div>
              {list.description && <p className="muted">{list.description}</p>}
            </li>
          ))}
        </ul>
      )}

      {open && (
        <div className="card inline">
          <h2>{open.name}</h2>
          {items.length === 0 ? (
            <p className="muted">Lista vazia. Adicione itens da sua biblioteca abaixo.</p>
          ) : (
            <ul className="simple-list">
              {items.map((item) => (
                <li key={item.id}>
                  <span>
                    {titles[item.media_entry_id] ?? 'Item'} ({item.media_type ?? ''})
                  </span>
                  <button type="button" className="link danger-text" onClick={() => removeItem(item)}>
                    Remover
                  </button>
                </li>
              ))}
            </ul>
          )}

          <nav className="tabs">
            {KINDS.map((k) => (
              <button
                key={k}
                type="button"
                className={k === kind ? 'active' : ''}
                onClick={() => setKind(k)}
              >
                {MEDIA_LABELS[k]}
              </button>
            ))}
          </nav>
          <ul className="simple-list">
            {library.map((row) => (
              <li key={row.id}>
                <span>{mediaTitle(row)}</span>
                <button type="button" className="link" onClick={() => addItem(row)}>
                  Adicionar
                </button>
              </li>
            ))}
          </ul>
        </div>
      )}
    </section>
  )
}
