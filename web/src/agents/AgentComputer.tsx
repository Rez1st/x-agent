import { kindLabels, label, lastActionText, stateLabels, workingText } from './format.ts'
import type { AgentCard } from './types.ts'

interface Props {
  agent: AgentCard
  now: Date
}

// The screen only decorates; the state is always written out in words as well.
export function AgentComputer({ agent, now }: Props) {
  const stateWord = label(stateLabels, agent.state)
  const state = agent.state === 'Working' ? workingText(agent, now) : stateWord
  const kind = label(kindLabels, agent.kind)

  return (
    <article className={`computer ${agent.state.toLowerCase()}`} aria-label={`${agent.name}: ${stateWord}`}>
      <div className="monitor" aria-hidden="true">
        <div className="screen">
          {agent.state === 'Working' && (
            <span className="typing">
              <i />
              <i />
              <i />
            </span>
          )}
          {agent.state === 'Idle' && <span className="sleep">z z z</span>}
          {agent.state === 'Error' && <span className="alarm">!</span>}
        </div>
      </div>
      <div className="stand" aria-hidden="true" />
      <h2 className="computer-name">{agent.name}</h2>
      {kind !== agent.name && <p className="computer-kind">{kind}</p>}
      <p className="computer-state">{state}</p>
      <p className="computer-last">{lastActionText(agent.lastRun, now)}</p>
    </article>
  )
}
