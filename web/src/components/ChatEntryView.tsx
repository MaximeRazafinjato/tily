import { memo, useState } from 'react'
import { allowChatRequest, answerChatQuestion, denyChatRequest } from '../chat/chatActions'
import { ChatDecision, ChatEntryKind, type ChatEntry } from '../chat/chatStore'

interface ChatEntryViewProps {
  pane: string
  item: ChatEntry
}

const SMALL = 'cursor-pointer rounded border px-[8px] py-[2px] text-[11px] disabled:cursor-default disabled:opacity-50'
const PRIMARY = `${SMALL} border-tily-green text-tily-green-deep hover:bg-tily-green-soft`
const SECONDARY = `${SMALL} border-tily-line text-tily-ink hover:bg-tily-green-hover`
const CARD = 'rounded border border-tily-warning/60 bg-tily-paper px-2 py-[6px]'

const DECISIONS: Record<ChatDecision, string> = {
  [ChatDecision.Pending]: '',
  [ChatDecision.Allowed]: 'Autorisé',
  [ChatDecision.Denied]: 'Refusé',
}

function ToolLine({ item }: { item: ChatEntry }) {
  const [open, setOpen] = useState(false)
  const handleToggle = () => setOpen((current) => !current)
  return (
    <div data-chat-tool={item.toolName} className="text-[11px]">
      <button type="button" className="flex w-full min-w-0 cursor-pointer items-baseline gap-[6px] text-left text-tily-ink-soft hover:text-tily-ink" onClick={handleToggle}>
        <span className="text-tily-muted">{open ? '▾' : '▸'}</span>
        <span className="shrink-0 font-semibold">{item.toolName}</span>
        <span className="min-w-0 truncate font-mono">{item.summary}</span>
        {item.isError && <span className="shrink-0 text-tily-error">échec</span>}
      </button>
      {open && item.result !== undefined && <pre className="mt-1 max-h-[160px] overflow-auto rounded bg-tily-paper px-2 py-1 font-mono text-[11px] whitespace-pre-wrap text-tily-ink-soft">{item.result || '(vide)'}</pre>}
    </div>
  )
}

function PermissionCard({ pane, item }: ChatEntryViewProps) {
  const pending = item.decision === ChatDecision.Pending
  const handleAllow = () => allowChatRequest(pane, item)
  const handleDeny = () => denyChatRequest(pane, item)
  return (
    <div data-chat-permission={item.decision} className={CARD}>
      <div className="text-[11px] font-semibold text-tily-ink">Autorisation · {item.toolName}</div>
      <p className="mt-1 font-mono text-[11px] break-all text-tily-ink-soft">{item.summary}</p>
      {pending ? (
        <div className="mt-[6px] flex gap-2">
          <button type="button" className={PRIMARY} onClick={handleAllow}>
            Autoriser
          </button>
          <button type="button" className={SECONDARY} onClick={handleDeny}>
            Refuser
          </button>
        </div>
      ) : (
        <p className="mt-1 text-[11px] text-tily-muted">{DECISIONS[item.decision ?? ChatDecision.Pending]}</p>
      )}
    </div>
  )
}

function QuestionCard({ pane, item }: ChatEntryViewProps) {
  const pending = item.decision === ChatDecision.Pending
  const [answers, setAnswers] = useState<Record<string, string>>({})
  const questions = item.questions ?? []
  const complete = questions.every((question) => answers[question.question])
  const handleSend = () => answerChatQuestion(pane, item, answers)
  return (
    <div data-chat-question={item.decision} className={CARD}>
      {questions.map((question) => (
        <div key={question.question} className="mb-[6px]">
          <p className="text-[12px] text-tily-ink">{question.question}</p>
          <div className="mt-1 flex flex-wrap gap-1">
            {question.options.map((option) => (
              <button
                key={option.label}
                type="button"
                disabled={!pending}
                aria-pressed={answers[question.question] === option.label}
                data-tip={option.description}
                className={answers[question.question] === option.label ? PRIMARY : SECONDARY}
                onClick={() => setAnswers((current) => ({ ...current, [question.question]: option.label }))}
              >
                {option.label}
              </button>
            ))}
          </div>
        </div>
      ))}
      {pending ? (
        <button type="button" className={PRIMARY} disabled={!complete} onClick={handleSend}>
          Répondre
        </button>
      ) : (
        <p className="text-[11px] text-tily-muted">Répondu</p>
      )}
    </div>
  )
}

function PlanCard({ pane, item }: ChatEntryViewProps) {
  const pending = item.decision === ChatDecision.Pending
  const handleApprove = () => allowChatRequest(pane, item)
  const handleKeep = () => denyChatRequest(pane, item, 'Garde le plan : je veux le revoir avant que tu commences.')
  return (
    <div data-chat-plan={item.decision} className={CARD}>
      <div className="text-[11px] font-semibold text-tily-ink">Plan de Claude</div>
      <pre className="mt-1 max-h-[240px] overflow-auto font-sans text-[12px] whitespace-pre-wrap text-tily-ink">{item.text}</pre>
      {pending ? (
        <div className="mt-[6px] flex gap-2">
          <button type="button" className={PRIMARY} onClick={handleApprove}>
            Valider le plan
          </button>
          <button type="button" className={SECONDARY} onClick={handleKeep}>
            Le revoir
          </button>
        </div>
      ) : (
        <p className="mt-1 text-[11px] text-tily-muted">{item.decision === ChatDecision.Allowed ? 'Plan validé' : 'Plan à revoir'}</p>
      )}
    </div>
  )
}

export const ChatEntryView = memo(function ChatEntryView({ pane, item }: ChatEntryViewProps) {
  switch (item.kind) {
    case ChatEntryKind.User:
      return <p className="self-end rounded bg-tily-green-soft px-2 py-1 text-[12px] whitespace-pre-wrap text-tily-ink">{item.text}</p>
    case ChatEntryKind.Assistant:
      return <p className="text-[12px] whitespace-pre-wrap text-tily-ink">{item.text}</p>
    case ChatEntryKind.Tool:
      return <ToolLine item={item} />
    case ChatEntryKind.Permission:
      return <PermissionCard pane={pane} item={item} />
    case ChatEntryKind.Question:
      return <QuestionCard pane={pane} item={item} />
    case ChatEntryKind.Plan:
      return <PlanCard pane={pane} item={item} />
    default:
      return <p className="text-[11px] text-tily-muted italic">{item.text}</p>
  }
})
