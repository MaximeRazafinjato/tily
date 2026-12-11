import { existsSync, mkdirSync, readFileSync, realpathSync, rmSync, writeFileSync } from 'node:fs'
import { assert, sleep } from './helpers.mjs'
import { mcpClient } from './mcpcli.mjs'
import { contentScenarios } from './syncContent.mjs'
import { changedLocalFiles, debugExe, driveFiles, filesContaining, filesOf, freePort, keyVariants, localHashes, panesOf, RECOVERY, startInstance, stopInstance, WARNING_ACTIVATION, workspaceNamed } from './syncDriver.mjs'
import { mergeScenarios } from './syncMerge.mjs'
import { safetyScenarios } from './syncSafety.mjs'

const TEMP = realpathSync.native(process.env.TEMP)
const DRIVE_NAME = /^[0-9a-f]{32}\.[0-9a-f]{32}$/
const BLOB_OVERHEAD = 138

const freshDir = (name) => {
  let dir = `${TEMP}\\${name}`
  try { rmSync(dir, { recursive: true, force: true }) } catch { dir = `${dir}-${Date.now().toString(36)}` }
  mkdirSync(dir, { recursive: true })
  return dir
}

const prepareData = (name, projects) => {
  const dir = freshDir(name)
  writeFileSync(`${dir}\\projects.json`, JSON.stringify({ root: projects, worktrees: { folder: '', defaultBase: 'develop' }, additionalRoots: [] }, null, 2))
  writeFileSync(`${dir}\\persistence.json`, JSON.stringify({ textIntervalSeconds: 5, linesPerPane: 3000, maxTextMebibytes: 256 }, null, 2))
  return dir
}

const removeWithRetry = async (dir) => {
  for (let attempt = 0; attempt < 10; attempt++) {
    try { rmSync(dir, { recursive: true, force: true }); return true } catch { await sleep(1000) }
  }
  return !existsSync(dir)
}

const isBucket = (size) => size >= 4096 && (size & (size - 1)) === 0

const activation = (ctx) => ctx.test('Y-01', async () => {
  const { a } = ctx
  await a.openSync()
  await a.c.click('#sync-device-name')
  await a.c.eval(`document.querySelector('#sync-device-name').select(), true`)
  await a.c.insert('PC-A')
  await a.clickButton('Activer la synchronisation')
  const warning = await a.dialog(WARNING_ACTIVATION)
  assert(/dossier caché/.test(warning) && /nombre de PC appairés/.test(warning), 'avertissement d’activation incomplet : ' + warning.slice(0, 200))
  await a.answer(WARNING_ACTIVATION, 'Activer', 300)
  const { key } = await a.waitMessage('sync.recoveryKey', () => true, 60000)
  ctx.recoveryKey = key
  const shown = await a.dialog(RECOVERY)
  assert(shown.includes(key.split('-')[0]) && shown.includes(key.split('-').at(-1)), 'clé absente du dialogue')
  const copied = await a.count('sync.warning')
  await a.clickButton('Copier', `[role=alertdialog][aria-label="${RECOVERY}"]`)
  await sleep(1500)
  const sent = await a.sent()
  assert(sent.includes('sync.copyRecoveryKey'), '« Copier » n’a pas demandé la copie à l’hôte')
  assert((await a.clipboardCalls()) === 0, '« Copier » a utilisé navigator.clipboard')
  assert((await a.count('sync.warning')) === copied, 'copie signalée en échec : ' + JSON.stringify((await a.messages('sync.warning')).at(-1)))
  await a.closeRecoveryKey()
  assert(!(await a.c.eval(`document.body.innerText.includes(${JSON.stringify(key.split('-')[1])})`)), 'clé encore affichée après Fermer')
  const state = await a.waitState((s) => s.phase === 'ready', 30000, 'phase ready')
  await sleep(1500)
  const leaks = filesContaining(a.dataDir, keyVariants(key))
  assert(leaks.length === 0, 'clé de secours écrite dans ' + leaks.join(', '))
  return `PC « ${state.device.name} » prêt, clé affichée une fois, copiée par l’hôte sans navigator.clipboard, absente de ${filesOf(a.dataDir).length} fichiers du dossier de données`
})

const firstSend = (ctx) => ctx.test('Y-02', async () => {
  const { a } = ctx
  ctx.alpha = `Alpha-${ctx.rid}`
  await a.palette('Renommer le workspace', ctx.alpha)
  await a.waitSession((session) => !!workspaceNamed(session, ctx.alpha))
  await a.send()
  const files = driveFiles(ctx.drive)
  const badNames = files.filter((name) => !DRIVE_NAME.test(name))
  assert(badNames.length === 0, 'noms non opaques : ' + badNames.join(', '))
  const sizes = files.map((name) => readFileSync(`${ctx.drive}\\${name}`).length)
  const badSizes = sizes.filter((size) => !isBucket(size) && !isBucket(size - BLOB_OVERHEAD))
  assert(badSizes.length === 0, 'tailles hors paliers : ' + badSizes.join(', '))
  const clear = filesContaining(ctx.drive, [ctx.alpha, 'PC-A'])
  assert(clear.length === 0, 'nom en clair dans ' + clear.join(', '))
  return `${files.length} fichiers aux noms opaques, tailles ${[...new Set(sizes)].sort((x, y) => x - y).join(', ')} o, aucun nom de workspace ni de PC en clair`
})

