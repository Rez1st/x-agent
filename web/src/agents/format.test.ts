import { describe, expect, test } from 'vitest'
import { elapsed, lastActionText, timeAgo, workingText } from './format.ts'
import { agent, minutesAgo, now } from './testData.ts'

describe('elapsed and timeAgo', () => {
  test.each([
    [0, 'меньше минуты', 'только что'],
    [0.5, 'меньше минуты', 'только что'],
    [5, '5 мин', '5 мин назад'],
    [59, '59 мин', '59 мин назад'],
    [60, '1 ч', '1 ч назад'],
    [25 * 60, '1 дн', '1 дн назад'],
  ])('%s minutes ago', (minutes, span, ago) => {
    expect(elapsed(minutesAgo(minutes), now)).toBe(span)
    expect(timeAgo(minutesAgo(minutes), now)).toBe(ago)
  })

  test('a clock running behind does not show negative time', () => {
    expect(elapsed(minutesAgo(-3), now)).toBe('меньше минуты')
  })
})

describe('lastActionText', () => {
  const run = { at: minutesAgo(5), postId: 'post-id', fromStatus: null, toStatus: null, detail: null } as const

  test('agent that never ran', () => {
    expect(lastActionText(null, now)).toBe('Ещё не запускался')
  })

  test('post moved by the agent', () => {
    expect(lastActionText({ ...run, outcome: 'Done', fromStatus: 'Idea', toStatus: 'Draft' }, now)).toBe(
      'Идея → Черновик · 5 мин назад',
    )
  })

  test.each([
    ['3 ideas', 'Идей: 3'],
    ['1 idea', 'Идей: 1'],
    ['0 ideas', 'Идей: 0'],
  ])('scout result %s', (detail, text) => {
    expect(lastActionText({ ...run, outcome: 'Done', postId: null, detail }, now)).toBe(`${text} · 5 мин назад`)
  })

  test('run without progress and failed run', () => {
    expect(lastActionText({ ...run, outcome: 'NoProgress' }, now)).toBe('Без изменений · 5 мин назад')
    expect(lastActionText({ ...run, outcome: 'Failed', detail: 'Claude недоступен' }, now)).toBe(
      'Сбой: Claude недоступен · 5 мин назад',
    )
    expect(lastActionText({ ...run, outcome: 'Failed' }, now)).toBe('Сбой: без текста ошибки · 5 мин назад')
  })
})

test('values the page does not know are shown as they came', () => {
  const run = { at: minutesAgo(5), postId: null, detail: null } as const
  const unknown = JSON.parse('{"outcome":"Skipped","fromStatus":"Archived","toStatus":"Draft"}')

  expect(lastActionText({ ...run, ...unknown }, now)).toBe('Skipped · 5 мин назад')
  expect(lastActionText({ ...run, ...unknown, outcome: 'Done' }, now)).toBe('Archived → Черновик · 5 мин назад')
})

describe('workingText', () => {
  test('shows how long and on which post', () => {
    const card = agent({ state: 'Working', workingSince: minutesAgo(2), workingOnPostId: '84996720-ddb6-48bb-b3b8-c58a8ce53511' })

    expect(workingText(card, now)).toBe('Работает 2 мин · пост 84996720…')
  })

  test('scheduled agent works without a post', () => {
    expect(workingText(agent({ state: 'Working', workingSince: minutesAgo(0) }), now)).toBe('Работает меньше минуты')
  })
})
