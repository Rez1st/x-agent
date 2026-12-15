import { act, renderHook } from '@testing-library/react'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { useAgents } from '../agents/useAgents.ts'
import { agent } from '../agents/testData.ts'

interface Call {
  signal: AbortSignal
  answer: (body: unknown, status?: number) => void
}

let calls: Call[] = []

// Each request waits until the test answers it, or rejects as a browser does when aborted.
function stubFetch() {
  calls = []
  vi.stubGlobal(
    'fetch',
    vi.fn(
      (_url: string, init: RequestInit) =>
        new Promise<Response>((resolve, reject) => {
          const signal = init.signal as AbortSignal
          signal.addEventListener('abort', () => reject(new DOMException('aborted', 'AbortError')))
          calls.push({ signal, answer: (body, status = 200) => resolve(new Response(JSON.stringify(body), { status })) })
        }),
    ),
  )
}

async function wait(ms: number) {
  await act(() => vi.advanceTimersByTimeAsync(ms))
}

async function answer(call: number, body: unknown, status?: number) {
  await act(async () => calls[call].answer(body, status))
}

beforeEach(() => {
  vi.useFakeTimers()
  stubFetch()
})

afterEach(() => {
  vi.useRealTimers()
})

test('next request waits for the previous answer', async () => {
  renderHook(() => useAgents(5_000, 60_000))

  await wait(20_000)
  expect(calls).toHaveLength(1)

  await answer(0, [])
  await wait(4_999)
  expect(calls).toHaveLength(1)
  await wait(1)
  expect(calls).toHaveLength(2)
})

test('hung request counts as a failure and polling goes on', async () => {
  const { result } = renderHook(() => useAgents(5_000, 4_000))

  await wait(4_000)

  expect(calls[0].signal.aborted).toBe(true)
  expect(result.current.failed).toBe(true)
  await wait(5_000)
  expect(calls).toHaveLength(2)
})

test('failure keeps the last agents and their time, recovery clears the warning', async () => {
  const { result } = renderHook(() => useAgents(5_000))
  await answer(0, [agent()])
  const receivedAt = result.current.receivedAt

  await wait(5_000)
  await answer(1, '', 500)

  expect(result.current.failed).toBe(true)
  expect(result.current.data).toEqual([agent()])
  expect(result.current.receivedAt).toBe(receivedAt)

  await wait(5_000)
  await answer(2, [])

  expect(result.current.failed).toBe(false)
  expect(result.current.data).toEqual([])
})

test.each([{ agents: [] }, [{ id: 1 }], null])('answer %j is not a list of agents', async (body) => {
  const { result } = renderHook(() => useAgents(5_000))

  await answer(0, body)

  expect(result.current.failed).toBe(true)
  expect(result.current.data).toBeNull()
})

test('leaving the page cancels the request and stops polling', async () => {
  const { result, unmount } = renderHook(() => useAgents(5_000))

  unmount()
  await wait(20_000)

  expect(calls[0].signal.aborted).toBe(true)
  expect(calls).toHaveLength(1)
  expect(result.current.failed).toBe(false)
})
