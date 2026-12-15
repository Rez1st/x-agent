import { expect, test } from 'vitest'
import { boardLines, parseCounts } from './postCounts.ts'

test('rejected and unknown statuses are not on the board', () => {
  const lines = boardLines([
    { status: 'RejectedByCritic', count: 5 },
    { status: 'RejectedByMarketer', count: 2 },
    { status: 'Archived' as never, count: 9 },
    { status: 'Analyzed', count: 1 },
  ])

  expect(lines).toEqual([
    { label: 'Идеи', count: 0 },
    { label: 'Черновики', count: 0 },
    { label: 'Ждут тебя', count: 0 },
    { label: 'Опубликовано', count: 1 },
  ])
})

test.each([null, {}, [{ status: 'Idea' }], [{ status: 1, count: 1 }]])('answer %j is not a list of counts', (body) => {
  expect(() => parseCounts(body)).toThrow()
})
