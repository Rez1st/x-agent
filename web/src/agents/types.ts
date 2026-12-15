// Mirrors GET /api/agents (XAgent.Infrastructure.Persistence.AgentCard); enums come as text.
export type AgentKind = 'Scout' | 'Writer' | 'Critic' | 'Stats' | 'Adapter'

export type AgentState = 'Idle' | 'Working' | 'Error' | 'Disabled'

export type RunOutcome = 'Done' | 'NoProgress' | 'Failed'

export type PostStatus =
  | 'Idea'
  | 'Draft'
  | 'Reviewed'
  | 'RejectedByCritic'
  | 'Approved'
  | 'RejectedByMarketer'
  | 'Published'
  | 'Measured1h'
  | 'Measured24h'
  | 'Measured72h'
  | 'Analyzed'

export interface AgentLastRun {
  at: string
  outcome: RunOutcome
  postId: string | null
  fromStatus: PostStatus | null
  toStatus: PostStatus | null
  detail: string | null
}

export interface AgentCard {
  id: string
  name: string
  kind: AgentKind
  enabled: boolean
  state: AgentState
  workingSince: string | null
  workingOnPostId: string | null
  lastRun: AgentLastRun | null
}
