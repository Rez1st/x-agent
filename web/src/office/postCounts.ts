import { usePolling } from '../api/usePolling.ts'
import type { PostStatus } from '../agents/types.ts'

export interface PostStatusCount {
  status: PostStatus
  count: number
}

export interface BoardLine {
  label: string
  count: number
}

// What the board on the wall shows: where posts are on their way, in the marketer's words.
const lines: { label: string; statuses: PostStatus[] }[] = [
  { label: 'Идеи', statuses: ['Idea'] },
  { label: 'Черновики', statuses: ['Draft'] },
  { label: 'Ждут тебя', statuses: ['Reviewed', 'Approved'] },
  { label: 'Опубликовано', statuses: ['Published', 'Measured1h', 'Measured24h', 'Measured72h', 'Analyzed'] },
]

export function boardLines(counts: PostStatusCount[]): BoardLine[] {
  return lines.map(({ label, statuses }) => ({
    label,
    count: counts.filter((row) => statuses.includes(row.status)).reduce((sum, row) => sum + row.count, 0),
  }))
}

export function parseCounts(body: unknown): PostStatusCount[] {
  const valid =
    Array.isArray(body) &&
    body.every(
      (row) =>
        typeof row === 'object' &&
        row !== null &&
        typeof (row as Record<string, unknown>).status === 'string' &&
        typeof (row as Record<string, unknown>).count === 'number',
    )
  if (!valid) throw new Error('Api answered with something that is not a list of post counts')
  return body as PostStatusCount[]
}

export function usePostCounts(refreshMs: number) {
  return usePolling('/api/posts/counts', parseCounts, refreshMs)
}
