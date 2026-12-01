import { execSync, spawnSync } from 'node:child_process'
import { cpSync, existsSync, mkdirSync, readFileSync, readdirSync, rmSync, writeFileSync, realpathSync, copyFileSync } from 'node:fs'
import { connect } from './lib.mjs'
import { launch, processAlive, countImage, sleep, T as SHORT_T, HERE } from './helpers.mjs'

const T = realpathSync.native(SHORT_T)
const H = HERE
const backup = `${T}\\claude-backup`
mkdirSync(backup, { recursive: true })
copyFileSync(`${process.env.USERPROFILE}\\.claude.json`, `${backup}\\claude.json`)
copyFileSync(`${process.env.USERPROFILE}\\.claude\\settings.json`, `${backup}\\settings.json`)
const [build, port, crossData, crossSnapshot] = process.argv.slice(2)
const out = `${T}\\results-${build}`
if (existsSync(out)) rmSync(out, { recursive: true, force: true })
mkdirSync(out, { recursive: true })
const fxName = `fx-${build}`
const FX = `${T}\\${fxName}`
const started = new Date()
const extra = []
const record = (id, status, detail) => { extra.push({ id, status, detail }); console.log(`${status.padEnd(3)} ${id} ${detail}`) }

const battery = (dataDir, sections, env = {}) => {
  const result = spawnSync(process.execPath, [`${H}\\battery.mjs`, build, port, dataDir, sections], { env: { ...process.env, FXDIR: fxName, ...env }, stdio: 'inherit', timeout: 3600000 })
  if (result.status !== 0) record(`battery:${sections.slice(0, 20)}`, 'KO', `sortie ${result.status}`)
}

const prepare = (name) => {
  const data = `${T}\\${name}`
  if (existsSync(data)) rmSync(data, { recursive: true, force: true })
  mkdirSync(data, { recursive: true })
  writeFileSync(`${data}\\editor.json`, JSON.stringify({ command: `${FX}\\editor.cmd` }, null, 2))
  writeFileSync(`${data}\\projects.json`, JSON.stringify({ root: `${FX}\\projects`, worktrees: { folder: '', defaultBase: 'develop' }, additionalRoots: [] }, null, 2))
  return data
}

const start = async (data) => {
  const { c, pid, startMs } = await launch(build, port, data)
  writeFileSync(`${T}\\pid-${build}`, String(pid))
  c.close()
  return { pid, startMs }
}

const waitExit = async (pid, timeout = 20000) => {
  const end = Date.now() + timeout
  while (Date.now() < end) { if (!processAlive(pid)) return true; await sleep(300) }
  return false
}

const closeQuick = async (pid) => {
  try { const c = await connect(port); await c.eval(`chrome.webview.postMessage({type:'window.close'}), true`); c.close() } catch {}
  if (!(await waitExit(pid))) execSync(`taskkill /PID ${pid} /T /F`)
}

const closeWithConfirmation = async (pid) => {
  execSync(`taskkill /PID ${pid}`, { stdio: 'ignore' })
  const c = await connect(port).catch(() => null)
  const dialog = c && await c.waitFor(`document.querySelector('[role=alertdialog]')?.innerText ?? false`, 10000).catch(() => null)
  if (dialog) await c.eval(`[...document.querySelector('[role=alertdialog]').querySelectorAll('button')].find(b => /^(Arrêter|Quitter|Fermer)/.test(b.textContent.trim())).click(), true`).catch(() => {})
  c?.close()
  const exited = await waitExit(pid, 30000)
  if (!exited) execSync(`taskkill /PID ${pid} /T /F`, { stdio: 'ignore' })
  return { dialog, exited }
}

