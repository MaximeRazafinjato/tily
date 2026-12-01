import { spawn } from 'node:child_process'

export function mcpClient(exe, dataDir, pane) {
  const child = spawn(exe, [], { env: { ...process.env, TILY_DATA_DIR: dataDir, TILY_PANE_ID: pane }, stdio: ['pipe', 'pipe', 'pipe'] })
  let buffer = ''
  let stderr = ''
  const waiting = new Map()
  child.stderr.on('data', (d) => { stderr += d.toString('utf8') })
  child.stdout.on('data', (d) => {
    buffer += d.toString('utf8')
    let i
    while ((i = buffer.indexOf('\n')) >= 0) {
      const line = buffer.slice(0, i)
      buffer = buffer.slice(i + 1)
      try { const m = JSON.parse(line); if (m.id && waiting.has(m.id)) { waiting.get(m.id)(m); waiting.delete(m.id) } } catch {}
    }
  })
  let next = 0
  const rpc = (method, params, timeout = 90000) => new Promise((resolve, reject) => {
    const id = ++next
    waiting.set(id, resolve)
    child.stdin.write(JSON.stringify({ jsonrpc: '2.0', id, method, params }) + '\n')
    setTimeout(() => reject(new Error('mcp : délai ' + method)), timeout)
  })
  const client = {
    stderr: () => stderr,
    async init() {
      await rpc('initialize', { protocolVersion: '2025-06-18', capabilities: {}, clientInfo: { name: 'batterie', version: '1' } })
      child.stdin.write(JSON.stringify({ jsonrpc: '2.0', method: 'notifications/initialized' }) + '\n')
    },
    async tools() { return (await rpc('tools/list', {})).result.tools },
    async call(name, args = {}) {
      const r = await rpc('tools/call', { name, arguments: args })
      const text = r.result?.content?.map((c) => c.text ?? `[${c.type}]`).join('\n') ?? ''
      if (r.error || r.result?.isError) throw new Error(`${name} : ${(r.error ? JSON.stringify(r.error) : text).slice(0, 300)}`)
      return text
    },
    close() { child.kill() },
  }
  return client
}
