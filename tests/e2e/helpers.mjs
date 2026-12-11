import { connect, tool, sleep, assert } from './lib.mjs'
import { spawn, execSync } from 'node:child_process'
import { existsSync, readFileSync, mkdirSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import { dirname } from 'node:path'

export const T = process.env.TILY_E2E_DIR ?? process.env.TEMP + '\\tily-e2e'
mkdirSync(T, { recursive: true })
export const HERE = fileURLToPath(new URL('.', import.meta.url)).replace(/[\\/]+$/, '')
export const FX = T + '\\fx'

export async function launch(build, port, dataDir) {
  return launchExe(`${T}\\${build}\\Tily.exe`, port, dataDir)
}

export async function launchExe(exe, port, dataDir, extraEnv = {}) {
  const env = { ...process.env, ...extraEnv, TILY_DATA_DIR: dataDir, WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS: `--remote-debugging-port=${port}` }
  const child = spawn(exe, [], { env, detached: true, stdio: 'ignore', cwd: dirname(exe) })
  child.unref()
  const started = Date.now()
  while (Date.now() - started < 120000) {
    try {
      const c = await connect(port)
      await c.waitFor(`document.querySelectorAll('[data-pane-id]').length > 0 && !!document.querySelector('[aria-label="Paramètres"]')`, 30000)
      return { c, pid: child.pid, startMs: Date.now() - started }
    } catch { await sleep(200) }
  }
  throw new Error('lancement impossible')
}

export function processAlive(pid) {
  try { return execSync(`tasklist /FI "PID eq ${pid}" /NH`, { encoding: 'utf8' }).includes(String(pid)) } catch { return false }
}

export function countImage(name) {
  const out = execSync(`tasklist /FI "IMAGENAME eq ${name}" /NH /FO CSV`, { encoding: 'utf8' })
  return out.split(/\r?\n/).filter((l) => l.toLowerCase().startsWith(`"${name.toLowerCase()}"`)).length
}

export function escapeRegex(text) {
  return text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')
}

export function createSession(c, dataDir) {
  const s = {
    c, dataDir,
    caller: null,
    async layout() { return tool(dataDir, 'layout', s.caller ?? (await s.firstPane())) },
    async firstPane() { return c.eval(`document.querySelector('[data-pane-id]')?.dataset.paneId`) },
    async panes() {
      const l = await s.layout()
      return l.workspaces.flatMap((w) => w.tabs.flatMap((t) => t.panes.map((p) => ({ ...p, tab: t.id, tabName: t.name, tabActive: t.active, workspace: w.id, workspaceName: w.name, workspaceActive: w.active }))))
    },
    async activePane() { return (await s.panes()).find((p) => p.active && p.tabActive && p.workspaceActive) },
    async input(pane, data) { await c.eval(`chrome.webview.postMessage({type:'terminal.input',pane:${JSON.stringify(pane)},data:${JSON.stringify(data)}}), true`) },
    async run(pane, command) { await s.input(pane, command + '\r') },
    async read(pane, lines = 200) {
      const r = await tool(dataDir, 'readPane', s.caller ?? pane, { pane, lines })
      return typeof r === 'string' ? r : r.text ?? (Array.isArray(r.lines) ? r.lines.join('\n') : JSON.stringify(r))
    },
    async waitText(pane, pattern, timeout = 15000) {
      const re = pattern instanceof RegExp ? pattern : new RegExp(escapeRegex(pattern))
      const end = Date.now() + timeout
      let text = ''
      while (Date.now() < end) {
        try { text = await s.read(pane, 300); if (re.test(text)) return text } catch (e) { text = e.message }
        await sleep(300)
      }
      throw new Error(`texte absent ${re} ; fin du pane : ${text.slice(-300)}`)
    },
    async palette(text, { enter = true } = {}) {
      await s.escapeAll()
      await c.key('p', { code: 'KeyP', vk: 80, mods: c.ctrl })
      try {
        await c.waitFor(`document.activeElement?.placeholder?.startsWith('Commande, workspace')`, 2500)
      } catch {
        await s.focusVisible()
        await c.key('p', { code: 'KeyP', vk: 80, mods: c.ctrl })
        await c.waitFor(`document.activeElement?.placeholder?.startsWith('Commande, workspace')`, 4000)
      }
      await c.insert(text)
      await sleep(350)
      if (!enter) return
      const items = await c.eval(`[...document.querySelectorAll('[role=option]')].map(o => o.textContent.trim())`)
      const norm = (t) => t.replace(/…/g, '').trim()
      const wanted = norm(text)
      let index = items.findIndex((t) => norm(t) === wanted || (norm(t).startsWith(wanted) && /^(Ctrl|Alt|Maj|F\d|Leader)/.test(norm(t).slice(wanted.length))))
      if (index < 0) index = items.findIndex((t) => norm(t).startsWith(wanted))
      if (index < 0) {
        await c.key('Escape', { code: 'Escape', vk: 27 })
        throw new Error(`commande absente de la palette : « ${text} » (proposées : ${items.slice(0, 4).join(' | ')})`)
      }
      for (let i = 0; i < index; i++) await c.key('ArrowDown', { code: 'ArrowDown', vk: 40 })
      await c.key('Enter', { code: 'Enter', vk: 13 })
      await sleep(500)
    },
    async paletteItems(text) {
      await s.palette(text, { enter: false })
      const items = await c.eval(`[...document.querySelectorAll('[role=option]')].map(o => o.textContent.trim())`)
      await c.key('Escape', { code: 'Escape', vk: 27 })
      await sleep(200)
      return items
    },
    async escapeAll() {
      for (let i = 0; i < 4; i++) {
        const open = await c.eval(`!!document.querySelector('[role=dialog],[role=menu],input[placeholder^="Commande, workspace"]')`)
        if (!open) return
        await c.key('Escape', { code: 'Escape', vk: 27 })
        await sleep(250)
      }
    },
    async leader(...keys) {
      await c.key(' ', { code: 'Space', vk: 32, mods: c.ctrl })
      await sleep(150)
      for (const k of keys) await keyChar(c, k)
      await sleep(500)
    },
    async status() { return c.eval(`document.querySelector('[data-status-log-toggle]')?.textContent ?? ''`) },
    async logText() { const f = dataDir + '\\status-log.json'; return existsSync(f) ? readFileSync(f, 'utf8') : '' },
    async waitLog(pattern, timeout = 15000) {
      const re = pattern instanceof RegExp ? pattern : new RegExp(escapeRegex(pattern))
      const end = Date.now() + timeout
      while (Date.now() < end) {
        const st = await s.status()
        if (re.test(st)) return st
        await sleep(250)
      }
      throw new Error(`message absent ${re} ; barre : ${await s.status()}`)
    },
    async focusVisible() {
      const pane = await c.eval(`[...document.querySelectorAll('[data-pane-id]')].find(e => e.getBoundingClientRect().width > 0 && e.querySelector('.xterm-screen'))?.dataset.paneId`)
      if (pane) await s.focusPane(pane)
    },
    async focusPane(pane) { await c.click(`[data-pane-id="${pane}"] .xterm-screen`).catch(() => c.click(`[data-pane-id="${pane}"]`)); await sleep(300) },
    async body() { return c.eval(`document.body.innerText`) },
    find(text, scope = 'button,[role=menuitem],[role=option],[role=tab],[role=treeitem],a,label') {
      return { expr: `[...document.querySelectorAll(${JSON.stringify(scope)})].find(e => e.getBoundingClientRect().width > 0 && (e.getAttribute('aria-label') ?? '') === ${JSON.stringify(text)} || e.getBoundingClientRect().width > 0 && e.textContent.trim() === ${JSON.stringify(text)})` }
    },
    async clickText(text, scope, options) { await c.click(s.find(text, scope), options); await sleep(350) },
    async exists(text, scope) { return c.eval(`!!${s.find(text, scope).expr}`) },
    async has(text) { return c.eval(`document.body.innerText.includes(${JSON.stringify(text)})`) },
    async labels() { return c.eval(`[...document.querySelectorAll('button,[role=menuitem]')].map(b => b.getAttribute('aria-label') || b.textContent.trim()).filter(Boolean)`) },
    async waitPanes(predicate, timeout = 10000) {
      const end = Date.now() + timeout
      let last
      while (Date.now() < end) { last = await s.panes(); if (predicate(last)) return last; await sleep(300) }
      throw new Error('disposition attendue absente : ' + JSON.stringify(last?.map((p) => [p.workspaceName, p.tabName, p.kind ?? p.shell, p.path])))
    },
  }
  return s
}

export async function keyChar(c, k, mods = 0) {
  if (k.length === 1) {
    const upper = k.toUpperCase()
    const code = /[a-z]/i.test(k) ? `Key${upper}` : /[0-9]/.test(k) ? `Digit${k}` : k === '=' ? 'Equal' : k === '!' ? 'Slash' : 'Unidentified'
    const vk = /[a-z0-9]/i.test(k) ? upper.charCodeAt(0) : k === '=' ? 187 : k === '!' ? 223 : 0
    await c.key(k, { code, vk, text: k, mods })
  } else {
    const map = { Enter: 13, Escape: 27, Tab: 9, ArrowUp: 38, ArrowDown: 40, ArrowLeft: 37, ArrowRight: 39, F2: 113, F5: 116, Delete: 46, Home: 36, End: 35, PageUp: 33, PageDown: 34, Backspace: 8 }
    await c.key(k, { code: k, vk: map[k] ?? 0, mods })
  }
}

export { tool, sleep, assert }
