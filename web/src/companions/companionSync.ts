import type { FolderProject } from '../bridge/appearanceMessages'
import { wearableOutfit } from '../achievements/achievementActions'
import { AgentState, type PaneAgent } from '../bridge/messages'
import { hexToRgb } from '../ambiance/renderPacing'
import { findPane, panesOf } from '../model/session'
import { useAgentStore } from '../store/agentStore'
import { projectKey, useAppearanceStore } from '../store/appearanceStore'
import { useSessionStore } from '../store/sessionStore'
import { BlobMood, contextScaleOf, createBlob, hashOf, removeBlob, setMood, type Blob, type SiteBadge, type World } from './blobModel'
import { setShiny } from './shinyEffects'
import { BEARD_CONTEXT } from './winter/beardRope'

const MOODS: Record<AgentState, BlobMood> = {
  [AgentState.Working]: BlobMood.Working,
  [AgentState.Waiting]: BlobMood.Waiting,
  [AgentState.Done]: BlobMood.Done,
  [AgentState.Error]: BlobMood.Error,
  [AgentState.Unknown]: BlobMood.Idle,
}

const MCP_TOOL = /^mcp__([^_]+(?:_[^_]+)*)__/

export const toolLabel = (tool: string | undefined): string => (tool ? (MCP_TOOL.exec(tool)?.[1] ?? tool) : '')

const hueOfHex = (hex: string): number => {
  const [red, green, blue] = hexToRgb(hex).map((channel) => channel / 255)
  const max = Math.max(red, green, blue)
  const delta = max - Math.min(red, green, blue)
  if (delta === 0) {
    return 0
  }
  const sector = max === red ? ((green - blue) / delta + 6) % 6 : max === green ? (blue - red) / delta + 2 : (red - green) / delta + 4
  return sector * 60
}

const pathOf = (paneId: string): string | undefined => {
  const { session } = useSessionStore.getState()
  return session ? findPane(session, paneId)?.path : undefined
}

const nameOf = (paneId: string, agents: Record<string, PaneAgent>): string => {
  const tabs = useSessionStore.getState().session?.workspaces.flatMap((workspace) => workspace.tabs) ?? []
  const tab = tabs.find((candidate) => panesOf(candidate.tree).some((pane) => pane.id === paneId))
  if (!tab) {
    return ''
  }
  const agentPanes = panesOf(tab.tree).filter((pane) => agents[pane.id])
  return agentPanes.length > 1 ? `#${agentPanes.findIndex((pane) => pane.id === paneId) + 1} ${tab.name}` : tab.name
}

const folderOf = (paneId: string): FolderProject | undefined => {
  const path = pathOf(paneId)
  return path ? useAppearanceStore.getState().projects[projectKey(path)] : undefined
}

const hueOf = (paneId: string): number => {
  const color = folderOf(paneId)?.color
  return color ? hueOfHex(color) : hashOf(paneId) % 360
}

const dress = (blob: Blob, paneId: string): void => {
  const folder = folderOf(paneId)
  blob.outfit = wearableOutfit(folder?.outfit ?? {})
  blob.project = folder ? (folder.project ?? folder.path) : null
  blob.children.forEach((child) => {
    child.outfit = blob.outfit
    child.project = blob.project
  })
}

const siteOf = (agent: PaneAgent): SiteBadge | null => {
  const workspace = useSessionStore.getState().session?.workspaces.find((candidate) => candidate.tabs.some((tab) => panesOf(tab.tree).some((pane) => pane.id === agent.paneId)))
  const task = workspace?.task
  return task ? { issue: task.issue ?? null, review: agent.state === AgentState.Done && !agent.interrupted } : null
}

const moodOf = (agent: PaneAgent): BlobMood => (agent.state === AgentState.Done && agent.interrupted ? BlobMood.Idle : MOODS[agent.state])

const syncChildren = (world: World, blob: Blob, agent: PaneAgent): void => {
  const subagents = agent.subagents ?? []
  const ids = new Set(subagents.map((subagent) => subagent.id))
  blob.children.filter((child) => !ids.has(child.key)).forEach((child) => {
    child.leaving = true
  })
  subagents.forEach((subagent) => {
    const existing = blob.children.find((child) => child.key === subagent.id)
    const child = existing ?? createBlob(world, subagent.id, agent.paneId, (blob.hue + (hashOf(subagent.id) % 50) - 25 + 360) % 360, blob)
    if (!existing) {
      blob.children.push(child)
      world.blobs.push(child)
    }
    child.name = subagent.type
    child.tool = toolLabel(subagent.tool)
    setShiny(world, child, Boolean(subagent.shiny))
  })
}

export const syncCompanions = (world: World): void => {
  const { agents } = useAgentStore.getState()
  world.blobs
    .filter((blob) => !blob.parent && blob.demo === 0 && !agents[blob.paneId])
    .forEach((blob) => {
      blob.leaving = true
      blob.children.forEach((child) => {
        child.leaving = true
      })
    })
  Object.values(agents).forEach((agent) => {
    const existing = world.blobs.find((blob) => !blob.parent && blob.paneId === agent.paneId && !blob.leaving)
    const blob = existing ?? createBlob(world, agent.paneId, agent.paneId, hueOf(agent.paneId), null)
    const mood = moodOf(agent)
    if (!existing) {
      world.blobs.push(blob)
      blob.reported = mood
      blob.mood = mood === BlobMood.Done ? BlobMood.Idle : mood
    }
    blob.hue = hueOf(agent.paneId)
    dress(blob, agent.paneId)
    blob.site = siteOf(agent)
    blob.name = nameOf(agent.paneId, agents)
    blob.tool = toolLabel(agent.tool)
    blob.contextScale = contextScaleOf(world.winter && agent.contextTokens !== undefined ? Math.min(agent.contextTokens, BEARD_CONTEXT) : agent.contextTokens)
    blob.context = agent.contextTokens
    setShiny(world, blob, Boolean(agent.shiny))
    if (blob.reported !== mood) {
      blob.reported = mood
      setMood(world, blob, mood)
    }
    syncChildren(world, blob, agent)
  })
}

export const clearCompanions = (world: World): void => {
  world.blobs.filter((blob) => !blob.parent).forEach((blob) => removeBlob(world, blob))
  world.particles = []
  world.ball = null
}
