import { render, screen } from '@testing-library/react'
import { expect, test } from 'vitest'
import { AgentComputer } from './AgentComputer.tsx'
import { agent, minutesAgo, now } from './testData.ts'
import type { AgentState } from './types.ts'

test.each<[AgentState, string]>([
  ['Idle', 'Спит'],
  ['Error', 'Ошибка'],
  ['Disabled', 'Выключен'],
])('%s is written out in words, not only shown by colour', (state, word) => {
  render(<AgentComputer agent={agent({ state })} now={now} />)

  const computer = screen.getByRole('article', { name: `Автор: ${word}` })
  expect(computer.className).toContain(state.toLowerCase())
  expect(screen.getByText(word)).toBeDefined()
})

test('unknown kind and state are shown as they came', () => {
  const card = JSON.parse(JSON.stringify(agent({ name: 'Ревьюер' })))
  card.kind = 'Reviewer'
  card.state = 'Paused'

  render(<AgentComputer agent={card} now={now} />)

  expect(screen.getByRole('article', { name: 'Ревьюер: Paused' })).toBeDefined()
  expect(screen.getByText('Reviewer', { selector: '.computer-kind' })).toBeDefined()
})

test('working agent shows time and post', () => {
  const card = agent({ state: 'Working', workingSince: minutesAgo(3), workingOnPostId: '84996720-ddb6-48bb-b3b8-c58a8ce53511' })

  render(<AgentComputer agent={card} now={now} />)

  expect(screen.getByRole('article', { name: 'Автор: Работает' })).toBeDefined()
  expect(screen.getByText('Работает 3 мин · пост 84996720…')).toBeDefined()
})

test('kind is shown when the name differs from it', () => {
  render(<AgentComputer agent={agent({ name: 'Автор про .NET' })} now={now} />)

  expect(screen.getByRole('heading', { name: 'Автор про .NET' })).toBeDefined()
  expect(screen.getByText('Автор', { selector: '.computer-kind' })).toBeDefined()
})

test('card shows name and last action without repeating the kind', () => {
  const card = agent({
    state: 'Error',
    lastRun: { at: minutesAgo(5), outcome: 'Failed', postId: null, fromStatus: 'Idea', toStatus: null, detail: 'Claude недоступен' },
  })

  render(<AgentComputer agent={card} now={now} />)

  expect(screen.getByRole('heading', { name: 'Автор' })).toBeDefined()
  expect(screen.queryByText('Автор', { selector: '.computer-kind' })).toBeNull()
  expect(screen.getByText('Сбой: Claude недоступен · 5 мин назад')).toBeDefined()
})
