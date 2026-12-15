import type { AgentCard } from './types.ts'

export const now = new Date('2026-12-15T09:00:00Z')

export function minutesAgo(minutes: number): string {
  return new Date(now.getTime() - minutes * 60_000).toISOString()
}

export function agent(overrides: Partial<AgentCard> = {}): AgentCard {
  return {
    id: '01a278e0-a8e2-78f6-a4d4-d4b539395628',
    name: 'Автор',
    kind: 'Writer',
    enabled: true,
    state: 'Idle',
    workingSince: null,
    workingOnPostId: null,
    lastRun: null,
    ...overrides,
  }
}
