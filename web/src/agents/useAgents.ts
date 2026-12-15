import { useEffect, useState } from 'react'
import type { AgentCard } from './types.ts'

export interface AgentsSnapshot {
  // null until the first answer arrives; kept when a later request fails.
  agents: AgentCard[] | null
  failed: boolean
  // When the last answer (or failure) came; relative times are counted from it, not from render.
  checkedAt: Date | null
}

// Polling until the live feed (SignalR) arrives in E3.5.
export function useAgents(refreshMs: number): AgentsSnapshot {
  const [snapshot, setSnapshot] = useState<AgentsSnapshot>({ agents: null, failed: false, checkedAt: null })

  useEffect(() => {
    const controller = new AbortController()
    const load = () =>
      fetch('/api/agents', { signal: controller.signal })
        .then((response) => {
          if (!response.ok) throw new Error(`Api answered ${response.status}`)
          return response.json() as Promise<AgentCard[]>
        })
        .then((agents) => setSnapshot({ agents, failed: false, checkedAt: new Date() }))
        .catch(() => {
          if (!controller.signal.aborted) {
            setSnapshot((previous) => ({ ...previous, failed: true, checkedAt: new Date() }))
          }
        })

    load()
    const timer = setInterval(load, refreshMs)
    return () => {
      clearInterval(timer)
      controller.abort()
    }
  }, [refreshMs])

  return snapshot
}
