import { writeFileSync, mkdirSync } from 'node:fs'
import net from 'node:net'
import { createHash } from 'node:crypto'

export const sleep = (ms) => new Promise((r) => setTimeout(r, ms))

export async function connect(port, pick = (t) => t.type === 'page' && t.url.includes('tily.example/index.html')) {
  const targets = await (await fetch(`http://127.0.0.1:${port}/json`)).json()
  const pages = targets.filter(pick)
  if (!pages.length) throw new Error('aucune cible ' + JSON.stringify(targets.map((t) => t.url)))
  if (pages.length === 1) return open(pages[0].webSocketDebuggerUrl)
  for (const page of pages) {
    const c = await open(page.webSocketDebuggerUrl)
    const detached = await c.eval(`document.body.innerText.includes('Fenêtre détachée')`).catch(() => true)
    if (!detached) return c
    c.close()
  }
  throw new Error('fenêtre principale introuvable parmi ' + pages.length + ' fenêtres')
}

export async function targets(port) {
  return (await (await fetch(`http://127.0.0.1:${port}/json`)).json())
}

export async function open(url) {
  const ws = new WebSocket(url)
  await new Promise((r, j) => { ws.onopen = r; ws.onerror = j })
  let id = 0
  const pending = new Map()
  const listeners = []
  ws.onmessage = (e) => {
    const m = JSON.parse(e.data)
    if (m.id && pending.has(m.id)) { pending.get(m.id)(m); pending.delete(m.id) }
    else if (m.method) listeners.forEach((l) => l(m))
  }
  const closed = { error: { message: 'connexion DevTools fermée' } }
  ws.onclose = () => { pending.forEach((r) => r(closed)); pending.clear() }
  const send = (method, params = {}) => new Promise((r) => {
    if (ws.readyState !== WebSocket.OPEN) return r(closed)
    const i = ++id
    pending.set(i, r)
    ws.send(JSON.stringify({ id: i, method, params }))
  })
  const c = {
    send,
    on: (l) => listeners.push(l),
    close: () => ws.close(),
    async eval(expression) {
      const r = await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true })
      if (r.error) throw new Error('eval: ' + r.error.message)
      if (r.result?.exceptionDetails) throw new Error('eval: ' + (r.result.exceptionDetails.exception?.description ?? r.result.exceptionDetails.text))
      return r.result?.result?.value
    },
    async key(key, { code, vk, mods = 0, text } = {}) {
      const base = { key, code: code ?? key, windowsVirtualKeyCode: vk ?? 0, modifiers: mods }
      await send('Input.dispatchKeyEvent', { type: text ? 'keyDown' : 'rawKeyDown', ...base, ...(text ? { text } : {}) })
      await send('Input.dispatchKeyEvent', { type: 'keyUp', ...base })
    },
    async insert(text) { await send('Input.insertText', { text }) },
    async mouse(type, x, y, button = 'none', clickCount = 0, mods = 0) {
      await send('Input.dispatchMouseEvent', { type, x, y, button, buttons: button === 'left' ? 1 : button === 'right' ? 2 : 0, clickCount, modifiers: mods })
    },
    async center(selector) {
      const v = await c.eval(`(() => { const e = ${typeof selector === 'string' ? `([...document.querySelectorAll(${JSON.stringify(selector)})].find(x => x.getBoundingClientRect().width > 0) ?? document.querySelector(${JSON.stringify(selector)}))` : selector.expr}; if (!e) return null; e.scrollIntoView?.({block:'nearest'}); const b = e.getBoundingClientRect(); return [b.left + b.width / 2, b.top + b.height / 2] })()`)
      if (!v) throw new Error('introuvable : ' + (selector.expr ?? selector))
      return v
    },
    async click(selector, { button = 'left', count = 1, mods = 0 } = {}) {
      const [x, y] = await c.center(selector)
      await c.mouse('mouseMoved', x, y)
      for (let n = 1; n <= count; n++) {
        await c.mouse('mousePressed', x, y, button, n, mods)
        await c.mouse('mouseReleased', x, y, button, n, mods)
      }
    },
    async shot(path) {
      const r = await Promise.race([send('Page.captureScreenshot', { format: 'png' }), sleep(6000).then(() => null)])
      if (!r?.result?.data) return null
      writeFileSync(path, Buffer.from(r.result.data, 'base64'))
      return path
    },
    async waitFor(expression, timeout = 10000, step = 200) {
      const end = Date.now() + timeout
      let last
      while (Date.now() < end) {
        try { last = await c.eval(expression); if (last) return last } catch (e) { last = e.message }
        await sleep(step)
      }
      throw new Error(`délai dépassé : ${expression.slice(0, 160)} (dernier : ${JSON.stringify(last)?.slice(0, 200)})`)
    },
    ctrl: 2, shift: 8, alt: 1,
  }
  return c
}

export function pipeName(dataDir) {
  const normalized = dataDir.replace(/[\\/]+$/, '').toUpperCase()
  return 'tily-mcp-' + createHash('sha256').update(normalized, 'utf8').digest('hex').slice(0, 24)
}

export function tool(dataDir, name, pane, args = {}, timeout = 60000) {
  return new Promise((resolve, reject) => {
    const socket = net.connect(String.fromCharCode(92,92,46,92) + "pipe" + String.fromCharCode(92) + pipeName(dataDir))
    let buffer = ''
    const timer = setTimeout(() => { socket.destroy(); reject(new Error('pipe : délai dépassé ' + name)) }, timeout)
    socket.on('connect', () => socket.write(JSON.stringify({ tool: name, pane, arguments: args }) + '\n'))
    socket.on('data', (d) => {
      buffer += d.toString('utf8')
      const i = buffer.indexOf('\n')
      if (i >= 0) { clearTimeout(timer); socket.end(); const r = JSON.parse(buffer.slice(0, i)); r.error ? reject(new Error(r.error)) : resolve(r.result) }
    })
    socket.on('error', (e) => { clearTimeout(timer); reject(e) })
  })
}

export function recorder(file) {
  const results = []
  return {
    results,
    async run(id, fn) {
      const started = Date.now()
      try {
        const detail = await fn()
        results.push({ id, status: 'OK', detail: detail ?? '', ms: Date.now() - started })
        console.log(`OK  ${id} ${detail ?? ''}`)
      } catch (e) {
        results.push({ id, status: 'KO', detail: e.message, ms: Date.now() - started })
        console.log(`KO  ${id} ${e.message}`)
      }
      writeFileSync(file, JSON.stringify(results, null, 1))
    },
    skip(id, reason) { results.push({ id, status: 'NR', detail: reason }); console.log(`NR  ${id} ${reason}`); writeFileSync(file, JSON.stringify(results, null, 1)) },
  }
}

export const assert = (cond, message) => { if (!cond) throw new Error(message) }
export const ensureDir = (d) => mkdirSync(d, { recursive: true })
