import { syncVisibleText } from '../sync/syncVisibleText'
import { SYNC_LABEL } from './syncDialogStyles'

interface SyncPreviewNamesProps {
  title: string
  names: string[]
  chip: string
}

export function SyncPreviewNames({ title, names, chip }: SyncPreviewNamesProps) {
  if (names.length === 0) {
    return null
  }
  return (
    <div className="flex flex-col gap-1.5">
      <h4 className={SYNC_LABEL}>{`${title} (${names.length})`}</h4>
      <ul className="flex flex-wrap gap-1.5">
        {names.map((name, index) => (
          <li key={`${index}-${name}`} className={chip}>
            {syncVisibleText(name)}
          </li>
        ))}
      </ul>
    </div>
  )
}
