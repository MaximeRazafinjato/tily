import { existsSync, readdirSync, readFileSync, statSync } from 'node:fs'
import { execSync } from 'node:child_process'
import { createHash } from 'node:crypto'
import { open, targets } from './lib.mjs'
import { createSession, launchExe, processAlive, sleep, HERE } from './helpers.mjs'

const RECORDER = `(() => {
  if (window.__e2eSync) return true
  window.__e2eSync = []
  window.__e2eSent = []
  window.__e2eClipboard = 0
  chrome.webview.addEventListener('message', (event) => { const m = event.data; if (m && /^(sync|browser)\\.|^error$/.test(m.type)) window.__e2eSync.push(m) })
  const post = chrome.webview.postMessage.bind(chrome.webview)
  chrome.webview.postMessage = (m) => { window.__e2eSent.push(m?.type); return post(m) }
  for (const name of ['readText', 'read', 'writeText', 'write']) {
    const original = navigator.clipboard?.[name]?.bind(navigator.clipboard)
    if (original) navigator.clipboard[name] = (...args) => { window.__e2eClipboard++; return original(...args) }
  }
  return true
})()`

export const SETTINGS = '[role=dialog][aria-label="Paramètres"]'
export const PREVIEW = 'Appliquer la configuration reçue ?'
export const REINSTATE = 'Remettre la configuration du Drive ?'
export const MERGE_MODE = 'Ajouter les workspaces reçus'
export const REPLACE_MODE = 'Remplacer mes workspaces'
export const RECOVERY = 'Votre clé de secours'
export const WARNING_ACTIVATION = 'Activer la synchronisation ?'
export const dialogSelector = (label) => `[role=alertdialog][aria-label=${JSON.stringify(label)}]`

export function debugExe() {
  if (process.env.TILY_E2E_EXE) return process.env.TILY_E2E_EXE
  const bin = `${HERE}\\..\\..\\src\\Tily.Host\\bin\\Debug`
  const tfm = existsSync(bin) ? readdirSync(bin).find((name) => existsSync(`${bin}\\${name}\\win-x64\\Tily.exe`)) : null
  if (!tfm) throw new Error('build Debug introuvable : lancer dotnet build Tily.slnx')
  return `${bin}\\${tfm}\\win-x64\\Tily.exe`
}

export function filesOf(dir) {
  if (!existsSync(dir)) return []
  return readdirSync(dir, { recursive: true }).map((name) => `${dir}\\${name}`).filter((path) => { try { return statSync(path).isFile() } catch { return false } })
}

export const hashOf = (path) => (existsSync(path) ? createHash('sha256').update(readFileSync(path)).digest('hex') : 'absent')

export const LOCAL_ONLY_FILES = ['shells.json', 'editor.json', 'updates.json']

export const localHashes = (dataDir) => Object.fromEntries(LOCAL_ONLY_FILES.map((name) => [name, hashOf(`${dataDir}\\${name}`)]))

export const changedLocalFiles = (dataDir, before) => LOCAL_ONLY_FILES.filter((name) => hashOf(`${dataDir}\\${name}`) !== before[name])

const SHELLS = ['powershell.exe', 'pwsh.exe', 'cmd.exe']

export function shellChildren(pid) {
  const names = execSync(`powershell.exe -NoProfile -NonInteractive -Command "Get-CimInstance Win32_Process -Filter 'ParentProcessId=${Number(pid)}' | ForEach-Object Name"`, { encoding: 'utf8' })
  return names.split(/\r?\n/).map((name) => name.trim().toLowerCase()).filter((name) => SHELLS.includes(name))
}

export function freePort(start) {
  const used = execSync('netstat -ano', { encoding: 'utf8' })
  let port = start
  while (new RegExp(`:${port}\\s`).test(used)) port++
  return port
}

