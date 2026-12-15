import type { BoardLine } from './postCounts.ts'

interface Props {
  lines: BoardLine[] | null
}

export function Board({ lines }: Props) {
  return (
    <section className="board" aria-label="Доска">
      <h2 className="board-title">Доска</h2>
      <dl className="board-lines">
        {(lines ?? placeholder).map((line) => (
          <div key={line.label} className="board-line">
            <dt>{line.label}</dt>
            <dd>{lines ? line.count : '—'}</dd>
          </div>
        ))}
      </dl>
    </section>
  )
}

const placeholder: BoardLine[] = ['Идеи', 'Черновики', 'Ждут тебя', 'Опубликовано'].map((label) => ({ label, count: 0 }))