const pairing = (ctx) => ctx.test('Y-03', async () => {
  const { a, b } = ctx
  await b.openSync()
  await b.c.click('#sync-device-name')
  await b.c.eval(`document.querySelector('#sync-device-name').select(), true`)
  await b.c.insert('PC-B')
  await b.clickButton('Activer la synchronisation')
  await b.answer(WARNING_ACTIVATION, 'Activer', 300)
  await b.waitState((s) => s.phase === 'needsPairing', 30000, 'phase needsPairing')
  await a.openSync()
  await a.clickButton('Ajouter un PC')
  const { pairing: { code } } = await a.waitState((s) => !!s.pairing?.code, 30000, 'code d’appairage')
  await b.openSync()
  await b.c.click('#sync-pairing-code')
  await b.c.insert(code)
  await b.c.key('Enter', { code: 'Enter', vk: 13 })
  const { pairing: { fingerprint } } = await b.waitState((s) => s.phase === 'pairing' && !!s.pairing?.fingerprint, 30000, 'empreinte de B')
  const request = await a.dialog('Un PC demande à rejoindre la synchronisation', 30000)
  assert(request.includes(fingerprint), 'empreinte de B absente de la demande : ' + request)
  ctx.bShownName = request.match(/Nom\n(.+)\n/)?.[1]
  await a.answer('Un PC demande à rejoindre la synchronisation', 'Ajouter', 900)
  await a.waitState((s) => s.devices.length === 2, 30000, 'deux PC sur A')
  await b.waitState((s) => s.phase === 'ready', 60000, 'B appairé')
  ctx.bLocalHashes = localHashes(b.dataDir)
  const missing = Object.entries(ctx.bLocalHashes).filter(([, hash]) => hash === 'absent').map(([name]) => name)
  assert(missing.length === 0, 'fichiers propres au PC absents de B avant la première application : ' + missing.join(', '))
  const preview = await b.applyPreview()
  assert(preview.includes('PC-A'), 'émetteur absent de l’aperçu')
  const changed = changedLocalFiles(b.dataDir, ctx.bLocalHashes)
  assert(changed.length === 0, 'fichiers propres au PC modifiés par la configuration complète : ' + changed.join(', '))
  const session = await b.waitSession((current) => !!workspaceNamed(current, ctx.alpha))
  ctx.bWorkspace = workspaceNamed(session, ctx.alpha).id
  return `code saisi sur B, demande affichée sur A avec le nom « ${ctx.bShownName} » et l’empreinte ${fingerprint}, aperçu appliqué sur B sans validation, shells.json, editor.json et updates.json de B inchangés`
})

const pairingName = (ctx) => ctx.test('Y-03-nom', async () => {
  assert(ctx.bShownName === 'PC-B', `nom saisi « PC-B » avant l’appairage, nom annoncé à A : « ${ctx.bShownName} »`)
  return 'nom saisi sur B repris dans la demande'
})

const masking = (ctx) => ctx.test('Y-04', async () => {
  const { b } = ctx
  const workspace = workspaceNamed(b.session(), ctx.alpha)
  const pane = panesOf(workspace.tabs[0])[0].id
  const client = mcpClient(debugExe().replace(/Tily\.exe$/, 'tily-mcp.exe'), b.dataDir, pane)
  try {
    await client.init()
    const masked = await client.call('tily_layout')
    assert(!masked.includes(ctx.alpha), 'nom reçu visible par tily_layout : ' + masked.slice(0, 300))
    assert(/Workspace \d+/.test(masked), 'libellé neutre absent : ' + masked.slice(0, 300))
    ctx.beta = `Beta-${ctx.rid}`
    await b.s.escapeAll()
    await b.palette('Renommer le workspace', ctx.beta)
    await b.waitSession((session) => !!workspaceNamed(session, ctx.beta))
    const renamed = await client.call('tily_layout')
    assert(renamed.includes(ctx.beta), 'nom donné à la main absent : ' + renamed.slice(0, 300))
    assert(!b.syncJson().quarantine.workspaces.includes(workspace.id), 'workspace renommé encore en quarantaine')
    return `tily_layout masque « ${ctx.alpha} » en « ${masked.match(/Workspace \d+/)[0]} », puis montre « ${ctx.beta} » après renommage à la main`
  } finally { client.close() }
})

export async function syncSection({ test, out, port }) {
  const rid = Date.now().toString(36).slice(-5)
  const projects = freshDir('tily-sync-projects')
  mkdirSync(`${projects}\\demo`, { recursive: true })
  const drive = freshDir('tily-fake-drive')
  const ctx = { test, out, rid, drive, projects, temp: TEMP }
  const dirs = { a: prepareData('tily-sync-a', projects), b: prepareData('tily-sync-b', projects) }
  const ports = { a: freePort(port) }
  ports.b = freePort(ports.a + 1)
  ctx.launch = async (name) => {
    ctx[name] = await startInstance({ name: name.toUpperCase(), port: ports[name], dataDir: dirs[name], drive })
    return ctx[name]
  }
  ctx.stop = async (name) => { await stopInstance(ctx[name]); ctx[name] = null; await sleep(2000) }
  try {
    await ctx.launch('a')
    await ctx.launch('b')
    for (const scenario of [activation, firstSend, pairing, pairingName, masking, contentScenarios, mergeScenarios, safetyScenarios]) {
      await scenario(ctx)
    }
  } finally {
    await stopInstance(ctx.a)
    await stopInstance(ctx.b)
    await sleep(3000)
    const left = []
    for (const dir of [dirs.a, dirs.b, drive, projects]) if (!(await removeWithRetry(dir))) left.push(dir)
    await test('Y-NET', async () => {
      assert(left.length === 0, 'dossiers non supprimés : ' + left.join(', '))
      return 'instances fermées, dossiers de données, faux Drive et projets supprimés'
    })
  }
}
