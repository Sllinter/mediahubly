import { useEffect, useState } from 'react'
import type { Session } from '@supabase/supabase-js'
import { supabase } from './lib/supabase'
import Auth from './views/Auth'
import Library from './views/Library'
import Discover from './views/Discover'
import Feed from './views/Feed'
import Lists from './views/Lists'
import ProfileView from './views/Profile'
import Settings from './views/Settings'

type View = 'library' | 'discover' | 'feed' | 'lists' | 'profile' | 'settings'

const VIEWS: { id: View; label: string }[] = [
  { id: 'library', label: 'Biblioteca' },
  { id: 'discover', label: 'Descobrir' },
  { id: 'feed', label: 'Feed' },
  { id: 'lists', label: 'Listas' },
  { id: 'profile', label: 'Perfil' },
  { id: 'settings', label: 'Configurações' },
]

export default function App() {
  const [session, setSession] = useState<Session | null>(null)
  const [loading, setLoading] = useState(true)
  const [recovery, setRecovery] = useState(false)
  const [view, setView] = useState<View>('library')
  const [unread, setUnread] = useState(0)

  useEffect(() => {
    supabase.auth.getSession().then(({ data }) => {
      setSession(data.session)
      setLoading(false)
    })
    const { data: listener } = supabase.auth.onAuthStateChange((event, next) => {
      if (event === 'PASSWORD_RECOVERY') setRecovery(true)
      setSession(next)
    })
    return () => listener.subscription.unsubscribe()
  }, [])

  useEffect(() => {
    if (!session) return
    supabase
      .from('notifications')
      .select('id', { count: 'exact', head: true })
      .eq('user_id', session.user.id)
      .eq('is_read', false)
      .then(({ count }) => setUnread(count ?? 0))
  }, [session, view])

  if (loading) return <main className="center">Carregando…</main>
  if (!session || recovery) return <Auth recovery={recovery} />

  const userId = session.user.id

  return (
    <main className="layout">
      <header>
        <h1>MediaTrackly</h1>
        <button type="button" onClick={() => supabase.auth.signOut()}>
          Sair
        </button>
      </header>

      <nav className="tabs main-nav">
        {VIEWS.map(({ id, label }) => (
          <button
            key={id}
            type="button"
            className={id === view ? 'active' : ''}
            onClick={() => setView(id)}
          >
            {label}
            {id === 'profile' && unread > 0 ? ` (${unread})` : ''}
          </button>
        ))}
      </nav>

      {view === 'library' && <Library userId={userId} />}
      {view === 'discover' && <Discover userId={userId} />}
      {view === 'feed' && <Feed userId={userId} />}
      {view === 'lists' && <Lists userId={userId} />}
      {view === 'profile' && <ProfileView userId={userId} />}
      {view === 'settings' && <Settings />}
    </main>
  )
}
