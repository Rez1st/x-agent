import { AgentComputer } from './AgentComputer.tsx'
import { useAgents } from './useAgents.ts'

interface Props {
  refreshMs?: number
}

export function Office({ refreshMs = 5_000 }: Props) {
  const { agents, failed, receivedAt } = useAgents(refreshMs)

  return (
    <section aria-label="Офис агентов">
      {failed && (
        <p className="office-warning" role="alert">
          {agents ? 'Api недоступен: показаны последние полученные данные' : 'Api недоступен'}
        </p>
      )}
      {agents === null && !failed && <p className="office-note">Загружаю агентов…</p>}
      {agents?.length === 0 && <p className="office-note">Агентов пока нет</p>}
      {agents && agents.length > 0 && receivedAt && (
        <ul className="office">
          {agents.map((agent) => (
            <li key={agent.id}>
              <AgentComputer agent={agent} now={receivedAt} />
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}
