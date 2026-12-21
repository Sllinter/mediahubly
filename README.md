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

## Próximos passos

- [ ] Login/cadastro completos (incl. recuperação de senha)
- [ ] Busca e adição de mídia (OMDb, Google Books, RAWG)
- [ ] Edição de status, nota e review
- [ ] Feed social, posts e notificações
- [ ] Listas personalizadas
- [ ] Minigames
