import './AgentDesk.css'
import { kindLabels, label, lastActionText, stateLabels, workingText } from './format.ts'
import type { AgentCard } from './types.ts'

// What a working agent types on its screen.
const workLabels: Readonly<Record<string, string>> = {
  Scout: 'ищу темы',
  Writer: 'пишу',
  Critic: 'проверяю',
  Stats: 'считаю',
  Adapter: 'разбираю',
}

interface Props {
  agent: AgentCard
  now: Date
}

// The drawing only decorates; the state is always written out in words under the desk.
export function AgentDesk({ agent, now }: Props) {
  const stateWord = label(stateLabels, agent.state)
  const state = agent.state === 'Working' ? workingText(agent, now) : stateWord
  const kind = label(kindLabels, agent.kind)

  return (
    <article className={`desk ${agent.state.toLowerCase()} kind-${agent.kind.toLowerCase()}`} aria-label={`${agent.name}: ${stateWord}`}>
      <DeskScene state={agent.state} work={workLabels[agent.kind] ?? 'работаю'} />
      <h2 className="desk-name">{agent.name}</h2>
      {kind !== agent.name && <p className="desk-kind">{kind}</p>}
      <p className="desk-state">{state}</p>
      <p className="desk-last">{lastActionText(agent.lastRun, now)}</p>
    </article>
  )
}

interface SceneProps {
  state: string
  work: string
}

export function DeskScene({ state, work }: SceneProps) {
  return (
    <div className="desk-scene" aria-hidden="true">
      {state === 'Error' && <span className="desk-lamp" />}
      <div className="desk-monitor">
        <div className="desk-screen">
          {state === 'Working' && (
            <span className="screen-text">
              {work}
              <span className="screen-cursor">_</span>
            </span>
          )}
          {state === 'Idle' && <span className="screen-sleep">z z z</span>}
          {state === 'Error' && <span className="screen-alarm">!</span>}
        </div>
      </div>
      <div className="desk-stand" />
      {state !== 'Disabled' && (
        <div className="person">
          <div className="person-head" />
          <div className="person-body" />
          {state === 'Idle' && <span className="person-zzz">z</span>}
          {state === 'Error' && <span className="person-puzzled">?</span>}
        </div>
      )}
      <div className="desk-top" />
      <div className="desk-leg left" />
      <div className="desk-leg right" />
      <div className="desk-chair" />
    </div>
  )
}
