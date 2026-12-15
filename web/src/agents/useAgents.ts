import { useEffect, useState } from 'react'
import type { AgentCard } from './types.ts'

export interface AgentsSnapshot {
  // null until the first answer arrives; kept when a later request fails.
  agents: AgentCard[] | null
  failed: boolean
  // When the shown agents arrived. Relative times count from it, so they stop growing while the Api is down.
  receivedAt: Date | null
}

// Polling until the live feed (SignalR) arrives in E3.5. The next request waits for the previous
// answer, so slow answers cannot overlap or arrive out of order; a request that hangs counts as a failure.
export function useAgents(refreshMs: number, timeoutMs = 4_000): AgentsSnapshot {
  const [snapshot, setSnapshot] = useState<AgentsSnapshot>({ agents: null, failed: false, receivedAt: null })

  useEffect(() => {
    const unmount = new AbortController()
    let next: ReturnType<typeof setTimeout> | undefined

    const load = async () => {
      const request = new AbortController()
      const abort = () => request.abort()
      unmount.signal.addEventListener('abort', abort)
      const timeout = setTimeout(abort, timeoutMs)
      try {
        const response = await fetch('/api/agents', { signal: request.signal })
        if (!response.ok) throw new Error(`Api answered ${response.status}`)
        const agents = parseAgents(await response.json())
        setSnapshot({ agents, failed: false, receivedAt: new Date() })
      } catch {
        if (!unmount.signal.aborted) {
          setSnapshot((previous) => ({ ...previous, failed: true }))
        }
      } finally {
        clearTimeout(timeout)
        unmount.signal.removeEventListener('abort', abort)
      }

      if (!unmount.signal.aborted) {
        next = setTimeout(load, refreshMs)
      }
    }

    void load()
    return () => {
      clearTimeout(next)
      unmount.abort()
    }
  }, [refreshMs, timeoutMs])

  return snapshot
}

// Only the shape the page cannot work without; unknown enum values are shown as they come.
function parseAgents(body: unknown): AgentCard[] {
  if (!Array.isArray(body) || !body.every(isAgentCard)) {
    throw new Error('Api answered with something that is not a list of agents')
  }

  return body
}

function isAgentCard(value: unknown): value is AgentCard {
  if (typeof value !== 'object' || value === null) return false
  const card = value as Record<string, unknown>
  return typeof card.id === 'string' && typeof card.name === 'string' && typeof card.kind === 'string' && typeof card.state === 'string'
}