const WINDOW_API = `Add-Type -Namespace TilyE2e -Name Window -MemberDefinition '[DllImport("user32.dll")] public static extern bool IsIconic(System.IntPtr window); [DllImport("user32.dll")] public static extern bool ShowWindow(System.IntPtr window, int command); [DllImport("user32.dll")] public static extern bool SetWindowPos(System.IntPtr window, System.IntPtr after, int x, int y, int width, int height, uint flags);'`
const SHOW_WITHOUT_ACTIVATION = 4
const TOPMOST = -1
const NOT_TOPMOST = -2
const KEEP_GEOMETRY_WITHOUT_ACTIVATION = 0x13

export function showWindow(pid) {
  const script = `${WINDOW_API}
$window = (Get-Process -Id ${Number(pid)}).MainWindowHandle
if ([TilyE2e.Window]::IsIconic($window)) { [void][TilyE2e.Window]::ShowWindow($window, ${SHOW_WITHOUT_ACTIVATION}) }
foreach ($after in ${TOPMOST}, ${NOT_TOPMOST}) { [void][TilyE2e.Window]::SetWindowPos($window, [System.IntPtr]$after, 0, 0, 0, 0, ${KEEP_GEOMETRY_WITHOUT_ACTIVATION}) }`
  execSync(`powershell.exe -NoProfile -NonInteractive -EncodedCommand ${Buffer.from(script, 'utf16le').toString('base64')}`, { stdio: 'ignore' })
}

const containsText = (buffer, text) => buffer.includes(Buffer.from(text, 'utf8')) || buffer.includes(Buffer.from(text, 'utf16le'))

export const keyVariants = (key) => [key, key.replace(/-/g, ''), key.replace(/-/g, ' ')]

export function filesContaining(dir, texts) {
  return filesOf(dir).filter((path) => {
    try { const buffer = readFileSync(path); return texts.some((text) => containsText(buffer, text)) } catch { return false }
  })
}

export const workspaceNamed = (session, name) => session.workspaces.find((workspace) => workspace.name === name)

const panesOfNode = (node) => (!node ? [] : node.pane ? [node.pane] : [...panesOfNode(node.a), ...panesOfNode(node.b)])

export const panesOf = (tab) => panesOfNode(tab.tree)

export const allPanesOf = (session) => session.workspaces.flatMap((workspace) => workspace.tabs.flatMap(panesOf))

export const driveFiles = (drive) => (existsSync(drive) ? readdirSync(drive).filter((name) => !name.endsWith('.tmp')) : [])

export async function startInstance({ name, port, dataDir, drive }) {
  const { c, pid } = await launchExe(debugExe(), port, dataDir, { TILY_SYNC_FAKE_DRIVE_DIR: drive })
  return attach({ name, port, dataDir, drive, pid }, c)
}

async function attach(base, c) {
  await c.eval(RECORDER)
  const s = createSession(c, base.dataDir)
  s.caller = await s.firstPane()
  return instanceOf({ ...base, c, s })
}

export async function connectWindow(port, hasPane) {
  for (const target of (await targets(port)).filter((t) => t.type === 'page' && t.url.includes('tily.example/index.html'))) {
    const c = await open(target.webSocketDebuggerUrl)
    if (await c.eval(`!!document.querySelector('[data-pane-id="${hasPane}"]') && document.body.innerText.includes('Fenêtre détachée')`).catch(() => false)) {
      await c.eval(RECORDER)
      return c
    }
    c.close()
  }
  return null
}

export async function typeName(c, name) {
  await c.waitFor(`document.activeElement?.tagName === 'INPUT'`, 4000)
  await c.eval(`document.activeElement.select?.()`)
  await c.insert(name)
  await c.key('Enter', { code: 'Enter', vk: 13 })
  await sleep(600)
}

