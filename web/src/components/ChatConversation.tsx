import { useEffect, useRef, useState, type ChangeEvent, type KeyboardEvent } from 'react'
import { interruptChat, requestChatHistory, sendChat } from '../chat/chatActions'
import { EMPTY_CONVERSATION, useChatStore } from '../chat/chatStore'
import { ChatEntryView } from './ChatEntryView'

interface ChatConversationProps {
  pane: string
  title?: string
  savedSession?: string
  fill?: boolean
  takesPaneFocus?: boolean
  onResume: () => void
  onTerminal: () => void
}

const SECTION = 'text-[11px] font-semibold text-tily-muted uppercase'
const SMALL = 'shrink-0 cursor-pointer rounded border border-tily-line px-[8px] py-[2px] text-[11px] text-tily-ink hover:bg-tily-green-hover disabled:cursor-default disabled:opacity-50'
const PRIMARY = 'shrink-0 cursor-pointer rounded border border-tily-green px-[8px] py-[2px] text-[11px] text-tily-green-deep hover:bg-tily-green-soft disabled:cursor-default disabled:opacity-50'

export function ChatConversation({ pane, title = 'Conversation', savedSession, fill = false, takesPaneFocus = false, onResume, onTerminal }: ChatConversationProps) {
  const conversation = useChatStore((state) => state.conversations[pane]) ?? EMPTY_CONVERSATION
  const [draft, setDraft] = useState('')
  const listRef = useRef<HTMLDivElement>(null)
  const count = conversation.entries.length
  const streaming = conversation.streaming

  useEffect(() => {
    if (savedSession) {
      requestChatHistory(pane, savedSession)
    }
  }, [pane, savedSession])

  useEffect(() => {
    const list = listRef.current
    if (list) {
      list.scrollTop = list.scrollHeight
    }
  }, [count, streaming])

  const handleDraft = (event: ChangeEvent<HTMLTextAreaElement>) => setDraft(event.target.value)
  const handleSend = () => {
    if (draft.trim()) {
      sendChat(pane, draft)
      setDraft('')
    }
  }
  const handleKeyDown = (event: KeyboardEvent<HTMLTextAreaElement>) => {
    if (event.key === 'Enter' && event.ctrlKey) {
      event.preventDefault()
      handleSend()
    }
  }
  const handleInterrupt = () => interruptChat(pane)
  const resumable = Boolean(conversation.sessionId || savedSession)

  return (
    <div data-chat-conversation={conversation.running ? (conversation.working ? 'working' : 'idle') : 'stopped'} data-chat-pane={pane} className={`flex min-h-0 flex-col gap-[6px] ${fill ? 'h-full' : ''}`}>
      <div className="flex items-center gap-2">
        <span className={`${SECTION} min-w-0 flex-1 truncate`}>{title}</span>
        {resumable ? (
          <button type="button" className={SMALL} data-tip="Arrête la conversation ici et la reprend dans Claude Code, dans un terminal" onClick={onTerminal}>
            Ouvrir dans un terminal
          </button>
        ) : null}
      </div>
      <div ref={listRef} className={`flex min-h-[80px] flex-col gap-[6px] overflow-y-auto rounded border border-tily-line px-2 py-[6px] ${fill ? 'flex-1' : 'max-h-[420px]'}`}>
        {conversation.entries.map((item) => (
          <ChatEntryView key={item.id} pane={pane} item={item} />
        ))}
        {streaming && <p className="text-[12px] whitespace-pre-wrap text-tily-ink-soft">{streaming}</p>}
        {conversation.entries.length === 0 && !streaming && <p className="text-[11px] text-tily-muted">{conversation.running ? 'Claude démarre…' : 'Aucune conversation en cours.'}</p>}
      </div>
      {conversation.error && <p className="text-[11px] text-tily-error">{conversation.error}</p>}
      {conversation.running ? (
        <>
          <textarea
            rows={3}
            value={draft}
            aria-label="Message à Claude"
            data-overlay-default={takesPaneFocus ? '' : undefined}
            placeholder="Votre message (Ctrl + Entrée)"
            className="w-full resize-y rounded border border-tily-line bg-tily-paper px-2 py-1 text-[12px] text-tily-ink outline-none focus:border-tily-green"
            onChange={handleDraft}
            onKeyDown={handleKeyDown}
          />
          <div className="flex justify-end gap-2">
            {conversation.working && (
              <button type="button" className={SMALL} onClick={handleInterrupt}>
                Interrompre
              </button>
            )}
            <button type="button" className={PRIMARY} disabled={!draft.trim()} onClick={handleSend}>
              Envoyer
            </button>
          </div>
        </>
      ) : (
        <button type="button" className={`${PRIMARY} self-start`} disabled={!resumable} data-tip="Relance Claude sur la même conversation, sans terminal" onClick={onResume}>
          Reprendre la conversation
        </button>
      )}
    </div>
  )
}
