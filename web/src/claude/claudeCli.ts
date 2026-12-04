let mcpConfig: string | null = null

const UNSAFE_IN_DOUBLE_QUOTES = /["“”„$`%]/

export const receiveClaudeMcpConfig = (path: string | null | undefined): void => {
  mcpConfig = path ?? null
}

export const withTilyServer = (command: string): string => (mcpConfig && !UNSAFE_IN_DOUBLE_QUOTES.test(mcpConfig) ? `${command} --mcp-config "${mcpConfig}"` : command)