function instanceOf(base) {
  const { c, s, dataDir } = base
  const i = {
    ...base,
    async messages(type) { return c.eval(`window.__e2eSync.filter(m => m.type === ${JSON.stringify(type)})`) },
    async sent() { return c.eval(`window.__e2eSent.slice()`) },
    async clipboardCalls() { return c.eval(`window.__e2eClipboard`) },
    async reveal() {
      showWindow(i.pid)
      await c.waitFor(`document.visibilityState === 'visible'`, 5000)
    },
    async post(message) { await c.eval(`chrome.webview.postMessage(${JSON.stringify(message)}), true`) },
    async state() { return (await i.messages('sync.state')).at(-1) },
    async waitState(predicate, timeout = 30000, label = 'état attendu') {
      const end = Date.now() + timeout
      let last
      while (Date.now() < end) {
        last = await i.state()
        if (last && !last.busy && predicate(last)) return last
        await sleep(300)
      }
      throw new Error(`${label} absent sur ${i.name} : ${JSON.stringify(last && { phase: last.phase, busy: last.busy, error: last.error, conflicts: last.conflicts })}`)
    },
    async waitMessage(type, predicate = () => true, timeout = 30000) {
      const end = Date.now() + timeout
      while (Date.now() < end) {
        const found = (await i.messages(type)).filter(predicate)
        if (found.length) return found.at(-1)
        await sleep(300)
      }
      throw new Error(`message ${type} absent sur ${i.name}`)
    },
    async count(type) { return (await i.messages(type)).length },
    async openSync() {
      if (!(await c.eval(`!!document.querySelector('${SETTINGS}')`))) {
        await s.escapeAll()
        await c.click('[aria-label="Paramètres"]')
        await c.waitFor(`!!document.querySelector('${SETTINGS}')`, 6000)
      }
      await c.eval(`[...document.querySelectorAll('${SETTINGS} [role=tab]')].find(t => t.textContent.trim() === 'Synchronisation').click(), true`)
      await sleep(600)
    },
    async clickButton(text, scope = SETTINGS, timeout = 15000) {
      const find = `[...document.querySelectorAll(${JSON.stringify(scope + ' button')})].find(b => b.textContent.trim() === ${JSON.stringify(text)} && b.getAttribute('aria-disabled') !== 'true' && !b.disabled)`
      await c.waitFor(`!!${find}`, timeout)
      await c.click({ expr: find })
      await sleep(400)
    },
    async dialog(label, timeout = 15000) {
      await c.waitFor(`!!document.querySelector(${JSON.stringify(dialogSelector(label))})`, timeout)
      return c.eval(`document.querySelector(${JSON.stringify(dialogSelector(label))}).innerText`)
    },
    async answer(label, button, armDelay = 800) {
      await i.dialog(label)
      await sleep(armDelay)
      await i.clickButton(button, dialogSelector(label))
    },
    async dialogGone(label, timeout = 10000) { await c.waitFor(`!document.querySelector(${JSON.stringify(dialogSelector(label))})`, timeout) },
    async confirmLast(timeout = 4000) {
      const found = await c.waitFor(`!!document.querySelector('[role=alertdialog]')`, timeout).catch(() => false)
      if (!found) return false
      await sleep(800)
      await c.eval(`[...document.querySelector('[role=alertdialog]').querySelectorAll('button')].filter(b => !/Annuler|Refuser/.test(b.textContent)).at(-1).click(), true`)
      await sleep(500)
      return true
    },
    async setCategory(label, checked) {
      await i.openSync()
      const changed = await c.eval(`(() => { const input = [...document.querySelectorAll('${SETTINGS} [role=tabpanel] label')].find(l => l.textContent.trim() === ${JSON.stringify(label)})?.querySelector('input[type=checkbox]'); if (!input) throw new Error('case absente : ' + ${JSON.stringify(label)}); if (input.checked === ${checked}) return false; input.click(); return true })()`)
      if (changed) await i.confirmLast(2500)
    },
    async closeRecoveryKey() {
      await i.dialog(RECOVERY)
      await c.eval(`(() => { const box = document.querySelector(${JSON.stringify(dialogSelector(RECOVERY))}).querySelector('input[type=checkbox]'); if (!box.checked) box.click(); return true })()`)
      await i.clickButton('Fermer', dialogSelector(RECOVERY))
      await i.dialogGone(RECOVERY)
    },
    async send() {
      const before = (await i.count('sync.state'))
      await i.openSync()
      await i.clickButton('Envoyer')
      await c.waitFor(`window.__e2eSync.filter(m => m.type === 'sync.state').length > ${before} && window.__e2eSync.filter(m => m.type === 'sync.state').some((m, k, all) => k >= ${before} && m.busy)`, 15000).catch(() => {})
      const state = await i.waitState(() => true, 60000, 'fin de l’envoi')
      if (state.error) throw new Error(`envoi refusé sur ${i.name} : ${state.error}`)
      return state
    },
    async receive() {
      await i.openSync()
      await i.clickButton('Récupérer')
    },
    async warnings(fromApplied = 0, fromWarnings = 0) {
      const applied = (await i.messages('sync.applied')).slice(fromApplied).flatMap((m) => m.warnings ?? [])
      const warnings = (await i.messages('sync.warning')).slice(fromWarnings).map((m) => m.message)
      return [...applied, ...warnings]
    },
    async chooseMode(label, title = PREVIEW) {
      return c.eval(`(() => { const option = [...document.querySelector(${JSON.stringify(dialogSelector(title))}).querySelectorAll('label')].find(l => l.textContent.startsWith(${JSON.stringify(label)}))?.querySelector('input[type=radio]'); if (!option) return false; if (!option.checked) option.click(); return true })()`)
    },
    async applyPreview({ validate = false, mode = REPLACE_MODE, title = PREVIEW } = {}) {
      const applied = await i.count('sync.applied')
      const text = await i.dialog(title, 40000).catch(async () => {
        const state = await i.state()
        throw new Error(`aucun aperçu sur ${i.name} : ${JSON.stringify({ error: state?.error, warnings: (await i.warnings()).slice(-3) })}`)
      })
      if (validate) await c.eval(`(() => { const box = document.querySelector(${JSON.stringify(dialogSelector(title))}).querySelector('input[type=checkbox]'); if (!box.checked) box.click(); return true })()`)
      await i.chooseMode(mode, title)
      await sleep(900)
      await i.clickButton('Appliquer', dialogSelector(title))
      if (await c.waitFor(`[...document.querySelectorAll('[role=alertdialog] button')].some(b => b.textContent.trim() === 'Arrêter et appliquer')`, 2500).catch(() => false)) {
        await i.clickButton('Arrêter et appliquer', '[role=alertdialog]')
      }
      await c.waitFor(`window.__e2eSync.filter(m => m.type === 'sync.applied').length > ${applied}`, 40000)
      await sleep(1500)
      await s.escapeAll()
      s.caller = await s.firstPane()
      return text
    },
    async palette(command, name) {
      await s.palette(command)
      if (name !== undefined) await typeName(c, name)
    },
    syncJson() { const f = `${dataDir}\\sync.json`; return existsSync(f) ? JSON.parse(readFileSync(f, 'utf8')) : null },
    session() { return JSON.parse(readFileSync(`${dataDir}\\session.json`, 'utf8')) },
    async waitSession(predicate, timeout = 15000) {
      const end = Date.now() + timeout
      while (Date.now() < end) { try { const session = i.session(); if (predicate(session)) return session } catch {} await sleep(400) }
      throw new Error(`session.json de ${i.name} ne reflète pas le changement`)
    },
  }
  return i
}

export async function stopInstance(instance) {
  if (!instance) return
  try { await instance.c.eval(`chrome.webview.postMessage({type:'window.close'}), true`) } catch {}
  try { instance.c.close() } catch {}
  const end = Date.now() + 20000
  while (Date.now() < end && processAlive(instance.pid)) await sleep(300)
  if (processAlive(instance.pid)) {
    try { execSync(`taskkill /PID ${instance.pid} /T /F`, { stdio: 'ignore' }) } catch {}
  }
}
