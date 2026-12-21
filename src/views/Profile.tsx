import { useCallback, useEffect, useState } from 'react'
import { supabase } from '../lib/supabase'
import { MEDIA_LABELS, MEDIA_TABLES, type MediaKind, type Profile } from '../lib/types'
import {
  EmptyState,
  Icon,
  PageHeader,
  fmtNumber,
  fmtRelative,
  initials,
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
const DONE = ['Finalizado', 'Assistido', 'Zerado', 'Platinado']

export default function ProfileView({ userId }: { userId: string }) {
  const toast = useToast()
  const [profile, setProfile] = useState<Profile | null>(null)
  const [name, setName] = useState('')
  const [bio, setBio] = useState('')
  const [avatarUrl, setAvatarUrl] = useState('')
  const [counts, setCounts] = useState<Record<string, number>>({})
  const [finished, setFinished] = useState(0)
  const [avgRating, setAvgRating] = useState<number | null>(null)
  const [followers, setFollowers] = useState(0)
  const [following, setFollowing] = useState(0)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const load = useCallback(async () => {
    const { data } = await supabase.from('profiles').select('*').eq('id', userId).single()
    const row = data as Profile | null
    setProfile(row)
    setName(row?.name ?? '')
    setBio(row?.bio ?? '')
    setAvatarUrl(row?.avatar_url ?? '')

    const perKind = await Promise.all(
      KINDS.map(async (k) => {
        const { data: rows } = await supabase
          .from(MEDIA_TABLES[k])
          .select('status,user_rating')
          .eq('user_id', userId)
        return { kind: k, rows: rows ?? [] }
      }),
    )
    setCounts(Object.fromEntries(perKind.map(({ kind, rows }) => [kind, rows.length])))
    const all = perKind.flatMap(({ rows }) => rows)
    setFinished(all.filter((r) => r.status && DONE.includes(r.status)).length)
    const rated = all.filter((r) => r.user_rating != null)
    setAvgRating(
      rated.length
        ? rated.reduce((sum, r) => sum + (r.user_rating ?? 0), 0) / rated.length
        : null,
    )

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
    setSaving(true)
    setError(null)
    const { error } = await supabase.from('profiles').upsert({
      id: userId,
      name: name.trim(),
      bio: bio.trim() || null,
      avatar_url: avatarUrl.trim() || null,
      updated_at: new Date().toISOString(),
    })
    setSaving(false)
    if (error) {
      setError(error.message)
      toast('Não consegui salvar o perfil.', 'error')
    } else {
      toast('Perfil salvo.')
      load()
    }
  }

  const total = KINDS.reduce((sum, k) => sum + (counts[k] ?? 0), 0)

  return (
    <section>
      <PageHeader title="Perfil" subtitle="Sua identidade e seus números no MediaTrackly" />

      <div className="profile-hero">
        <div className="profile-head">
          {profile?.avatar_url ? (
            <img className="avatar" src={profile.avatar_url} alt="" />
          ) : (
            <span className="avatar avatar-placeholder" aria-hidden="true">
              {initials(profile?.name)}
            </span>
          )}
          <div style={{ minWidth: 0 }}>
            <h2>
              {profile?.name ?? 'Seu perfil'}
              {profile?.is_premium && <span className="badge">Premium</span>}
            </h2>
            {profile?.bio && <p className="profile-bio">{profile.bio}</p>}
            <div className="profile-social">
              <span>
                <strong>{fmtNumber(total)}</strong> na biblioteca
              </span>
              <span>
                <strong>{fmtNumber(followers)}</strong>{' '}
                {followers === 1 ? 'seguidor' : 'seguidores'}
              </span>
              <span>
                seguindo <strong>{fmtNumber(following)}</strong>
              </span>
            </div>
          </div>
        </div>
      </div>

      <div className="stats-row">
        {KINDS.map((k) => (
          <div key={k} className="stat-card">
            <span className="stat-icon">
              <Icon name={KIND_ICONS[k]} size={20} />
            </span>
            <span className="stat-value">{fmtNumber(counts[k] ?? 0)}</span>
            <span className="stat-label">{MEDIA_LABELS[k]}</span>
          </div>
        ))}
      </div>
      <div className="stats-row" style={{ marginTop: -10 }}>
        <div className="stat-card">
          <span className="stat-icon">
            <Icon name="check" size={20} />
          </span>
          <span className="stat-value">{fmtNumber(finished)}</span>
          <span className="stat-label">Finalizados</span>
        </div>
        <div className="stat-card">
          <span className="stat-icon">
            <Icon name="star" size={20} />
          </span>
          <span className="stat-value">
            {avgRating != null
              ? avgRating.toLocaleString('pt-BR', {
                  minimumFractionDigits: 1,
                  maximumFractionDigits: 1,
                })
              : '—'}
          </span>
          <span className="stat-label">Nota média</span>
        </div>
        <div className="stat-card">
          <span className="stat-icon">
            <Icon name="library" size={20} />
          </span>
          <span className="stat-value">{fmtNumber(total)}</span>
          <span className="stat-label">Total na coleção</span>
        </div>
        <div className="stat-card">
          <span className="stat-icon">
            <Icon name="user" size={20} />
          </span>
          <span className="stat-value">{fmtNumber(followers + following)}</span>
          <span className="stat-label">Conexões</span>
        </div>
      </div>

      <form className="card stack" onSubmit={save}>
        <h3>Editar perfil</h3>
        <label className="field">
          Nome
          <input value={name} onChange={(e) => setName(e.target.value)} required />
        </label>
        <label className="field">
          Bio
          <textarea
            rows={3}
            value={bio}
            onChange={(e) => setBio(e.target.value)}
            placeholder="Conte um pouco do que você curte…"
          />
        </label>
        <label className="field">
          URL do avatar
          <input
            value={avatarUrl}
            onChange={(e) => setAvatarUrl(e.target.value)}
            placeholder="https://…"
            inputMode="url"
          />
        </label>
        {error && <p className="error-text">{error}</p>}
        <div>
          <button type="submit" className="btn btn-primary" disabled={saving}>
            {saving ? 'Salvando…' : 'Salvar perfil'}
          </button>
        </div>
      </form>

      <People userId={userId} />
      <Notifications userId={userId} />
    </section>
  )
}

function People({ userId }: { userId: string }) {
  const toast = useToast()
  const [query, setQuery] = useState('')
  const [people, setPeople] = useState<Profile[]>([])
  const [searched, setSearched] = useState(false)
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
    setSearched(true)
  }

  async function toggle(person: Profile) {
    if (followingIds.has(person.id)) {
      await supabase
        .from('user_follows')
        .delete()
        .eq('follower_id', userId)
        .eq('following_id', person.id)
      toast(`Você deixou de seguir ${person.name ?? 'essa pessoa'}.`, 'info')
    } else {
      await supabase
        .from('user_follows')
        .insert({ follower_id: userId, following_id: person.id })
      await supabase.from('notifications').insert({
        user_id: person.id,
        actor_id: userId,
        type: 'follow',
      })
      toast(`Agora você segue ${person.name ?? 'essa pessoa'}.`)
    }
    loadFollowing()
  }

  return (
    <>
      <h3 className="section-title">
        <Icon name="search" size={19} />
        Encontrar pessoas
      </h3>
      <div className="card stack">
        <form className="toolbar" style={{ marginBottom: 0 }} onSubmit={search}>
          <div className="search-box">
            <Icon name="search" size={17} />
            <input
              placeholder="Buscar por nome…"
              value={query}
              onChange={(e) => setQuery(e.target.value)}
              aria-label="Buscar pessoas por nome"
              required
            />
          </div>
          <button type="submit" className="btn btn-primary">
            Buscar
          </button>
        </form>

        {searched && people.length === 0 && (
          <p className="muted small">Ninguém encontrado com "{query}".</p>
        )}

        {people.length > 0 && (
          <ul className="simple-list">
            {people.map((person) => (
              <li key={person.id} className="simple-item person-card">
                {person.avatar_url ? (
                  <img
                    className="avatar"
                    src={person.avatar_url}
                    alt=""
                    style={{ width: 44, height: 44 }}
                  />
                ) : (
                  <span className="avatar avatar-placeholder" aria-hidden="true">
                    {initials(person.name)}
                  </span>
                )}
                <span className="grow">
                  <strong>{person.name ?? 'Usuário'}</strong>
                  {person.bio && <span className="bio">{person.bio}</span>}
                </span>
                <button
                  type="button"
                  className={`btn btn-sm${followingIds.has(person.id) ? '' : ' btn-primary'}`}
                  onClick={() => toggle(person)}
                >
                  {followingIds.has(person.id) ? 'Deixar de seguir' : 'Seguir'}
                </button>
              </li>
            ))}
          </ul>
        )}
      </div>
    </>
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
  const [loading, setLoading] = useState(true)

  const load = useCallback(async () => {
    const { data } = await supabase
      .from('notifications')
      .select('*')
      .eq('user_id', userId)
      .order('created_at', { ascending: false })
      .limit(50)
    const rows = (data ?? []) as Notification[]
    setItems(rows)
    setLoading(false)
    const ids = [...new Set(rows.map((r) => r.actor_id).filter(Boolean))] as string[]
    if (ids.length > 0) {
      const { data: profiles } = await supabase.from('profiles').select('id,name').in('id', ids)
      setNames(Object.fromEntries((profiles ?? []).map((p) => [p.id, p.name ?? 'Alguém'])))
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

  const iconFor = (n: Notification): IconName =>
    n.type === 'like' ? 'heart' : n.type === 'comment' ? 'comment' : n.type === 'follow' ? 'user' : 'bell'

  const unread = items.filter((n) => !n.is_read).length

  return (
    <>
      <h3 className="section-title">
        <Icon name="bell" size={19} />
        Notificações
        {unread > 0 && <span className="muted">{unread} não lidas</span>}
      </h3>
      <div className="card stack">
        {unread > 0 && (
          <div className="row">
            <span className="spacer" />
            <button type="button" className="btn btn-sm" onClick={markAllRead}>
              <Icon name="check" size={15} />
              Marcar todas como lidas
            </button>
          </div>
        )}
        {loading ? (
          <p className="muted small">Carregando notificações…</p>
        ) : items.length === 0 ? (
          <EmptyState
            icon="bell"
            title="Nenhuma notificação"
            message="Curtidas, comentários e novos seguidores aparecem aqui."
          />
        ) : (
          <ul className="simple-list">
            {items.map((n) => (
              <li key={n.id} className={`notification-item${n.is_read ? '' : ' unread'}`}>
                <span className="list-icon" style={{ display: 'grid', placeItems: 'center', width: 38, height: 38, borderRadius: 11, background: 'var(--accent-soft)', color: '#c4b5fd', flex: 'none' }}>
                  <Icon name={iconFor(n)} size={18} />
                </span>
                <span style={{ flex: 1, minWidth: 0 }}>{describe(n)}</span>
                <span className="muted small">{fmtRelative(n.created_at)}</span>
                {!n.is_read && <span className="unread-dot" aria-label="Não lida" />}
              </li>
            ))}
          </ul>
        )}
      </div>
    </>
  )
}
