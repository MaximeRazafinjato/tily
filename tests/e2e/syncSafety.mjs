import { createHash, randomBytes } from 'node:crypto'
import { createServer } from 'node:http'
import { existsSync, readFileSync, writeFileSync } from 'node:fs'
import { open, targets, tool } from './lib.mjs'
import { assert, createSession, sleep } from './helpers.mjs'
import { allPanesOf, connectWindow, driveFiles, panesOf, typeName } from './syncDriver.mjs'

const ADDRESSES_LABEL = 'Adresses des panes navigateur'
const RECEIVED_URL = 'https://example.com/docs'
const DOWNLOAD = 'Télécharger ce fichier ?'

const registries = (drive) => driveFiles(drive).filter((name) => {
  try { return Array.isArray(JSON.parse(readFileSync(`${drive}\\${name}`, 'utf8')).entries) } catch { return false }
})

const pageTarget = async (port, fragment) => (await targets(port)).find((t) => t.type === 'page' && t.url.includes(fragment))

const browserAddresses = (ctx) => ctx.test('Y-10', async () => {
  const { a, b } = ctx
  await tool(a.dataDir, 'browserOpen', a.s.caller, { url: RECEIVED_URL, placement: 'tab' }, 60000)
  await a.waitSession((session) => allPanesOf(session).some((pane) => pane.kind === 'browser' && (pane.url ?? '').startsWith('https://example.com')), 20000)
  await a.setCategory(ADDRESSES_LABEL, true)
  await a.send()
  await b.setCategory(ADDRESSES_LABEL, true)
  await b.receive()
  await b.applyPreview()
  const pane = allPanesOf(b.session()).find((candidate) => candidate.kind === 'browser')
  assert(pane, 'aucun pane navigateur reçu sur B')
  const sync = b.syncJson()
  assert(sync.pendingUrls[pane.id] === RECEIVED_URL, 'adresse en attente : ' + JSON.stringify(sync.pendingUrls))
  assert(sync.quarantine.urlPanes.includes(pane.id), 'adresse reçue hors quarantaine')
  await b.s.escapeAll()
  await b.reveal()
  await tool(b.dataDir, 'focus', b.s.caller, { pane: pane.id })
  const button = `[...document.querySelectorAll('[data-pane-id="${pane.id}"] button')].find(e => e.textContent.trim() === 'Ouvrir example.com')`
  await b.c.waitFor(`!!${button}`, 10000)
  assert(!(await pageTarget(b.port, 'example.com')), 'page chargée avant le clic')
  const refusal = await tool(b.dataDir, 'browserSnapshot', b.s.caller, { pane: pane.id }).then((r) => 'accepté : ' + JSON.stringify(r).slice(0, 120), (e) => e.message)
  assert(/non validée/.test(refusal), 'tily_browser_snapshot avant le clic : ' + refusal)
  await b.c.shot(`${ctx.out}\\Y-10-adresse-en-attente.png`)
  await b.c.click({ expr: button })
  await b.c.waitFor(`window.__e2eSent.includes('browser.openPending')`, 5000)
  const end = Date.now() + 20000
  while (Date.now() < end && !(await pageTarget(b.port, 'example.com'))) await sleep(500)
  assert(await pageTarget(b.port, 'example.com'), 'adresse non ouverte après le clic')
  return `« Ouvrir example.com » dans l’en-tête, rien chargé avant le clic, snapshot refusé (« ${refusal} »), page ouverte au clic`
})

const detachedWindow = (ctx) => ctx.test('Y-12', async () => {
  const { b, rid } = ctx
  const sync = b.syncJson()
  const tab = b.session().workspaces.flatMap((workspace) => workspace.tabs).find((candidate) => sync.quarantine.tabs.includes(candidate.id))
  assert(tab, 'aucun onglet reçu en quarantaine sur B')
  const pane = panesOf(tab)[0].id
  await b.s.escapeAll()
  await tool(b.dataDir, 'focus', b.s.caller, { pane })
  await b.palette('Détacher l’onglet dans une nouvelle fenêtre')
  let detached = null
  for (let attempt = 0; attempt < 40 && !detached; attempt++) { await sleep(300); detached = await connectWindow(b.port, pane).catch(() => null) }
  assert(detached, 'fenêtre détachée introuvable')
  try {
    await detached.eval(`chrome.webview.postMessage({ type: 'sync.send' }), true`)
    const refused = await detached.waitFor(`window.__e2eSync.filter(m => m.type === 'error').map(m => m.message).find(m => m.includes('fenêtre principale')) ?? false`, 8000)
    const ds = createSession(detached, b.dataDir)
    await ds.palette('Renommer l’onglet')
    await typeName(detached, `Delta-${rid}`)
    const end = Date.now() + 10000
    while (Date.now() < end && b.syncJson().quarantine.tabs.includes(tab.id)) await sleep(400)
    assert(!b.syncJson().quarantine.tabs.includes(tab.id), 'onglet renommé dans la fenêtre détachée encore en quarantaine')
    await ds.palette('Rattacher l’onglet à la fenêtre principale')
    await sleep(1500)
    return `sync.send refusé dans la fenêtre détachée (« ${refused} »), renommage de l’onglet reçu détaché : quarantaine levée`
  } finally { detached.close() }
})

