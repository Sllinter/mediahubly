// Tipos espelhando as tabelas existentes no Supabase (schema public).
// Gerados a partir da inspeção do banco em 2026-12-20; refinar conforme o app cresce.

export interface Profile {
  id: string
  name: string | null
  avatar_url: string | null
  email: string | null
  is_premium: boolean | null
  banner_url: string | null
  search_id: string | null
  bio: string | null
  profile_background_url: string | null
  user_code: string | null
  is_banned: boolean | null
  created_at: string
  updated_at: string
}

interface MediaEntry {
  id: string
  user_id: string
  title: string | null
  status: string | null
  user_rating: number | null
  review: string | null
  genres: string | null
  media_type: string | null
  start_date: string | null
  finish_date: string | null
  added_at: string
  updated_at: string
}

export interface UserMovie extends MediaEntry {
  omdb_id: string | null
  poster_url: string | null
  year: string | null
}

export interface UserSeries extends MediaEntry {
  omdb_id: string | null
  poster_url: string | null
  year: string | null
  current_season: number | null
  current_episode: number | null
}

export interface UserBook extends MediaEntry {
  google_books_id: string | null
  cover_url: string | null
  authors: string | null
  total_pages: number | null
  pages_read: number | null
  current_page: number | null
}

export interface UserGame extends MediaEntry {
  game_id: number | null
  rawg_id: number | null
  game_name: string | null
  game_cover_url: string | null
  game_platforms: string | null
  hours_played: number | null
  platinum_earned: boolean | null
}

export type MediaKind = 'movies' | 'series' | 'books' | 'games'

export const MEDIA_TABLES: Record<MediaKind, string> = {
  movies: 'user_movies',
  series: 'user_series',
  books: 'user_books',
  games: 'user_games',
}

export const MEDIA_LABELS: Record<MediaKind, string> = {
  movies: 'Filmes',
  series: 'Séries',
  books: 'Livros',
  games: 'Jogos',
}

// Status usados historicamente no banco, por tipo de mídia.
export const MEDIA_STATUSES: Record<MediaKind, string[]> = {
  movies: ['Wishlist', 'Assistido', 'Finalizado', 'Pausado', 'Abandonado'],
  series: ['Wishlist', 'Assistindo', 'Finalizado', 'Pausado', 'Abandonado'],
  books: ['Wishlist', 'Lendo', 'Finalizado', 'Pausado', 'Abandonado'],
  games: ['Wishlist', 'Jogando', 'Zerado', 'Platinado', 'Pausado', 'Abandonado'],
}

export interface MediaRow {
  id: string
  user_id: string
  title: string | null
  game_name?: string | null
  poster_url?: string | null
  cover_url?: string | null
  game_cover_url?: string | null
  status: string | null
  user_rating: number | null
  review: string | null
  genres: string | null
  year?: string | null
  current_season?: number | null
  current_episode?: number | null
  current_page?: number | null
  total_pages?: number | null
  authors?: string | null
  hours_played?: number | null
  platinum_earned?: boolean | null
  added_at: string
}

export function mediaTitle(row: MediaRow): string {
  return row.title ?? row.game_name ?? 'Sem título'
}

export function mediaCover(row: MediaRow): string | null {
  return row.poster_url ?? row.cover_url ?? row.game_cover_url ?? null
}

// Valor de media_type gravado no banco por tipo de mídia.
// ATENÇÃO: 'series' NÃO vira 'serie' — derivar com slice(0,-1) quebra séries.
export const MEDIA_TYPE: Record<MediaKind, string> = {
  movies: 'movie',
  series: 'series',
  books: 'book',
  games: 'game',
}

// Valores aceitos na leitura, incluindo legados ('serie', plurais).
export const MEDIA_TYPE_ALIASES: Record<MediaKind, string[]> = {
  movies: ['movie', 'movies'],
  series: ['series', 'serie'],
  books: ['book', 'books'],
  games: ['game', 'games'],
}

export function kindFromMediaType(mediaType: string | null | undefined): MediaKind | null {
  if (!mediaType) return null
  for (const kind of Object.keys(MEDIA_TYPE_ALIASES) as MediaKind[]) {
    if (MEDIA_TYPE_ALIASES[kind].includes(mediaType)) return kind
  }
  return null
}
