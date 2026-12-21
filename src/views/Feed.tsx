import { useCallback, useEffect, useState } from 'react'
import { supabase } from '../lib/supabase'

interface Post {
  id: string
  user_id: string
  content: string | null
  image_url: string | null
  created_at: string
  likes_count: number | null
  comments_count: number | null
}

interface Comment {
  id: string
  user_id: string
  content: string | null
  created_at: string
}

export default function Feed({ userId }: { userId: string }) {
  const [posts, setPosts] = useState<Post[]>([])
  const [names, setNames] = useState<Record<string, string>>({})
  const [liked, setLiked] = useState<Set<string>>(new Set())
  const [draft, setDraft] = useState('')
  const [openComments, setOpenComments] = useState<string | null>(null)
  const [comments, setComments] = useState<Comment[]>([])
  const [commentDraft, setCommentDraft] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)

  const loadNames = useCallback(async (ids: string[]) => {
    const missing = [...new Set(ids)].filter((id) => !(id in names))
    if (missing.length === 0) return
    const { data } = await supabase.from('profiles').select('id,name').in('id', missing)
    if (data) {
      setNames((prev) => ({
        ...prev,
        ...Object.fromEntries(data.map((p) => [p.id, p.name ?? 'Usuário'])),
      }))
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  const load = useCallback(async () => {
    setLoading(true)
    const [{ data, error }, likes] = await Promise.all([
      supabase.from('user_posts').select('*').order('created_at', { ascending: false }).limit(50),
      supabase.from('post_likes').select('post_id').eq('user_id', userId),
    ])
    if (error) setError(error.message)
    const rows = (data ?? []) as Post[]
    setPosts(rows)
    setLiked(new Set((likes.data ?? []).map((l) => l.post_id)))
    loadNames(rows.map((p) => p.user_id))
    setLoading(false)
  }, [userId, loadNames])

  useEffect(() => {
    load()
  }, [load])

  async function publish(event: React.FormEvent) {
    event.preventDefault()
    if (!draft.trim()) return
    const { error } = await supabase
      .from('user_posts')
      .insert({ user_id: userId, content: draft.trim() })
    if (error) setError(error.message)
    else {
      setDraft('')
      load()
    }
  }

  async function toggleLike(post: Post) {
    if (liked.has(post.id)) {
      await supabase.from('post_likes').delete().eq('post_id', post.id).eq('user_id', userId)
    } else {
      await supabase.from('post_likes').insert({ post_id: post.id, user_id: userId })
      if (post.user_id !== userId) {
        await supabase.from('notifications').insert({
          user_id: post.user_id,
          actor_id: userId,
          type: 'like',
          post_id: post.id,
        })
      }
    }
    load()
  }

  async function showComments(postId: string) {
    if (openComments === postId) {
      setOpenComments(null)
      return
    }
    setOpenComments(postId)
    const { data } = await supabase
      .from('post_comments')
      .select('*')
      .eq('post_id', postId)
      .order('created_at', { ascending: true })
    const rows = (data ?? []) as Comment[]
    setComments(rows)
    loadNames(rows.map((c) => c.user_id))
  }

  async function publishComment(post: Post) {
    if (!commentDraft.trim()) return
    const { error } = await supabase.from('post_comments').insert({
      post_id: post.id,
      user_id: userId,
      content: commentDraft.trim(),
    })
    if (error) {
      setError(error.message)
      return
    }
    if (post.user_id !== userId) {
      await supabase.from('notifications').insert({
        user_id: post.user_id,
        actor_id: userId,
        type: 'comment',
        post_id: post.id,
      })
    }
    setCommentDraft('')
    showComments(post.id)
    setOpenComments(post.id)
    const { data } = await supabase
      .from('post_comments')
      .select('*')
      .eq('post_id', post.id)
      .order('created_at', { ascending: true })
    setComments((data ?? []) as Comment[])
  }

  async function removePost(post: Post) {
    if (!window.confirm('Excluir este post?')) return
    await supabase.from('user_posts').delete().eq('id', post.id)
    load()
  }

  return (
    <section>
      <form className="card inline" onSubmit={publish}>
        <label>
          Compartilhe algo
          <textarea
            rows={3}
            value={draft}
            onChange={(e) => setDraft(e.target.value)}
            placeholder="O que você assistiu, jogou ou leu?"
          />
        </label>
        <button type="submit" className="primary" disabled={!draft.trim()}>
          Publicar
        </button>
      </form>

      {error && <p className="error">{error}</p>}
      {loading ? (
        <p>Carregando…</p>
      ) : posts.length === 0 ? (
        <p className="muted">Nenhum post ainda.</p>
      ) : (
        <ul className="posts">
          {posts.map((post) => (
            <li key={post.id} className="post">
              <div className="post-head">
                <strong>{names[post.user_id] ?? 'Usuário'}</strong>
                <span className="muted">
                  {new Date(post.created_at).toLocaleString('pt-BR')}
                </span>
                {post.user_id === userId && (
                  <button type="button" className="link danger-text" onClick={() => removePost(post)}>
                    Excluir
                  </button>
                )}
              </div>
              {post.content && <p>{post.content}</p>}
              {post.image_url && <img className="post-image" src={post.image_url} alt="" />}
              <div className="row">
                <button type="button" onClick={() => toggleLike(post)}>
                  {liked.has(post.id) ? '♥ Curtido' : '♡ Curtir'}
                  {post.likes_count ? ` (${post.likes_count})` : ''}
                </button>
                <button type="button" onClick={() => showComments(post.id)}>
                  Comentários{post.comments_count ? ` (${post.comments_count})` : ''}
                </button>
              </div>
              {openComments === post.id && (
                <div className="comments">
                  {comments.map((comment) => (
                    <p key={comment.id}>
                      <strong>{names[comment.user_id] ?? 'Usuário'}:</strong> {comment.content}
                    </p>
                  ))}
                  <div className="row">
                    <input
                      placeholder="Escreva um comentário…"
                      value={commentDraft}
                      onChange={(e) => setCommentDraft(e.target.value)}
                    />
                    <button type="button" onClick={() => publishComment(post)}>
                      Enviar
                    </button>
                  </div>
                </div>
              )}
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}
