import { render, screen, within } from '@testing-library/react'
import { expect, test, vi } from 'vitest'
import { agent } from '../agents/testData.ts'
import { Office } from './Office.tsx'
import type { PostStatusCount } from './postCounts.ts'

function json(body: unknown, status = 200): Promise<Response> {
  return Promise.resolve(new Response(JSON.stringify(body), { status }))
}

const someCounts: PostStatusCount[] = [
  { status: 'Idea', count: 7 },
  { status: 'Draft', count: 1 },
  { status: 'Reviewed', count: 1 },
  { status: 'Approved', count: 2 },
  { status: 'RejectedByCritic', count: 4 },
  { status: 'Published', count: 1 },
  { status: 'Measured24h', count: 2 },
]

function stubApi(agents: () => Promise<Response>, counts: () => Promise<Response> = () => json(someCounts)) {
  const fetch = vi.fn((url: string) => (url === '/api/agents' ? agents() : counts()))
  vi.stubGlobal('fetch', fetch)
  return fetch
}

test('empty office shows empty desks and says so', async () => {
  stubApi(() => json([]))

  render(<Office />)

  expect(await screen.findByText('Агентов пока нет')).toBeDefined()
  expect(screen.getByText('Появятся с первыми агентами')).toBeDefined()
  expect(screen.queryAllByRole('article')).toHaveLength(0)
})

test('every agent gets a desk in the order the Api sends', async () => {
  stubApi(() => json([agent({ id: '1', name: 'Разведчик', kind: 'Scout' }), agent({ id: '2', name: 'Автор' })]))

  render(<Office />)

  const desks = await screen.findAllByRole('article')
  expect(desks.map((desk) => desk.getAttribute('aria-label'))).toEqual(['Разведчик: Спит', 'Автор: Спит'])
  expect(await screen.findByText(/^На связи · обновлено в \d\d:\d\d:\d\d$/)).toBeDefined()
})

test('board on the wall groups posts the way the marketer sees them', async () => {
  stubApi(() => json([]))

  render(<Office />)

  const board = screen.getByRole('region', { name: 'Доска' })
  expect(await within(board).findByText('7')).toBeDefined()
  const lines = within(board)
    .getAllByRole('term')
    .map((term) => `${term.textContent} ${term.nextElementSibling?.textContent}`)
  expect(lines).toEqual(['Идеи 7', 'Черновики 1', 'Ждут тебя 3', 'Опубликовано 3'])
})

test('board shows dashes until counts arrive', () => {
  stubApi(() => new Promise(() => {}), () => new Promise(() => {}))

  render(<Office />)

  const board = screen.getByRole('region', { name: 'Доска' })
  expect(within(board).getAllByText('—')).toHaveLength(4)
})

test('unreachable Api is reported on the wall', async () => {
  stubApi(() => Promise.reject(new TypeError('Failed to fetch')))

  render(<Office />)

  expect((await screen.findByRole('alert')).textContent).toBe('Нет связи с Api')
})

test('Api error keeps the last known office on screen', async () => {
  let call = 0
  const fetch = stubApi(() => (call++ === 0 ? json([agent()]) : json('', 500)))

  render(<Office refreshMs={20} />)

  expect((await screen.findByRole('alert')).textContent).toMatch(/^Нет связи с Api · данные от \d\d:\d\d:\d\d$/)
  expect(screen.getByRole('article', { name: 'Автор: Спит' })).toBeDefined()
  expect(fetch).toHaveBeenCalledWith('/api/agents', expect.anything())
  expect(fetch).toHaveBeenCalledWith('/api/posts/counts', expect.anything())
})