const memoryOf = (pid) => {
  const line = execSync(`tasklist /FI "PID eq ${pid}" /FO CSV /NH`, { encoding: 'utf8' })
  return line.split('","').at(-1)?.replace(/"|\s/g, '')
}

console.log(`== Batterie ${build} (${started.toISOString()})`)
execSync(`bash "${H.replace(/\\/g, '/')}/fixtures.sh" ${fxName}`, { stdio: 'ignore' })
copyFileSync(`${H}\\editor.cmd`, `${FX}\\editor.cmd`)

const timings = []
for (let i = 1; i <= 3; i++) {
  const fresh = `${T}\\data-${build}-fresh${i}`
  if (existsSync(fresh)) rmSync(fresh, { recursive: true, force: true })
  mkdirSync(fresh, { recursive: true })
  const { pid, startMs } = await start(fresh)
  timings.push(startMs)
  if (i === 1) battery(fresh, 'FRESH')
  if (i === 3) { await sleep(30000); record('S-04', 'OK', `démarrages ${timings.join(' / ')} ms ; mémoire après 30 s : ${memoryOf(pid)}`) }
  await closeQuick(pid)
}

const data = prepare(`data-${build}`)
let { pid } = await start(data)
battery(data, 'T,W,F,K,X,G,R,P,B,A,M,C,U,Z')
battery(data, 'PRE')
const pings = countImage('PING.EXE')
const pythons = countImage('python.exe')
const closing = await closeWithConfirmation(pid)
await sleep(2000)
const survivors = countImage('PING.EXE') + countImage('python.exe')
record('Z-03', closing.dialog && closing.exited && survivors === 0 ? 'OK' : 'KO', `confirmation « ${closing.dialog?.split('\n')[0] ?? 'aucune'} », fermeture ${closing.exited ? 'faite' : 'bloquée'}, processus survivants ${survivors} (avant : ${pings} ping, ${pythons} python)`)

const snapshot = JSON.parse(readFileSync(`${out}\\snapshot.json`, 'utf8'))
rmSync(snapshot.gone, { recursive: true, force: true })
const saved = `${T}\\data-${build}-pre`
if (existsSync(saved)) rmSync(saved, { recursive: true, force: true })
cpSync(data, saved, { recursive: true })
;({ pid } = await start(data))
battery(data, 'RESTORE')
await closeWithConfirmation(pid)

const c1 = `${T}\\data-${build}-c1`
if (existsSync(c1)) rmSync(c1, { recursive: true, force: true })
cpSync(data, c1, { recursive: true })
writeFileSync(`${c1}\\session.json`, '')
writeFileSync(`${c1}\\status-log.json`, '{ illisible')
;({ pid } = await start(c1))
battery(c1, 'CORRUPT1')
await closeQuick(pid)

const c2 = `${T}\\data-${build}-c2`
if (existsSync(c2)) rmSync(c2, { recursive: true, force: true })
cpSync(data, c2, { recursive: true })
writeFileSync(`${c2}\\session.json`, '{ "version": 2, "workspaces": [ tronqué')
writeFileSync(`${c2}\\session.previous.json`, 'pas du json')
;({ pid } = await start(c2))
battery(c2, 'CORRUPT2')
await closeQuick(pid)

if (crossData) {
  const cross = `${T}\\data-${build}-cross`
  if (existsSync(cross)) rmSync(cross, { recursive: true, force: true })
  cpSync(crossData, cross, { recursive: true })
  ;({ pid } = await start(cross))
  battery(cross, 'RESTORE', { SNAPSHOT: crossSnapshot, RESULTNAME: 'CROSS' })
  await closeQuick(pid)
}

const since = started.toISOString()
const events = (() => {
  try {
    const text = execSync(`wevtutil qe Application /q:"*[System[(Provider[@Name='Application Error'] or Provider[@Name='.NET Runtime']) and TimeCreated[@SystemTime>='${since}']]]" /f:text /c:50`, { encoding: 'utf8' })
    return text.split(/Event\[\d+\]/).filter((e) => /Tily\.exe|tily-mcp\.exe/i.test(e)).length
  } catch (e) { return 'illisible : ' + e.message.slice(0, 80) }
})()
record('S-05', events === 0 ? 'OK' : 'KO', `événements de plantage de Tily dans le journal Application : ${events}`)

writeFileSync(`${out}\\results-run.json`, JSON.stringify(extra, null, 1))
const all = readdirSync(out).filter((f) => /^results-.*\.json$/.test(f)).flatMap((f) => JSON.parse(readFileSync(`${out}\\${f}`, 'utf8')).map((r) => ({ ...r, file: f })))
writeFileSync(`${out}\\all.json`, JSON.stringify(all, null, 1))
const count = (status) => all.filter((r) => r.status === status).length
console.log(`== ${build} : ${count('OK')} OK, ${count('KO')} KO, ${count('NR')} non lancés`)
process.exit(0)
