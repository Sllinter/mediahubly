import { useState } from 'react'
import { supabase } from '../lib/supabase'
import { APP_VERSION } from '../lib/version'

type Mode = 'login' | 'signup' | 'reset' | 'new-password'

export default function Auth({ recovery }: { recovery: boolean }) {
  const [mode, setMode] = useState<Mode>(recovery ? 'new-password' : 'login')
  const [name, setName] = useState('')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  async function submit(event: React.FormEvent) {
    event.preventDefault()
    setBusy(true)
    setError(null)
    setNotice(null)
    try {
      if (mode === 'login') {
        const { error } = await supabase.auth.signInWithPassword({ email, password })
        if (error) throw error
      } else if (mode === 'signup') {
        const { data, error } = await supabase.auth.signUp({
          email,
          password,
          options: { data: { name } },
        })
        if (error) throw error
        if (data.user) {
          await supabase.from('profiles').upsert({
            id: data.user.id,
            name: name || email.split('@')[0],
            email,
          })
        }
        if (!data.session) {
          setNotice('Conta criada. Confirme pelo e-mail que enviamos e depois entre.')
          setMode('login')
        }
      } else if (mode === 'reset') {
        const { error } = await supabase.auth.resetPasswordForEmail(email, {
          redirectTo: window.location.origin,
        })
        if (error) throw error
        setNotice('Se o e-mail existir, enviamos um link para redefinir a senha.')
      } else {
        const { error } = await supabase.auth.updateUser({ password })
        if (error) throw error
        setNotice('Senha atualizada.')
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Algo deu errado.')
    } finally {
      setBusy(false)
    }
  }

  return (
    <main className="center-screen">
      <form className="auth-card" onSubmit={submit}>
        <div className="auth-brand">
          <span className="brand-mark" aria-hidden="true">
            M
          </span>
          <h1>MediaTrackly</h1>
          <p>
            {mode === 'login' && 'Sua biblioteca de filmes, séries, livros e jogos te espera.'}
            {mode === 'signup' && 'Crie sua conta e comece a montar sua biblioteca.'}
            {mode === 'reset' && 'Informe seu e-mail para receber o link de redefinição.'}
            {mode === 'new-password' && 'Defina sua nova senha.'}
          </p>
        </div>

        {mode === 'signup' && (
          <label className="field">
            Nome
            <input
              value={name}
              onChange={(e) => setName(e.target.value)}
              autoComplete="name"
              required
            />
          </label>
        )}
        {mode !== 'new-password' && (
          <label className="field">
            E-mail
            <input
              type="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              autoComplete="email"
              placeholder="voce@exemplo.com"
              required
            />
          </label>
        )}
        {mode !== 'reset' && (
          <label className="field">
            Senha
            <input
              type="password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              autoComplete={mode === 'login' ? 'current-password' : 'new-password'}
              required
              minLength={6}
            />
          </label>
        )}

        {error && <p className="error-text">{error}</p>}
        {notice && <p className="notice-text">{notice}</p>}

        <button type="submit" disabled={busy} className="btn btn-primary btn-block">
          {busy
            ? 'Aguarde…'
            : mode === 'login'
              ? 'Entrar'
              : mode === 'signup'
                ? 'Criar conta'
                : mode === 'reset'
                  ? 'Enviar link'
                  : 'Salvar nova senha'}
        </button>

        <div className="auth-links">
          {mode === 'login' && (
            <>
              <button type="button" className="link-btn" onClick={() => setMode('signup')}>
                Criar conta
              </button>
              <button type="button" className="link-btn" onClick={() => setMode('reset')}>
                Esqueci minha senha
              </button>
            </>
          )}
          {mode !== 'login' && mode !== 'new-password' && (
            <button type="button" className="link-btn" onClick={() => setMode('login')}>
              Voltar para entrar
            </button>
          )}
        </div>

        <p className="muted small" style={{ textAlign: 'center' }}>
          v{APP_VERSION}
        </p>
      </form>
    </main>
  )
}
