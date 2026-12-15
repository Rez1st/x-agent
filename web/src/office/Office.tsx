import './office.css'
import { AgentDesk, DeskScene } from '../agents/AgentDesk.tsx'
import { useAgents } from '../agents/useAgents.ts'
import { Board } from './Board.tsx'
import { boardLines, usePostCounts } from './postCounts.ts'

interface Props {
  refreshMs?: number
}

const clock = new Intl.DateTimeFormat('ru-RU', { hour: '2-digit', minute: '2-digit', second: '2-digit' })

export function Office({ refreshMs = 5_000 }: Props) {
  const { data: agents, failed, receivedAt } = useAgents(refreshMs)
  const counts = usePostCounts(refreshMs)

  return (
    <section className="room" aria-label="Офис агентов">
      <div className="room-wall">
        <div className="room-window" aria-hidden="true" />
        <Board lines={counts.data ? boardLines(counts.data) : null} />
        <div className="room-spacer" />
        <Connection failed={failed} receivedAt={receivedAt} />
        <div className="room-plant" aria-hidden="true">
          <span className="plant-leaves" />
          <span className="plant-pot" />
        </div>
      </div>
      <div className="room-floor">
        {agents === null && !failed && <p className="room-note">Загружаю агентов…</p>}
        {agents?.length === 0 && <EmptyOffice />}
        {agents && agents.length > 0 && receivedAt && (
          <ul className="room-desks">
            {agents.map((agent) => (
              <li key={agent.id}>
                <AgentDesk agent={agent} now={receivedAt} />
              </li>
            ))}
          </ul>
        )}
      </div>
    </section>
  )
}

function Connection({ failed, receivedAt }: { failed: boolean; receivedAt: Date | null }) {
  if (failed) {
    return (
      <p className="room-sign offline" role="alert">
        Нет связи с Api{receivedAt && ` · данные от ${clock.format(receivedAt)}`}
      </p>
    )
  }

  return <p className="room-sign">{receivedAt ? `На связи · обновлено в ${clock.format(receivedAt)}` : 'Подключаюсь…'}</p>
}

function EmptyOffice() {
  return (
    <div className="room-empty">
      <ul className="room-desks" aria-hidden="true">
        {[1, 2, 3].map((desk) => (
          <li key={desk} className="desk disabled">
            <DeskScene state="Disabled" work="" />
          </li>
        ))}
      </ul>
      <p className="room-note">
        <strong>Агентов пока нет</strong>
        <br />
        Появятся с первыми агентами
      </p>
    </div>
  )
}
