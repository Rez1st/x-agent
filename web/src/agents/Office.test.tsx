import { render, screen } from '@testing-library/react'
import { expect, test, vi } from 'vitest'
import { Office } from './Office.tsx'
import { agent } from './testData.ts'
import type { AgentCard } from './types.ts'

function answer(agents: AgentCard[]): Promise<Response> {
  return Promise.resolve(new Response(JSON.stringify(agents), { status: 200 }))
}

test('empty office says so', async () => {
  vi.stubGlobal('fetch', vi.fn(() => answer([])))

  render(<Office />)

  expect(await screen.findByText('Агентов пока нет')).toBeDefined()
})

test('every agent gets a computer in the order the Api sends', async () => {
  vi.stubGlobal(
    'fetch',
    vi.fn(() => answer([agent({ id: '1', name: 'Разведчик', kind: 'Scout' }), agent({ id: '2', name: 'Автор' })])),
  )

  render(<Office />)

  const computers = await screen.findAllByRole('article')
  expect(computers.map((computer) => computer.getAttribute('aria-label'))).toEqual(['Разведчик: Спит', 'Автор: Спит'])
})

test('unreachable Api is reported', async () => {
  vi.stubGlobal('fetch', vi.fn(() => Promise.reject(new TypeError('Failed to fetch'))))

  render(<Office />)

  expect((await screen.findByRole('alert')).textContent).toBe('Api недоступен')
})

test('Api error keeps the last known office on screen', async () => {
  const fetch = vi
    .fn()
    .mockImplementationOnce(() => answer([agent()]))
    .mockImplementation(() => Promise.resolve(new Response('', { status: 500 })))
  vi.stubGlobal('fetch', fetch)

  render(<Office refreshMs={20} />)

  expect((await screen.findByRole('alert')).textContent).toBe('Api недоступен: показаны последние полученные данные')
  expect(screen.getByRole('article', { name: 'Автор: Спит' })).toBeDefined()
  expect(fetch).toHaveBeenCalledWith('/api/agents', expect.anything())
})
