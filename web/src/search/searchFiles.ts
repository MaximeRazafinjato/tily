import type { SearchFile } from '../bridge/searchMessages'

export const searchFileKey = (file: SearchFile): string => (file.worktree ? `${file.worktree}:${file.relative}` : file.relative)

export const searchFileLabel = (file: SearchFile): string => (file.worktree ? `[${file.worktree}] ${file.relative}` : file.relative)
