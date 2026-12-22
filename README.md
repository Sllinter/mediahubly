# MediaHubly

[Baixar Windows x64 e Android](https://github.com/Sllinter/mediahubly/releases/latest)

A versão 2 usa .NET MAUI com WinUI no Windows e controles nativos no Android. O código está em `native/`. Entre com a conta do MediaHubly para acessar o projeto Supabase do site. O pacote Android `com.mediahubly.nativeapp` pode coexistir com o MediaTrackly 1.2, que usava outra chave. Instale o novo APK uma vez e entre novamente.

A biblioteca reúne filmes, séries, livros e jogos. A busca usa Cinemeta ou TMDB, TVMaze, Open Library e Steam. Há cadastro manual, edição de progresso, notas, listas, feed e perfis.

Ao iniciar, o app consulta a última versão estável do GitHub. Também é possível verificar em Ajustes ou na tela de entrada. O botão Atualizar mostra as notas, baixa o instalador e confere o tamanho e o SHA-256 publicado pelo GitHub. O Windows reinicia o app após a instalação. No Android, confirme a instalação na janela do sistema.

## Gerar uma nova versão

Em Windows com .NET 10, MAUI, Android SDK 36, JDK 21 e NSIS 3, incremente `ApplicationDisplayVersion` (x.y.z) e `ApplicationVersion` (inteiro crescente) em `native/MediaHubly.csproj`. Execute o script abaixo em PowerShell 7 com o caminho de makensis no PATH. Defina ANDROID_HOME e JAVA_HOME para os SDKs locais. A chave PKCS12 deve ser a mesma usada no lançamento anterior, com o alias mediahubly e a senha na variável de ambiente MH_KEY_PASSWORD. Mantenha o arquivo e a senha fora do repositório.

```powershell
./native/package.ps1 -KeyStore 'D:\chaves\release.p12'
```

O script coloca os dois instaladores em `dist/native`. Publique os dois arquivos juntos em uma release estável com a tag `vX.Y.Z` e preencha as notas em português. Preserve os nomes dos arquivos para a detecção automática.

---

# MediaTrackly · versão web e APK legado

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
- Biblioteca de filmes, séries, livros e jogos com busca, chips de status,
  ordenação (recentes, título, nota, status) e paginação (24 por página)
- Estatísticas (totais, finalizados, em andamento, nota média) e trilho
  "Continuar" com o que está em andamento e barra de progresso de leitura
- Edição de status, nota (1 a 10, em estrelas), review, temporada/episódio,
  página, horas jogadas e platina; remoção de itens
- Descobrir: busca de séries (TVMaze), livros (Open Library) e jogos (Steam)
  sem chave; filmes via OMDb/TMDB com chave opcional, ou cadastro manual;
  resultados paginados (12 por página)
- Feed social com posts, curtidas, comentários e "carregar mais" (10 por vez)
- Listas personalizadas com itens da biblioteca (capas, busca, contagem)
- Perfil editável com estatísticas, busca de pessoas, seguir/deixar de
  seguir e notificações
- Design responsivo: navegação lateral no desktop e barra inferior no
  celular; tema escuro com toasts, skeletons e estados vazios

## App Android e atualização automática (v1.2.0)

A atualização é do **app Android**, não da web (a web é sempre a versão
publicada). O APK (fonte em `android-apk/`, WebView em tela cheia) anuncia
`MediaTracklyApp/<versão>` no User-Agent; dentro do app, **Configurações →
Atualização do app → Atualizar** compara a versão instalada com `apkVersion`
de `/version.json` (buscado sem cache) e, se houver versão nova, chama a
ponte nativa `MediaTracklyNative.update(apkUrl)`: o próprio app baixa o APK
via DownloadManager (com notificação) e abre o instalador sozinho ao
concluir — sem sair para o navegador; o usuário só toca em **Instalar** no
final, toque que o Android exige. Mesma assinatura, instala por cima sem
perder conta/biblioteca. Na primeira atualização pode ser preciso permitir
"instalar apps desconhecidos" para o MediaTrackly; o app abre essa tela e,
ao voltar, a instalação continua sozinha. Na web, Configurações mostra **App Android → Baixar app
Android (APK)**, apontando para `/MediaTrackly.apk` (hospedado junto do site,
configuração original da versão 1.2). Para publicar uma versão nova do app: suba
`versionCode`/`versionName` e o User-Agent no `android-apk/`, gere o APK,
copie para `public/MediaTrackly.apk` e atualize `apkVersion` em
`public/version.json` (e `APP_VERSION` se a web mudar de versão).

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