const removal = (ctx) => ctx.test('Y-08', async () => {
  const { a, b } = ctx
  const before = new Set(driveFiles(ctx.drive))
  const keys = await a.count('sync.recoveryKey')
  await a.openSync()
  await a.clickButton('Retirer')
  await a.confirmLast(6000)
  const { key } = await a.waitMessage('sync.recoveryKey', () => true, 60000).then(async () => (await a.messages('sync.recoveryKey')).at(-1))
  assert((await a.count('sync.recoveryKey')) > keys && key !== ctx.recoveryKey, 'aucune nouvelle clé de secours sur A')
  await a.closeRecoveryKey()
  await a.waitState((s) => s.devices.length === 1, 60000, 'B retiré de la liste de A')
  await b.receive()
  await b.waitState((s) => s.phase === 'removed', 60000, 'phase removed sur B')
  const after = driveFiles(ctx.drive)
  const kept = after.filter((name) => before.has(name))
  assert(kept.length === 0, 'fichiers d’avant le retrait encore présents : ' + kept.join(', '))
  const heads = registries(ctx.drive)
  assert(heads.length === 1, 'registres présents : ' + heads.length)
  return `nouvelle clé de secours affichée sur A, B en phase « removed », ${before.size} anciens fichiers remplacés par ${after.length}, un seul registre`
})

const downloads = (ctx) => ctx.test('Y-11', async () => {
  const { a, rid } = ctx
  const page = `<!doctype html><title>Téléchargements</title><a id="exe" href="/e2e-${rid}.exe" download>exe</a> <a id="zip" href="/e2e-${rid}.zip" download>zip</a>`
  const server = createServer((request, response) => {
    if (request.url === '/dl.html') { response.writeHead(200, { 'content-type': 'text/html; charset=utf-8' }); response.end(page); return }
    response.writeHead(200, { 'content-type': 'application/octet-stream', 'content-disposition': `attachment; filename="${request.url.slice(1)}"` })
    response.end(Buffer.alloc(2048, 7))
  })
  await new Promise((resolve) => server.listen(0, '127.0.0.1', resolve))
  try {
    await a.s.escapeAll()
    await a.reveal()
    await tool(a.dataDir, 'browserOpen', a.s.caller, { url: `http://localhost:${server.address().port}/dl.html`, placement: 'tab' }, 60000)
    let target
    for (let attempt = 0; attempt < 40 && !target; attempt++) { await sleep(300); target = await pageTarget(a.port, '/dl.html') }
    assert(target, 'page de téléchargement introuvable')
    const pc = await open(target.webSocketDebuggerUrl)
    try {
      await pc.click('#exe')
      const blocked = await a.waitMessage('browser.downloadBlocked', (m) => m.name.includes(`e2e-${rid}.exe`), 15000)
      assert(!(await a.c.eval(`!!document.querySelector('[role=alertdialog][aria-label="${DOWNLOAD}"]')`)), 'confirmation demandée pour un .exe')
      await pc.click('#zip')
      const dialog = await a.dialog(DOWNLOAD, 15000)
      assert(dialog.includes(`e2e-${rid}.zip`) && dialog.includes('localhost'), 'dialogue incomplet : ' + dialog)
      await a.clickButton('Annuler', `[role=alertdialog][aria-label="${DOWNLOAD}"]`)
      await a.dialogGone(DOWNLOAD)
      await sleep(1500)
      assert(!existsSync(`${process.env.USERPROFILE}\\Downloads\\e2e-${rid}.zip`), 'téléchargement annulé mais fichier écrit')
      return `.exe bloqué (« ${blocked.name} ») sans confirmation, .zip soumis à confirmation (nom, taille, hôte), annulé sans fichier écrit`
    } finally { pc.close() }
  } finally { server.close() }
})

const registryName = (sequence) => createHash('sha256').update(`tily-sync/registre/v1/${sequence}`, 'utf8').digest('hex').slice(0, 32)

const forgeNextEntry = (drive) => {
  const [name] = registries(drive)
  assert(name, 'registre introuvable sur le faux Drive')
  const registry = JSON.parse(readFileSync(`${drive}\\${name}`, 'utf8'))
  const raw = Buffer.from(registry.entries.at(-1).payload, 'base64')
  const head = JSON.parse(raw.toString('utf8'))
  const forged = { ...head, sequence: head.sequence + 1, previous: createHash('sha256').update(raw).digest('hex'), kind: 'rename', at: new Date().toISOString() }
  const entry = { payload: Buffer.from(JSON.stringify(forged), 'utf8').toString('base64'), signature: randomBytes(64).toString('base64'), proof: null }
  const json = JSON.stringify({ ...registry, entries: [...registry.entries, entry] })
  let bucket = 4096
  while (bucket < json.length) bucket *= 2
  writeFileSync(`${drive}\\${registryName(forged.sequence)}.${randomBytes(16).toString('hex')}`, json.padEnd(bucket, ' '))
  return forged.sequence
}

const forgedRegistry = (ctx) => ctx.test('Y-13', async () => {
  await ctx.stop('a')
  const sequence = forgeNextEntry(ctx.drive)
  const a = await ctx.launch('a')
  const end = Date.now() + 30000
  let state = await a.state()
  while (Date.now() < end && !(state?.error || (state && state.phase !== 'ready'))) {
    await a.post({ type: 'sync.get' })
    await sleep(1500)
    state = await a.state()
  }
  const warnings = await a.warnings()
  assert(state?.error || state?.phase !== 'ready', `registre falsifié non signalé : phase ${state?.phase}, avertissements ${JSON.stringify(warnings)}`)
  return `entrée ${sequence} à signature forgée ajoutée au registre, signalée par la vérification discrète du démarrage : phase « ${state.phase} », erreur « ${state.error ?? 'aucune'} »`
})

export async function safetyScenarios(ctx) {
  for (const scenario of [browserAddresses, detachedWindow, removal, downloads, forgedRegistry]) await scenario(ctx)
}
