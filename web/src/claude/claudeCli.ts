let mcpConfig: string | null = null

export const receiveClaudeMcpConfig = (path: string | null | undefined): void => {
  mcpConfig = path ?? null
}

export const withTilyServer = (command: string): string => (mcpConfig ? `${command} --mcp-config '${mcpConfig.replaceAll("'", "''")}'` : command)
