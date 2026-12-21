# MediaTrackly

Reconstrução do app MediaTrackly sobre o banco Supabase existente
(projeto `mediatrackly@gmail.com's Project`, ref `wrqymmhfrezrkmtqxxmr`, região sa-east-1).
O código original se perdeu; usuários, perfis e bibliotecas continuam no banco.

## Stack

- Vite + React + TypeScript
- Supabase (Auth, Postgres com RLS, Storage)

## Rodando localmente

```bash
npm install
cp .env.example .env.local   # preencha a publishable key (Dashboard > Project Settings > API)
npm run dev
```

## Banco existente (resumo)

30 tabelas no schema `public`, todas com RLS:

- Biblioteca: `user_movies`, `user_series`, `user_books`, `user_games`,
  `user_media_consumption_log`, `custom_lists`, `custom_list_items`
- Social: `profiles`, `user_posts`, `post_likes`, `post_comments`,
  `user_follows`, `user_social_links`, `notifications`
- Extras: `minigames`, `minigame_questions`, `minigame_options`,
  `game_sessions`, `game_session_answers`, `elimination_game_items`,
  `ai_analyses`, `profile_analyses`, `user_comparisons`, `suggestions`
- Admin/segurança: `admins`, `audit_logs`, `security_alerts`,
  `user_sessions`, `failed_login_attempts`, `user_subscriptions`

## O que já funciona

- Login, cadastro e recuperação de senha (contas antigas continuam valendo)
- Biblioteca de filmes, séries, livros e jogos com filtro por status e busca
- Edição de status, nota (1 a 10), review, temporada/episódio, página,
  horas jogadas e platina; remoção de itens
- Descobrir: busca de séries (TVMaze), livros (Open Library) e jogos (Steam)
  sem chave; filmes via OMDb/TMDB com chave opcional, ou cadastro manual
- Feed social com posts, curtidas e comentários
- Listas personalizadas com itens da biblioteca
- Perfil editável, busca de pessoas, seguir/deixar de seguir e notificações

## Publicando (Vercel)

1. Importe este repositório na Vercel (framework: Vite).
2. Configure as variáveis `VITE_SUPABASE_URL` e `VITE_SUPABASE_PUBLISHABLE_KEY`
   (e opcionalmente `VITE_OMDB_API_KEY` ou `VITE_TMDB_API_KEY`).
3. No Supabase, em Authentication > URL Configuration, adicione o domínio
   publicado em Site URL e Redirect URLs (necessário para recuperação de senha).

## Próximos passos

- [ ] Minigames
- [ ] Análises de perfil/IA e comparações entre usuários
- [ ] Upload de avatar/banner/imagens de post (buckets já existem)
