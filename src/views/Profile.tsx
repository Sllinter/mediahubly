import { useCallback, useEffect, useState } from 'react'
import { supabase } from '../lib/supabase'
import { MEDIA_LABELS, MEDIA_TABLES, type MediaKind, type Profile } from '../lib/types'

const KINDS = Object.keys(MEDIA_TABLES) as MediaKind[]

export default function ProfileView({ userId }: { userId: string }) {
  const [profile, setProfile] = useState<Profile | null>(null)
  const [name, setName] = useState('')
  const [bio, setBio] = useState('')
  const [avatarUrl, setAvatarUrl] = useState('')
  const [counts, setCounts] = useState<Record<string, number>>({})
  const [followers, setFollowers] = useState(0)
  const [following, setFollowing] = useState(0)
  const [notice, setNotice] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)

  const load = useCallback(async () => {
    const { data } = await supabase.from('profiles').select('*').eq('id', userId).single()
    const row = data as Profile | null
    setProfile(row)
    setName(row?.name ?? '')
    setBio(row?.bio ?? '')
    setAvatarUrl(row?.avatar_url ?? '')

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

    const [a, b] = await Promise.all([
      supabase
        .from('user_follows')
        .select('follower_id', { count: 'exact', head: true })
        .eq('following_id', userId),
      supabase
        .from('user_follows')
        .select('following_id', { count: 'exact', head: true })
        .eq('follower_id', userId),
    ])
    setFollowers(a.count ?? 0)
    setFollowing(b.count ?? 0)
  }, [userId])

  useEffect(() => {
    load()
  }, [load])

  async function save(event: React.FormEvent) {
    event.preventDefault()
    setError(null)
    setNotice(null)
    const { error } = await supabase
      .from('profiles')
      .upsert({
        id: userId,
        name: name.trim(),
        bio: bio.trim() || null,
        avatar_url: avatarUrl.trim() || null,
        updated_at: new Date().toISOString(),
      })
    if (error) setError(error.message)
    else {
      setNotice('Perfil salvo.')
      load()
    }
  }

  return (
    <section>
      <div className="card inline">
        <div className="profile-head">
          {profile?.avatar_url ? (
            <img className="avatar" src={profile.avatar_url} alt="" />
          ) : (
            <div className="avatar placeholder">{(profile?.name ?? '?').slice(0, 1)}</div>
          )}
          <div>
            <h2>{profile?.name ?? 'Seu perfil'}</h2>
            <p className="muted">
              {followers} seguidores · seguindo {following}
              {profile?.is_premium ? ' · Premium' : ''}
            </p>
            <p className="muted">
              {KINDS.map((k) => `${counts[k] ?? 0} ${MEDIA_LABELS[k].toLowerCase()}`).join(' · ')}
            </p>
          </div>
        </div>

        <form onSubmit={save} className="stack">
          <label>
            Nome
            <input value={name} onChange={(e) => setName(e.target.value)} required />
          </label>
          <label>
            Bio
            <textarea rows={3} value={bio} onChange={(e) => setBio(e.target.value)} />
          </label>
          <label>
            URL do avatar
            <input value={avatarUrl} onChange={(e) => setAvatarUrl(e.target.value)} />
          </label>
          {error && <p className="error">{error}</p>}
          {notice && <p className="notice">{notice}</p>}
          <button type="submit" className="primary">
            Salvar perfil
          </button>
        </form>
      </div>

      <People userId={userId} />
      <Notifications userId={userId} />
    </section>
  )
}

