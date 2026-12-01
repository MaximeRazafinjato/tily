import { memo } from 'react'
import type { ReviewFile } from '../bridge/reviewMessages'
import { selectReviewFile } from '../review/reviewActions'
import { Icon } from './Icon'
import { IconName } from './iconName'

interface ReviewFileListProps {
  files: ReviewFile[]
  selected: string | null
}

const STATUS_CLASSES: Record<string, string> = {
  A: 'text-tily-diff-added-ink',
  D: 'text-tily-diff-removed-ink',
  R: 'text-tily-lane-3',
}

const STATUS_TIPS: Record<string, string> = {
  A: 'Ajouté',
  D: 'Supprimé',
  R: 'Renommé',
  M: 'Modifié',
}

const splitPath = (path: string): { folder: string; name: string } => {
  const index = path.lastIndexOf('/')
  return index < 0 ? { folder: '', name: path } : { folder: path.slice(0, index + 1), name: path.slice(index + 1) }
}

const ReviewFileRow = memo(function ReviewFileRow({ file, selected }: { file: ReviewFile; selected: boolean }) {
  const { folder, name } = splitPath(file.path)
  const handleSelect = () => selectReviewFile(file.path)
  return (
    <div
      role="option"
      aria-selected={selected}
      data-review-file={file.path}
      className={`flex h-[24px] cursor-pointer items-center gap-[6px] px-[10px] text-[12px] ${selected ? 'bg-tily-green-soft text-tily-ink' : 'text-tily-ink-soft hover:bg-tily-green-hover'}`}
      onClick={handleSelect}
    >
      <span className={`w-[10px] shrink-0 font-mono text-[11px] ${STATUS_CLASSES[file.status] ?? 'text-tily-muted'}`} data-tip={STATUS_TIPS[file.status] ?? file.status}>
        {file.status}
      </span>
      <span className={`min-w-0 flex-1 truncate ${file.seen ? 'opacity-60' : ''}`} data-tip={file.oldPath ? `${file.oldPath} → ${file.path}` : file.path}>
        <span className="text-tily-muted">{folder}</span>
        {name}
      </span>
      {file.binary ? (
        <span className="shrink-0 text-[11px] text-tily-muted">binaire</span>
      ) : (
        <span className="shrink-0 font-mono text-[11px]">
          {file.added > 0 && <span className="text-tily-diff-added-ink">+{file.added}</span>}
          {file.removed > 0 && <span className="ml-[4px] text-tily-diff-removed-ink">−{file.removed}</span>}
        </span>
      )}
      <span className="flex w-[14px] shrink-0 justify-center text-tily-green" aria-label={file.seen ? 'Vu' : undefined}>
        {file.seen && <Icon name={IconName.Check} />}
      </span>
    </div>
  )
})

export function ReviewFileList({ files, selected }: ReviewFileListProps) {
  return (
    <div role="listbox" aria-label="Fichiers de la revue" className="min-h-0 flex-1 overflow-auto py-[4px]">
      {files.map((file) => (
        <ReviewFileRow key={file.path} file={file} selected={file.path === selected} />
      ))}
    </div>
  )
}
