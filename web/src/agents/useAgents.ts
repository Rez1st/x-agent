import { usePolling } from '../api/usePolling.ts'
import type { AgentCard } from './types.ts'

export function useAgents(refreshMs: number, timeoutMs?: number) {
  return usePolling('/api/agents', parseAgents, refreshMs, timeoutMs)
}

// Only the shape the page cannot work without; unknown enum values are shown as they come.
export function parseAgents(body: unknown): AgentCard[] {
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
