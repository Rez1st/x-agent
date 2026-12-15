import { render, screen } from '@testing-library/react'
import { expect, test } from 'vitest'
import { AgentDesk } from './AgentDesk.tsx'
import { agent, minutesAgo, now } from './testData.ts'
import type { AgentState } from './types.ts'

test.each<[AgentState, string]>([
  ['Idle', 'Спит'],
  ['Error', 'Ошибка'],
  ['Disabled', 'Выключен'],
])('%s is written out in words, not only shown by colour', (state, word) => {
  render(<AgentDesk agent={agent({ state })} now={now} />)

  const computer = screen.getByRole('article', { name: `Автор: ${word}` })
  expect(computer.className).toContain(state.toLowerCase())
  expect(screen.getByText(word)).toBeDefined()
})

test('unknown kind and state are shown as they came', () => {
  const card = JSON.parse(JSON.stringify(agent({ name: 'Ревьюер' })))
  card.kind = 'Reviewer'
  card.state = 'Paused'

  render(<AgentDesk agent={card} now={now} />)

  expect(screen.getByRole('article', { name: 'Ревьюер: Paused' })).toBeDefined()
  expect(screen.getByText('Reviewer', { selector: '.desk-kind' })).toBeDefined()
})

test.each([
  ['Scout', 'ищу темы'],
  ['Writer', 'пишу'],
  ['Critic', 'проверяю'],
  ['Stats', 'считаю'],
  ['Adapter', 'разбираю'],
  ['Reviewer', 'работаю'],
])('working %s types "%s" on its screen', (kind, work) => {
  const card = JSON.parse(JSON.stringify(agent({ state: 'Working', workingSince: minutesAgo(1) })))
  card.kind = kind

  const { container } = render(<AgentDesk agent={card} now={now} />)

  expect(container.querySelector('.screen-text')?.textContent).toBe(`${work}_`)
})

test('drawing is hidden from screen readers, the words are not', () => {
  const { container } = render(<AgentDesk agent={agent({ state: 'Error' })} now={now} />)

  expect(container.querySelector('.desk-scene')?.getAttribute('aria-hidden')).toBe('true')
  expect(screen.getByText('Ошибка', { selector: '.desk-state' })).toBeDefined()
})

test('working agent shows time and post', () => {
  const card = agent({ state: 'Working', workingSince: minutesAgo(3), workingOnPostId: '84996720-ddb6-48bb-b3b8-c58a8ce53511' })

  render(<AgentDesk agent={card} now={now} />)

  expect(screen.getByRole('article', { name: 'Автор: Работает' })).toBeDefined()
  expect(screen.getByText('Работает 3 мин · пост 84996720…')).toBeDefined()
})

test('kind is shown when the name differs from it', () => {
  render(<AgentDesk agent={agent({ name: 'Автор про .NET' })} now={now} />)

  expect(screen.getByRole('heading', { name: 'Автор про .NET' })).toBeDefined()
  expect(screen.getByText('Автор', { selector: '.desk-kind' })).toBeDefined()
})

test('card shows name and last action without repeating the kind', () => {
  const card = agent({
    state: 'Error',
    lastRun: { at: minutesAgo(5), outcome: 'Failed', postId: null, fromStatus: 'Idea', toStatus: null, detail: 'Claude недоступен' },
  })

  render(<AgentDesk agent={card} now={now} />)

  expect(screen.getByRole('heading', { name: 'Автор' })).toBeDefined()
  expect(screen.queryByText('Автор', { selector: '.desk-kind' })).toBeNull()
  expect(screen.getByText('Сбой: Claude недоступен · 5 мин назад')).toBeDefined()
})
