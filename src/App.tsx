import { useEffect, useState } from 'react'
import type { Session } from '@supabase/supabase-js'
import { supabase } from './lib/supabase'
import { MEDIA_TABLES, type MediaKind, type Profile } from './lib/types'

const TABS: { kind: MediaKind; label: string }[] = [
  { kind: 'movies', label: 'Filmes' },
  { kind: 'series', label: 'Séries' },
  { kind: 'games', label: 'Jogos' },
  { kind: 'books', label: 'Livros' },
]

interface MediaRow {
  id: string
  title: string | null
  game_name?: string | null
  poster_url?: string | null
  cover_url?: string | null
  game_cover_url?: string | null
  status: string | null
  user_rating: number | null
}

export default function App() {
  const [session, setSession] = useState<Session | null>(null)
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    supabase.auth.getSession().then(({ data }) => {
      setSession(data.session)
      setLoading(false)
    })
    const { data: listener } = supabase.auth.onAuthStateChange((_event, next) => {
      setSession(next)
    })
    return () => listener.subscription.unsubscribe()
  }, [])

  if (loading) return <main className="center">Carregando…</main>
  if (!session) return <Login />
  return <Library userId={session.user.id} />
}

function Login() {
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  async function submit(event: React.FormEvent) {
    event.preventDefault()
    setBusy(true)
    setError(null)
    const { error } = await supabase.auth.signInWithPassword({ email, password })
    if (error) setError(error.message)
    setBusy(false)
  }

  return (
    <main className="center">
      <form className="card" onSubmit={submit}>
        <h1>MediaTrackly</h1>
        <p>Entre com a conta que você já tinha no app.</p>
        <label>
          E-mail
          <input type="email" value={email} onChange={(e) => setEmail(e.target.value)} required />
        </label>
        <label>
          Senha
          <input
            type="password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            required
          />
        </label>
        {error && <p className="error">{error}</p>}
        <button type="submit" disabled={busy}>
          {busy ? 'Entrando…' : 'Entrar'}
        </button>
      </form>
    </main>
  )
}

function Library({ userId }: { userId: string }) {
  const [tab, setTab] = useState<MediaKind>('movies')
  const [profile, setProfile] = useState<Profile | null>(null)
  const [items, setItems] = useState<MediaRow[]>([])
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    supabase
      .from('profiles')
      .select('*')
      .eq('id', userId)
      .single()
      .then(({ data }) => setProfile(data as Profile | null))
  }, [userId])

  useEffect(() => {
    setLoading(true)
    setError(null)
    supabase
      .from(MEDIA_TABLES[tab])
      .select('*')
      .eq('user_id', userId)
      .order('added_at', { ascending: false })
      .then(({ data, error }) => {
        if (error) setError(error.message)
        setItems((data ?? []) as MediaRow[])
        setLoading(false)
      })
  }, [tab, userId])

  return (
    <main className="layout">
      <header>
        <h1>MediaTrackly</h1>
        <div className="header-actions">
          {profile?.name && <span>{profile.name}</span>}
          <button type="button" onClick={() => supabase.auth.signOut()}>
            Sair
          </button>
        </div>
      </header>

      <nav className="tabs">
        {TABS.map(({ kind, label }) => (
          <button
            key={kind}
            type="button"
            className={kind === tab ? 'active' : ''}
            onClick={() => setTab(kind)}
          >
            {label}
          </button>
        ))}
      </nav>

      {error && <p className="error">{error}</p>}
      {loading ? (
        <p>Carregando…</p>
      ) : items.length === 0 ? (
        <p>Nada por aqui ainda.</p>
      ) : (
        <ul className="grid">
          {items.map((item) => {
            const cover = item.poster_url ?? item.cover_url ?? item.game_cover_url
            return (
              <li key={item.id} className="media-card">
                {cover ? <img src={cover} alt="" loading="lazy" /> : <div className="no-cover" />}
                <strong>{item.title ?? item.game_name ?? 'Sem título'}</strong>
                <span>
                  {item.status ?? ''}
                  {item.user_rating != null ? ` · ★ ${item.user_rating}` : ''}
                </span>
              </li>
            )
          })}
        </ul>
      )}
    </main>
  )
}
