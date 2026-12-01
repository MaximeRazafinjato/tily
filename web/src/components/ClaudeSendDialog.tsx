import { useEffect, useMemo, useRef, type ChangeEvent, type KeyboardEvent, type PointerEvent } from 'react'
import { AgentState } from '../bridge/messages'
import type { ContextPiece } from '../claude/claudeContext'
import { claudeRecipients, recipientLabel, type ClaudeRecipient } from '../claude/claudeRecipients'
import { addLastOutput, canAddLastOutput, cancelSendToClaude, deliverToClaude, NEW_CLAUDE, waitingRefusal } from '../claude/claudeSendActions'
import { useAgentStore } from '../store/agentStore'
import { useClaudeSendStore, type ClaudeSendRequest } from '../store/claudeSendStore'
import { useSessionStore } from '../store/sessionStore'
import { shortcutText } from '../keyboard/shortcutLabels'
import { Command } from '../keyboard/commands'
import { AgentStateIcon } from './AgentStateIcon'
import { keepTabInside } from './focusTrap'

const TITLE = 'Envoyer à Claude'
const BUTTON = 'cursor-pointer rounded border px-3 py-1.5 text-[12px] disabled:cursor-default disabled:opacity-50'
const PRIMARY = `${BUTTON} border-tily-green text-tily-green-deep hover:bg-tily-green-soft`
const SECONDARY = `${BUTTON} border-tily-line text-tily-ink hover:bg-tily-green-hover`
const CHIP = 'inline-flex max-w-full items-center gap-1.5 rounded-full border px-2.5 py-1 text-[12px]'
const RECIPIENT_ON = `${CHIP} cursor-pointer border-tily-green bg-tily-green-soft text-tily-ink`
const RECIPIENT_OFF = `${CHIP} cursor-pointer border-tily-line text-tily-ink-soft hover:bg-tily-green-hover`
const FIELD_LABEL = 'mb-1.5 text-[11px] text-tily-muted'
const ENTER = 'Enter'
const ESCAPE = 'Escape'

interface RecipientChipProps {
  recipient: ClaudeRecipient
  chosen: boolean
}

function RecipientChip({ recipient, chosen }: RecipientChipProps) {
  const handleChoose = () => useClaudeSendStore.getState().chooseRecipient(recipient.paneId)
  return (
    <button type="button" role="radio" aria-checked={chosen} className={chosen ? RECIPIENT_ON : RECIPIENT_OFF} onClick={handleChoose}>
      <AgentStateIcon state={recipient.state} />
      <span className="truncate">{recipientLabel(recipient)}</span>
    </button>
  )
}

function NewClaudeChip({ chosen }: { chosen: boolean }) {
  const handleChoose = () => useClaudeSendStore.getState().chooseRecipient(NEW_CLAUDE)
  return (
    <button type="button" role="radio" aria-checked={chosen} data-tip="Lance Claude Code dans un split à côté et lui remet le texte dès qu’il est prêt" className={chosen ? RECIPIENT_ON : RECIPIENT_OFF} onClick={handleChoose}>
      <span aria-hidden="true">＋</span>
      <span className="truncate">Nouveau Claude à côté</span>
    </button>
  )
}

function PieceChip({ piece }: { piece: ContextPiece }) {
  const handleRemove = () => useClaudeSendStore.getState().removePiece(piece.id)
  return (
    <span className={`${CHIP} border-tily-line bg-tily-paper text-tily-ink`}>
      <span className="truncate" data-tip={piece.heading}>
        {piece.label}
      </span>
      <button type="button" aria-label={`Retirer « ${piece.label} »`} data-tip="Retirer" className="cursor-pointer rounded px-0.5 text-tily-muted hover:text-tily-ink" onClick={handleRemove}>
        ✕
      </button>
    </span>
  )
}

