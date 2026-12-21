import { useEffect, useState } from 'react'
import type { Session } from '@supabase/supabase-js'
import { supabase } from './lib/supabase'
import { APP_VERSION } from './lib/version'
import { Icon, ToastProvider, type IconName } from './components/ui'
import Auth from './views/Auth'
import Library from './views/Library'
import Discover from './views/Discover'
import Feed from './views/Feed'
import Lists from './views/Lists'
import ProfileView from './views/Profile'
import Settings from './views/Settings'

type View = 'library' | 'discover' | 'feed' | 'lists' | 'profile' | 'settings'

const VIEWS: { id: View; label: string; short: string; icon: IconName }[] = [
  { id: 'library', label: 'Biblioteca', short: 'Biblioteca', icon: 'library' },
  { id: 'discover', label: 'Descobrir', short: 'Descobrir', icon: 'compass' },
  { id: 'feed', label: 'Feed', short: 'Feed', icon: 'feed' },
  { id: 'lists', label: 'Listas', short: 'Listas', icon: 'list' },
  { id: 'profile', label: 'Perfil', short: 'Perfil', icon: 'user' },
  { id: 'settings', label: 'Configurações', short: 'Ajustes', icon: 'settings' },
]

function Brand() {
  return (
    <div className="brand">
      <span className="brand-mark" aria-hidden="true">
        M
      </span>
      <span>
        MediaTrackly
        <small>filmes · séries · livros · jogos</small>
      </span>
    </div>
  )
}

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

  if (loading) {
    return (
      <main className="center-screen">
        <div className="loading-screen">
          <span className="brand-mark" style={{ width: 56, height: 56, fontSize: '1.5rem' }}>
            M
          </span>
          <div className="spinner" aria-hidden="true" />
          <p>Carregando sua biblioteca…</p>
        </div>
      </main>
    )
  }

  if (!session || recovery) {
    return (
      <ToastProvider>
        <Auth recovery={recovery} />
      </ToastProvider>
    )
  }

  const userId = session.user.id
  const signOut = () => supabase.auth.signOut()

  const navButton = (item: (typeof VIEWS)[number], short: boolean) => (
    <button
      key={item.id}
      type="button"
      className={`nav-item${item.id === view ? ' active' : ''}`}
      aria-current={item.id === view ? 'page' : undefined}
      onClick={() => {
        setView(item.id)
        window.scrollTo({ top: 0 })
      }}
    >
      <Icon name={item.icon} size={short ? 22 : 20} />
      <span>{short ? item.short : item.label}</span>
      {item.id === 'profile' && unread > 0 && (
        <span className="nav-badge" aria-label={`${unread} notificações não lidas`}>
          {unread > 99 ? '99+' : unread}
        </span>
      )}
    </button>
  )

  return (
    <ToastProvider>
      <div className="app-shell">
        <aside className="sidebar">
          <Brand />
          <nav aria-label="Navegação principal">{VIEWS.map((item) => navButton(item, false))}</nav>
          <div className="sidebar-footer">
            <button type="button" className="btn btn-ghost" onClick={signOut}>
              <Icon name="logout" size={18} />
              Sair da conta
            </button>
            <span className="sidebar-version">MediaTrackly v{APP_VERSION}</span>
          </div>
        </aside>

        <main className="content">
          <div className="mobile-topbar">
            <Brand />
            <button type="button" className="icon-btn" onClick={signOut} aria-label="Sair da conta">
              <Icon name="logout" size={19} />
            </button>
          </div>

          {view === 'library' && (
            <Library userId={userId} onDiscover={() => setView('discover')} />
          )}
          {view === 'discover' && <Discover userId={userId} />}
          {view === 'feed' && <Feed userId={userId} />}
          {view === 'lists' && <Lists userId={userId} />}
          {view === 'profile' && <ProfileView userId={userId} />}
          {view === 'settings' && <Settings />}
        </main>

        <nav className="bottom-nav" aria-label="Navegação principal">
          {VIEWS.map((item) => navButton(item, true))}
        </nav>
      </div>
    </ToastProvider>
  )
}
