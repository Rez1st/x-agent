import type { AgentCard, AgentKind, AgentLastRun, AgentState, PostStatus } from './types.ts'

export const kindLabels: Record<AgentKind, string> = {
  Scout: 'Разведчик',
  Writer: 'Автор',
  Critic: 'Критик',
  Stats: 'Статистик',
  Adapter: 'Адаптер',
}

export const stateLabels: Record<AgentState, string> = {
  Idle: 'Спит',
  Working: 'Работает',
  Error: 'Ошибка',
  Disabled: 'Выключен',
}

export const statusLabels: Record<PostStatus, string> = {
  Idea: 'Идея',
  Draft: 'Черновик',
  Reviewed: 'Проверен',
  RejectedByCritic: 'Отклонён критиком',
  Approved: 'Одобрен',
  RejectedByMarketer: 'Отклонён маркетологом',
  Published: 'Опубликован',
  Measured1h: 'Замер 1 ч',
  Measured24h: 'Замер 24 ч',
  Measured72h: 'Замер 72 ч',
  Analyzed: 'Разобран',
}

// A value the page does not know yet (a new agent kind, say) is shown as it came from the Api.
export function label(labels: Readonly<Record<string, string>>, value: string): string {
  return labels[value] ?? value
}

const minute = 60_000
const hour = 60 * minute
const day = 24 * hour

// Abbreviated units need no Russian plural forms.
export function elapsed(fromIso: string, now: Date): string {
  const ms = Math.max(0, now.getTime() - new Date(fromIso).getTime())
  if (ms < minute) return 'меньше минуты'
  if (ms < hour) return `${Math.floor(ms / minute)} мин`
  if (ms < day) return `${Math.floor(ms / hour)} ч`
  return `${Math.floor(ms / day)} дн`
}

export function timeAgo(fromIso: string, now: Date): string {
  const span = elapsed(fromIso, now)
  return span === 'меньше минуты' ? 'только что' : `${span} назад`
}

export function shortId(id: string): string {
  return `${id.slice(0, 8)}…`
}

export function workingText(agent: AgentCard, now: Date): string {
  const since = agent.workingSince ? ` ${elapsed(agent.workingSince, now)}` : ''
  const post = agent.workingOnPostId ? ` · пост ${shortId(agent.workingOnPostId)}` : ''
  return `${stateLabels.Working}${since}${post}`
}

export function lastActionText(run: AgentLastRun | null, now: Date): string {
  if (run === null) return 'Ещё не запускался'
  return `${action(run)} · ${timeAgo(run.at, now)}`
}

function action(run: AgentLastRun): string {
  switch (run.outcome) {
    case 'Done':
      if (run.fromStatus && run.toStatus) {
        return `${label(statusLabels, run.fromStatus)} → ${label(statusLabels, run.toStatus)}`
      }
      return ideas(run.detail) ?? run.detail ?? 'Готово'
    case 'NoProgress':
      return 'Без изменений'
    case 'Failed':
      return `Сбой: ${run.detail ?? 'без текста ошибки'}`
    default:
      return run.detail ?? String(run.outcome)
  }
}

// The Scout journals "3 ideas"; the office shows it in Russian.
function ideas(detail: string | null): string | null {
  const match = detail?.match(/^(\d+) ideas?$/)
  return match ? `Идей: ${match[1]}` : null
}
