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
