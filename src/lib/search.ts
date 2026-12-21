import type { MediaKind } from './types'

export interface SearchResult {
  externalId: string
  title: string
  coverUrl: string | null
  year: string | null
  genres: string | null
  subtitle: string | null
  totalPages?: number | null
  authors?: string | null
}

// Busca em APIs públicas sem chave:
// - Séries: TVMaze | Livros: Open Library | Jogos: Steam
// - Filmes: OMDb/TMDB se VITE_OMDB_API_KEY ou VITE_TMDB_API_KEY estiverem no .env;
//   sem chave, o cadastro de filme é manual.
export async function searchMedia(kind: MediaKind, query: string): Promise<SearchResult[]> {
  const q = encodeURIComponent(query.trim())
  if (!q) return []

  if (kind === 'series') {
    const res = await fetch(`https://api.tvmaze.com/search/shows?q=${q}`)
    const data = (await res.json()) as Array<{
      show: {
        id: number
        name: string
        premiered: string | null
        genres: string[]
        image: { medium: string; original: string } | null
      }
    }>
    return data.map(({ show }) => ({
      externalId: String(show.id),
      title: show.name,
      coverUrl: show.image?.original ?? show.image?.medium ?? null,
      year: show.premiered?.slice(0, 4) ?? null,
      genres: show.genres.join(', ') || null,
      subtitle: show.premiered?.slice(0, 4) ?? null,
    }))
  }

  if (kind === 'books') {
    const res = await fetch(
      `https://openlibrary.org/search.json?q=${q}&limit=20&fields=key,title,author_name,cover_i,first_publish_year,number_of_pages_median,subject`,
    )
    const data = (await res.json()) as {
      docs: Array<{
        key: string
        title: string
        author_name?: string[]
        cover_i?: number
        first_publish_year?: number
        number_of_pages_median?: number
        subject?: string[]
      }>
    }
    return data.docs.map((doc) => ({
      externalId: doc.key,
      title: doc.title,
      coverUrl: doc.cover_i ? `https://covers.openlibrary.org/b/id/${doc.cover_i}-L.jpg` : null,
      year: doc.first_publish_year ? String(doc.first_publish_year) : null,
      genres: doc.subject?.slice(0, 3).join(', ') ?? null,
      subtitle: doc.author_name?.join(', ') ?? null,
      authors: doc.author_name?.join(', ') ?? null,
      totalPages: doc.number_of_pages_median ?? null,
    }))
  }

  if (kind === 'games') {
    const res = await fetch(
      `https://store.steampowered.com/api/storesearch/?term=${q}&l=portuguese&cc=BR`,
    )
    const data = (await res.json()) as {
      items: Array<{ id: number; name: string; tiny_image: string }>
    }
    return data.items.map((item) => ({
      externalId: String(item.id),
      title: item.name,
      coverUrl: `https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/${item.id}/library_600x900.jpg`,
      year: null,
      genres: null,
      subtitle: 'Steam',
    }))
  }

  // movies
  const omdbKey = import.meta.env.VITE_OMDB_API_KEY as string | undefined
  if (omdbKey) {
    const res = await fetch(`https://www.omdbapi.com/?apikey=${omdbKey}&type=movie&s=${q}`)
    const data = (await res.json()) as {
      Search?: Array<{ imdbID: string; Title: string; Year: string; Poster: string }>
    }
    return (data.Search ?? []).map((m) => ({
      externalId: m.imdbID,
      title: m.Title,
      coverUrl: m.Poster !== 'N/A' ? m.Poster : null,
      year: m.Year,
      genres: null,
      subtitle: m.Year,
    }))
  }

  const tmdbKey = getTmdbApiKey()
  if (tmdbKey) {
    const res = await fetch(
      `https://api.themoviedb.org/3/search/movie?api_key=${tmdbKey}&language=pt-BR&query=${q}`,
    )
    const data = (await res.json()) as {
      results: Array<{
        id: number
        title: string
        release_date: string
        poster_path: string | null
      }>
    }
    return data.results.map((m) => ({
      externalId: String(m.id),
      title: m.title,
      coverUrl: m.poster_path ? `https://image.tmdb.org/t/p/w500${m.poster_path}` : null,
      year: m.release_date?.slice(0, 4) ?? null,
      genres: null,
      subtitle: m.release_date?.slice(0, 4) ?? null,
    }))
  }

  return []
}

const TMDB_KEY_STORAGE = 'mediatrackly.tmdb_api_key'

// A chave salva em Configurações > Integrações tem prioridade sobre a do .env.
export function getTmdbApiKey(): string | null {
  const saved = localStorage.getItem(TMDB_KEY_STORAGE)
  if (saved) return saved
  return (import.meta.env.VITE_TMDB_API_KEY as string | undefined) ?? null
}

export function setTmdbApiKey(key: string | null) {
  if (key) localStorage.setItem(TMDB_KEY_STORAGE, key)
  else localStorage.removeItem(TMDB_KEY_STORAGE)
}

export function movieSearchAvailable(): boolean {
  return Boolean(import.meta.env.VITE_OMDB_API_KEY || getTmdbApiKey())
}
