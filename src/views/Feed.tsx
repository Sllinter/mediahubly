import { useCallback, useEffect, useRef, useState } from 'react'
import { supabase } from '../lib/supabase'
import {
  EmptyState,
  Icon,
  PageHeader,
  SkeletonList,
  fmtNumber,
  fmtRelative,
  initials,
  useToast,
} from '../components/ui'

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

interface PersonInfo {
  name: string
  avatar: string | null
}

const PAGE_SIZE = 10

export default function Feed({ userId }: { userId: string }) {
  const toast = useToast()
  const [posts, setPosts] = useState<Post[]>([])
  const [people, setPeople] = useState<Record<string, PersonInfo>>({})
  const peopleRef = useRef<Record<string, PersonInfo>>({})
  const [liked, setLiked] = useState<Set<string>>(new Set())
  const [draft, setDraft] = useState('')
  const [publishing, setPublishing] = useState(false)
  const [openComments, setOpenComments] = useState<Set<string>>(new Set())
  const [commentsByPost, setCommentsByPost] = useState<Record<string, Comment[]>>({})
  const [commentDrafts, setCommentDrafts] = useState<Record<string, string>>({})
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)
  const [loadingMore, setLoadingMore] = useState(false)
  const [hasMore, setHasMore] = useState(false)

  const loadPeople = useCallback(async (ids: string[]) => {
    const missing = [...new Set(ids)].filter((id) => !(id in peopleRef.current))
    if (missing.length === 0) return
    const { data } = await supabase
      .from('profiles')
      .select('id,name,avatar_url')
      .in('id', missing)
    if (data) {
      const additions = Object.fromEntries(
        data.map((p) => [p.id, { name: p.name ?? 'Usuário', avatar: p.avatar_url }]),
      )
      peopleRef.current = { ...peopleRef.current, ...additions }
      setPeople(peopleRef.current)
    }
  }, [])

  const fetchPage = useCallback(
    async (offset: number) => {
      const { data, error } = await supabase
        .from('user_posts')
        .select('*')
        .order('created_at', { ascending: false })
        .range(offset, offset + PAGE_SIZE - 1)
      if (error) throw error
      return (data ?? []) as Post[]
    },
    [],
  )

  const load = useCallback(async () => {
    setLoading(true)
    try {
      const [rows, likes] = await Promise.all([
        fetchPage(0),
        supabase.from('post_likes').select('post_id').eq('user_id', userId),
      ])
      setPosts(rows)
      setHasMore(rows.length === PAGE_SIZE)
      setLiked(new Set((likes.data ?? []).map((l) => l.post_id)))
      loadPeople(rows.map((p) => p.user_id))
      setError(null)
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Não consegui carregar o feed.')
    } finally {
      setLoading(false)
    }
  }, [userId, fetchPage, loadPeople])

  useEffect(() => {
    load()
  }, [load])

  async function loadMore() {
    setLoadingMore(true)
    try {
      const rows = await fetchPage(posts.length)
      setPosts((prev) => {
        const seen = new Set(prev.map((p) => p.id))
        return [...prev, ...rows.filter((r) => !seen.has(r.id))]
      })
      setHasMore(rows.length === PAGE_SIZE)
      loadPeople(rows.map((p) => p.user_id))
    } catch {
      toast('Não consegui carregar mais posts.', 'error')
    } finally {
      setLoadingMore(false)
    }
  }

  async function publish(event: React.FormEvent) {
    event.preventDefault()
    if (!draft.trim() || publishing) return
    setPublishing(true)
    const { error } = await supabase
      .from('user_posts')
      .insert({ user_id: userId, content: draft.trim() })
    setPublishing(false)
    if (error) {
      setError(error.message)
      toast('Não consegui publicar. Tente de novo.', 'error')
    } else {
      setDraft('')
      toast('Post publicado.')
      load()
    }
  }

  async function toggleLike(post: Post) {
    const wasLiked = liked.has(post.id)
    // Atualização otimista; o banco confirma em seguida.
    setLiked((prev) => {
      const next = new Set(prev)
      if (wasLiked) next.delete(post.id)
      else next.add(post.id)
      return next
    })
    setPosts((prev) =>
      prev.map((p) =>
        p.id === post.id
          ? { ...p, likes_count: Math.max(0, (p.likes_count ?? 0) + (wasLiked ? -1 : 1)) }
          : p,
      ),
    )

    if (wasLiked) {
      await supabase.from('post_likes').delete().eq('post_id', post.id).eq('user_id', userId)
    } else {
      const { error } = await supabase
        .from('post_likes')
        .insert({ post_id: post.id, user_id: userId })
      if (!error && post.user_id !== userId) {
        await supabase.from('notifications').insert({
          user_id: post.user_id,
          actor_id: userId,
          type: 'like',
          post_id: post.id,
        })
      }
    }
  }

  const fetchComments = useCallback(
    async (postId: string) => {
      const { data } = await supabase
        .from('post_comments')
        .select('*')
        .eq('post_id', postId)
        .order('created_at', { ascending: true })
      const rows = (data ?? []) as Comment[]
      setCommentsByPost((prev) => ({ ...prev, [postId]: rows }))
      loadPeople(rows.map((c) => c.user_id))
    },
    [loadPeople],
  )

  async function toggleComments(postId: string) {
    const isOpen = openComments.has(postId)
    setOpenComments((prev) => {
      const next = new Set(prev)
      if (isOpen) next.delete(postId)
      else next.add(postId)
      return next
    })
    if (!isOpen && !commentsByPost[postId]) await fetchComments(postId)
  }

  async function publishComment(post: Post) {
    const text = (commentDrafts[post.id] ?? '').trim()
    if (!text) return
    const { error } = await supabase.from('post_comments').insert({
      post_id: post.id,
      user_id: userId,
      content: text,
    })
    if (error) {
      toast('Não consegui comentar. Tente de novo.', 'error')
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
    setCommentDrafts((prev) => ({ ...prev, [post.id]: '' }))
    setPosts((prev) =>
      prev.map((p) =>
        p.id === post.id ? { ...p, comments_count: (p.comments_count ?? 0) + 1 } : p,
      ),
    )
    await fetchComments(post.id)
  }

  async function removePost(post: Post) {
    if (!window.confirm('Excluir este post?')) return
    const { error } = await supabase.from('user_posts').delete().eq('id', post.id)
    if (error) {
      toast('Não consegui excluir o post.', 'error')
      return
    }
    setPosts((prev) => prev.filter((p) => p.id !== post.id))
    toast('Post excluído.', 'info')
  }

  const avatarOf = (id: string) => {
    const person = people[id]
    if (person?.avatar) return <img className="avatar" src={person.avatar} alt="" />
    return (
      <span className="avatar avatar-placeholder" aria-hidden="true">
        {initials(person?.name)}
      </span>
    )
  }

  return (
    <section>
      <PageHeader title="Feed" subtitle="O que a galera está assistindo, lendo e jogando" />

      <form className="card composer" onSubmit={publish}>
        <div className="row" style={{ alignItems: 'flex-start', flexWrap: 'nowrap' }}>
          {avatarOf(userId)}
          <textarea
            rows={3}
            value={draft}
            onChange={(e) => setDraft(e.target.value)}
            placeholder="O que você assistiu, jogou ou leu?"
            aria-label="Escrever um post"
            maxLength={1000}
          />
        </div>
        <div className="composer-foot">
          <span className="char-count">{draft.length > 0 ? `${draft.length}/1000` : ''}</span>
          <button
            type="submit"
            className="btn btn-primary"
            disabled={!draft.trim() || publishing}
          >
            {publishing ? 'Publicando…' : 'Publicar'}
          </button>
        </div>
      </form>

      {error && (
        <p className="error-text" style={{ marginBottom: 16 }}>
          {error}
        </p>
      )}

      {loading ? (
        <SkeletonList count={4} />
      ) : posts.length === 0 ? (
        <EmptyState
          icon="feed"
          title="O feed está quieto"
          message="Nenhum post ainda. Conte o que você terminou de assistir, ler ou jogar — alguém pode pegar a dica."
        />
      ) : (
        <>
          <ul className="stack">
            {posts.map((post) => {
              const author = people[post.user_id]?.name ?? 'Usuário'
              const isLiked = liked.has(post.id)
              const commentsOpen = openComments.has(post.id)
              const comments = commentsByPost[post.id] ?? []
              return (
                <li key={post.id} className="card post-card">
                  <div className="post-head">
                    {avatarOf(post.user_id)}
                    <div style={{ minWidth: 0 }}>
                      <div className="post-author">{author}</div>
                      <div
                        className="post-time"
                        title={new Date(post.created_at).toLocaleString('pt-BR')}
                      >
                        {fmtRelative(post.created_at)}
                      </div>
                    </div>
                    <span className="spacer" />
                    {post.user_id === userId && (
                      <button
                        type="button"
                        className="icon-btn"
                        onClick={() => removePost(post)}
                        aria-label="Excluir post"
                      >
                        <Icon name="trash" size={17} />
                      </button>
                    )}
                  </div>

                  {post.content && <p className="post-content">{post.content}</p>}
                  {post.image_url && (
                    <img className="post-image" src={post.image_url} alt="" loading="lazy" />
                  )}

                  <div className="post-actions">
                    <button
                      type="button"
                      className={`post-action${isLiked ? ' liked' : ''}`}
                      aria-pressed={isLiked}
                      onClick={() => toggleLike(post)}
                    >
                      <Icon name="heart" size={18} filled={isLiked} />
                      {isLiked ? 'Curtido' : 'Curtir'}
                      {post.likes_count ? ` · ${fmtNumber(post.likes_count)}` : ''}
                    </button>
                    <button
                      type="button"
                      className="post-action"
                      aria-expanded={commentsOpen}
                      onClick={() => toggleComments(post.id)}
                    >
                      <Icon name="comment" size={18} />
                      Comentários
                      {post.comments_count ? ` · ${fmtNumber(post.comments_count)}` : ''}
                    </button>
                  </div>

                  {commentsOpen && (
                    <div className="comments">
                      {comments.length === 0 ? (
                        <p className="muted small">Nenhum comentário ainda. Seja o primeiro.</p>
                      ) : (
                        comments.map((comment) => (
                          <div key={comment.id} className="comment">
                            {avatarOf(comment.user_id)}
                            <div className="comment-bubble">
                              <span className="post-author">
                                {people[comment.user_id]?.name ?? 'Usuário'}
                              </span>{' '}
                              <span className="post-time">
                                {fmtRelative(comment.created_at)}
                              </span>
                              <p>{comment.content}</p>
                            </div>
                          </div>
                        ))
                      )}
                      <form
                        className="comment-form"
                        onSubmit={(e) => {
                          e.preventDefault()
                          publishComment(post)
                        }}
                      >
                        <input
                          placeholder="Escreva um comentário…"
                          value={commentDrafts[post.id] ?? ''}
                          onChange={(e) =>
                            setCommentDrafts((prev) => ({ ...prev, [post.id]: e.target.value }))
                          }
                          aria-label="Escrever um comentário"
                        />
                        <button
                          type="submit"
                          className="btn btn-primary"
                          disabled={!(commentDrafts[post.id] ?? '').trim()}
                        >
                          Enviar
                        </button>
                      </form>
                    </div>
                  )}
                </li>
              )
            })}
          </ul>

          {hasMore ? (
            <div className="load-more">
              <button type="button" className="btn" onClick={loadMore} disabled={loadingMore}>
                {loadingMore ? 'Carregando…' : `Carregar mais posts`}
              </button>
              <p className="muted small" style={{ marginTop: 8 }}>
                Mostrando {posts.length} posts
              </p>
            </div>
          ) : (
            posts.length > PAGE_SIZE && (
              <p className="muted small" style={{ textAlign: 'center', marginTop: 20 }}>
                Você chegou ao fim do feed · {posts.length} posts
              </p>
            )
          )}
        </>
      )}
    </section>
  )
}
