import { bridge } from '../bridge/bridge'
import { McpTool } from '../bridge/mcpMessages'
import type { HostMessageOf } from '../bridge/messages'
import { useAgentStore } from '../store/agentStore'
import { terminalRegistry } from '../terminal/terminalRegistry'
import { useBrowserStore } from '../store/browserStore'
import { isBrowserStarted } from '../browser/browserLayer'
import { argumentsOf } from './mcpArguments'
import { browserConsole, browserNetwork, browserScreenshot, navigateBrowserPane, openBrowserPane, reloadBrowserPane, resizeBrowserPane } from './mcpBrowser'
import { browserClick, browserEvaluate, browserPress, browserScroll, browserSnapshot, browserType } from './mcpBrowserInput'
import { closeElement } from './mcpClose'
import { callerOf } from './mcpConsent'
import { listCommands } from './mcpCommands'
import { layoutOf } from './mcpLayout'
import { focusElement, newTab, openWorkspace, renameElement, splitPane } from './mcpOrganize'
import { isTerminalLive, requireSession } from './mcpPanes'
import { readPane } from './mcpReadPane'
import { interruptPane, runCommand } from './mcpRun'
import { waitFor } from './mcpWaitFor'
import { createWorktree, listWorktrees, removeWorktree } from './mcpWorktrees'

type McpRequest = HostMessageOf<'mcp.request'>

const answer = async (request: McpRequest): Promise<unknown> => {
  const caller = callerOf(request)
  switch (request.tool) {
    case McpTool.Layout:
      return layoutOf(
        requireSession(),
        useAgentStore.getState().agents,
        useBrowserStore.getState().states,
        request.pane,
        (paneId) => isTerminalLive(terminalRegistry.get(paneId)) || isBrowserStarted(paneId),
        caller.quarantine,
      )
    case McpTool.ReadPane:
      return readPane(argumentsOf(request.arguments), caller)
    case McpTool.Commands:
      return listCommands(argumentsOf(request.arguments), caller)
    case McpTool.WaitFor:
      return waitFor(argumentsOf(request.arguments), caller)
    case McpTool.OpenWorkspace:
      return openWorkspace(argumentsOf(request.arguments), caller)
    case McpTool.NewTab:
      return newTab(argumentsOf(request.arguments), caller)
    case McpTool.Split:
      return splitPane(argumentsOf(request.arguments), caller)
    case McpTool.Focus:
      return focusElement(argumentsOf(request.arguments), caller)
    case McpTool.Rename:
      return renameElement(argumentsOf(request.arguments), caller)
    case McpTool.Run:
      return runCommand(argumentsOf(request.arguments), caller)
    case McpTool.Interrupt:
      return interruptPane(argumentsOf(request.arguments), caller)
    case McpTool.Close:
      return closeElement(argumentsOf(request.arguments), caller)
    case McpTool.Worktrees:
      return listWorktrees(argumentsOf(request.arguments), caller)
    case McpTool.CreateWorktree:
      return createWorktree(argumentsOf(request.arguments), caller)
    case McpTool.RemoveWorktree:
      return removeWorktree(argumentsOf(request.arguments), caller)
    case McpTool.BrowserOpen:
      return openBrowserPane(argumentsOf(request.arguments), caller)
    case McpTool.BrowserNavigate:
      return navigateBrowserPane(argumentsOf(request.arguments), caller)
    case McpTool.BrowserReload:
      return reloadBrowserPane(argumentsOf(request.arguments), caller)
    case McpTool.BrowserResize:
      return resizeBrowserPane(argumentsOf(request.arguments), caller)
    case McpTool.BrowserConsole:
      return browserConsole(argumentsOf(request.arguments), caller)
    case McpTool.BrowserNetwork:
      return browserNetwork(argumentsOf(request.arguments), caller)
    case McpTool.BrowserScreenshot:
      return browserScreenshot(argumentsOf(request.arguments), caller)
    case McpTool.BrowserSnapshot:
      return browserSnapshot(argumentsOf(request.arguments), caller)
    case McpTool.BrowserClick:
      return browserClick(argumentsOf(request.arguments), caller)
    case McpTool.BrowserType:
      return browserType(argumentsOf(request.arguments), caller)
    case McpTool.BrowserPress:
      return browserPress(argumentsOf(request.arguments), caller)
    case McpTool.BrowserScroll:
      return browserScroll(argumentsOf(request.arguments), caller)
    case McpTool.BrowserEvaluate:
      return browserEvaluate(argumentsOf(request.arguments), caller)
    default:
      throw new Error(`Outil Tily inconnu : ${request.tool}. Mettez Tily à jour.`)
  }
}

export const receiveMcpRequest = async (request: McpRequest): Promise<void> => {
  try {
    bridge.send({ type: 'mcp.response', id: request.id, result: await answer(request) })
  } catch (error) {
    bridge.send({ type: 'mcp.response', id: request.id, error: error instanceof Error ? error.message : String(error) })
  }
}

export const installMcpServer = (): void => bridge.send({ type: 'mcp.install' })

export const removeMcpServer = (): void => bridge.send({ type: 'mcp.remove' })