function ClaudeSendContent({ request }: { request: ClaudeSendRequest }) {
  const messageRef = useRef<HTMLTextAreaElement>(null)
  const session = useSessionStore((state) => state.session)
  const agents = useAgentStore((state) => state.agents)
  const recipients = useMemo(() => (session ? claudeRecipients(session, agents, request.originPaneId) : []), [session, agents, request.originPaneId])
  const chosen = recipients.find((recipient) => recipient.paneId === request.recipientId)
  const newChosen = request.recipientId === NEW_CLAUDE && request.originPaneId !== null
  const sendKeys = shortcutText(Command.SendToClaude)

  useEffect(() => {
    messageRef.current?.focus()
  }, [])

  useEffect(() => {
    const fallback = recipients[0]?.paneId ?? (request.originPaneId ? NEW_CLAUDE : null)
    if (!chosen && !newChosen && fallback) {
      useClaudeSendStore.getState().chooseRecipient(fallback)
    }
  }, [chosen, newChosen, recipients, request.originPaneId])

  const handleBackdropPointerDown = (event: PointerEvent<HTMLDivElement>) => {
    if (event.target === event.currentTarget) {
      cancelSendToClaude()
    }
  }

  const handleMessageChange = (event: ChangeEvent<HTMLTextAreaElement>) => useClaudeSendStore.getState().setMessage(event.target.value)

  const handleDialogKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
    if (event.key === ESCAPE) {
      event.preventDefault()
      cancelSendToClaude()
      return
    }
    keepTabInside(event)
  }

  const handleMessageKeyDown = (event: KeyboardEvent<HTMLTextAreaElement>) => {
    if (event.key !== ENTER || event.shiftKey || event.altKey || event.nativeEvent.isComposing) {
      return
    }
    event.preventDefault()
    deliverToClaude(event.ctrlKey)
  }

  const handleInsert = () => deliverToClaude(false)
  const handleSend = () => deliverToClaude(true)

  const blocked = newChosen ? false : !chosen || chosen.state === AgentState.Waiting

  return (
    <div className="absolute inset-0 z-40 flex items-start justify-center bg-tily-paper/60 pt-[12vh]" onPointerDown={handleBackdropPointerDown}>
      <div role="dialog" aria-label={TITLE} className="flex max-h-[76vh] w-[560px] max-w-[94vw] flex-col rounded-lg border border-tily-line bg-tily-panel shadow-xl" onKeyDown={handleDialogKeyDown}>
        <div className="flex items-baseline justify-between border-b border-tily-line px-4 py-3">
          <h2 className="text-[15px] font-semibold text-tily-ink">{TITLE}</h2>
          {sendKeys && <span className="text-[11px] text-tily-muted">{sendKeys}</span>}
        </div>
        <div className="flex min-h-0 flex-1 flex-col gap-4 overflow-y-auto px-4 py-4">
          <div>
            <div className={FIELD_LABEL}>À</div>
            <div role="radiogroup" aria-label="Destinataire" className="flex flex-wrap gap-1.5">
              {recipients.map((recipient) => (
                <RecipientChip key={recipient.paneId} recipient={recipient} chosen={recipient.paneId === chosen?.paneId} />
              ))}
              {request.originPaneId && <NewClaudeChip chosen={newChosen} />}
            </div>
            {recipients.length === 0 && <p className="mt-1.5 text-[12px] text-tily-muted">Aucun Claude Code ne tourne dans Tily : un nouveau démarre à côté du pane.</p>}
            {chosen?.state === AgentState.Waiting && <p className="mt-1.5 text-[12px] text-tily-warning">{waitingRefusal(chosen)}</p>}
          </div>
          <div>
            <div className={FIELD_LABEL}>Contexte</div>
            <div className="flex flex-wrap items-center gap-1.5">
              {request.pieces.map((piece) => (
                <PieceChip key={piece.id} piece={piece} />
              ))}
              {canAddLastOutput(request.originPaneId, request.pieces) && (
                <button type="button" className={`${CHIP} cursor-pointer border-dashed border-tily-line text-tily-ink-soft hover:bg-tily-green-hover`} onClick={addLastOutput}>
                  ＋ Sortie de la dernière commande
                </button>
              )}
              {request.pieces.length === 0 && !canAddLastOutput(request.originPaneId, request.pieces) && <span className="text-[12px] text-tily-muted">Aucun : sélectionnez du texte dans un terminal avant d’ouvrir.</span>}
            </div>
          </div>
          <div>
            <label className={FIELD_LABEL} htmlFor="claude-send-message">
              Message
            </label>
            <textarea
              id="claude-send-message"
              ref={messageRef}
              rows={3}
              value={request.message}
              placeholder="Facultatif"
              className="mt-1.5 w-full resize-y rounded border border-tily-line bg-tily-paper px-2.5 py-2 text-[13px] text-tily-ink outline-none focus:border-tily-green"
              onChange={handleMessageChange}
              onKeyDown={handleMessageKeyDown}
            />
          </div>
        </div>
        <div className="flex items-center justify-end gap-2 border-t border-tily-line px-4 py-3">
          <button type="button" className={SECONDARY} data-tip="Entrée" disabled={blocked} onClick={handleInsert}>
            Insérer
          </button>
          <button type="button" className={PRIMARY} data-tip="Ctrl+Entrée" disabled={blocked} onClick={handleSend}>
            Envoyer
          </button>
        </div>
      </div>
    </div>
  )
}

export function ClaudeSendDialog() {
  const request = useClaudeSendStore((state) => state.request)
  return request ? <ClaudeSendContent request={request} /> : null
}