function People({ userId }: { userId: string }) {
  const [query, setQuery] = useState('')
  const [people, setPeople] = useState<Profile[]>([])
  const [followingIds, setFollowingIds] = useState<Set<string>>(new Set())

  const loadFollowing = useCallback(async () => {
    const { data } = await supabase
      .from('user_follows')
      .select('following_id')
      .eq('follower_id', userId)
    setFollowingIds(new Set((data ?? []).map((r) => r.following_id)))
  }, [userId])

  useEffect(() => {
    loadFollowing()
  }, [loadFollowing])

  async function search(event: React.FormEvent) {
    event.preventDefault()
    const { data } = await supabase
      .from('profiles')
      .select('*')
      .ilike('name', `%${query.trim()}%`)
      .neq('id', userId)
      .limit(20)
    setPeople((data ?? []) as Profile[])
  }

  async function toggle(person: Profile) {
    if (followingIds.has(person.id)) {
      await supabase
        .from('user_follows')
        .delete()
        .eq('follower_id', userId)
        .eq('following_id', person.id)
    } else {
      await supabase
        .from('user_follows')
        .insert({ follower_id: userId, following_id: person.id })
      await supabase.from('notifications').insert({
        user_id: person.id,
        actor_id: userId,
        type: 'follow',
      })
    }
    loadFollowing()
  }

  return (
    <div className="card inline">
      <h2>Encontrar pessoas</h2>
      <form className="toolbar" onSubmit={search}>
        <input
          placeholder="Buscar por nome…"
          value={query}
          onChange={(e) => setQuery(e.target.value)}
          required
        />
        <button type="submit">Buscar</button>
      </form>
      <ul className="simple-list">
        {people.map((person) => (
          <li key={person.id}>
            <span>
              <strong>{person.name ?? 'Usuário'}</strong>
              {person.bio ? <span className="muted"> — {person.bio}</span> : null}
            </span>
            <button type="button" onClick={() => toggle(person)}>
              {followingIds.has(person.id) ? 'Deixar de seguir' : 'Seguir'}
            </button>
          </li>
        ))}
      </ul>
    </div>
  )
}

interface Notification {
  id: string
  actor_id: string | null
  type: string | null
  title: string | null
  message: string | null
  is_read: boolean | null
  created_at: string
}

function Notifications({ userId }: { userId: string }) {
  const [items, setItems] = useState<Notification[]>([])
  const [names, setNames] = useState<Record<string, string>>({})

  const load = useCallback(async () => {
    const { data } = await supabase
      .from('notifications')
      .select('*')
      .eq('user_id', userId)
      .order('created_at', { ascending: false })
      .limit(50)
    const rows = (data ?? []) as Notification[]
    setItems(rows)
    const ids = [...new Set(rows.map((r) => r.actor_id).filter(Boolean))] as string[]
    if (ids.length > 0) {
      const { data: profiles } = await supabase.from('profiles').select('id,name').in('id', ids)
      setNames(
        Object.fromEntries((profiles ?? []).map((p) => [p.id, p.name ?? 'Alguém'])),
      )
    }
  }, [userId])

  useEffect(() => {
    load()
  }, [load])

  async function markAllRead() {
    await supabase
      .from('notifications')
      .update({ is_read: true })
      .eq('user_id', userId)
      .eq('is_read', false)
    load()
  }

  const describe = (n: Notification) => {
    if (n.message) return n.message
    const actor = n.actor_id ? (names[n.actor_id] ?? 'Alguém') : 'Alguém'
    if (n.type === 'like') return `${actor} curtiu seu post.`
    if (n.type === 'comment') return `${actor} comentou no seu post.`
    if (n.type === 'follow') return `${actor} começou a seguir você.`
    return n.title ?? 'Nova notificação.'
  }

  return (
    <div className="card inline">
      <div className="post-head">
        <h2>Notificações</h2>
        <span className="spacer" />
        {items.some((n) => !n.is_read) && (
          <button type="button" onClick={markAllRead}>
            Marcar todas como lidas
          </button>
        )}
      </div>
      {items.length === 0 ? (
        <p className="muted">Nenhuma notificação.</p>
      ) : (
        <ul className="simple-list">
          {items.map((n) => (
            <li key={n.id} className={n.is_read ? '' : 'unread'}>
              <span>{describe(n)}</span>
              <span className="muted">{new Date(n.created_at).toLocaleDateString('pt-BR')}</span>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
