import { existsSync, readdirSync, readFileSync, writeFileSync } from 'node:fs'
import { tool } from './lib.mjs'
import { assert, sleep } from './helpers.mjs'
import { driveFiles, hashOf, panesOf, workspaceNamed } from './syncDriver.mjs'

const SESSION_CATEGORY = 3
const TEXT_LABEL = 'Texte des panes'
const RESCUE = 'Démarrage de secours'
const PROMPT = /PS [A-Z]:\\/
const LOCAL_ONLY_FILES = ['shells.json', 'editor.json', 'updates.json']

const waitFile = async (path, predicate, timeout = 30000) => {
  const end = Date.now() + timeout
  while (Date.now() < end) {
    if (existsSync(path) && predicate(readFileSync(path, 'utf8'))) return readFileSync(path, 'utf8')
    await sleep(500)
  }
  throw new Error('fichier non écrit : ' + path)
}

const sessionBlob = (drive) => driveFiles(drive)
  .map((name) => ({ name, buffer: readFileSync(`${drive}\\${name}`) }))
  .filter(({ buffer }) => buffer.length > 74 && buffer.subarray(0, 4).toString('latin1') === 'TSY1' && buffer[5] === SESSION_CATEGORY)
  .sort((x, y) => Number(y.buffer.readBigUInt64BE(6) - x.buffer.readBigUInt64BE(6)))[0]

const hiddenBefore = (text, marker) => {
  const index = text.indexOf(marker)
  const before = text.slice(Math.max(0, index - 24), index)
  return /\x1b\[(?:[0-9;]*;)?8m$/.test(before)
}

const paneText = (ctx) => ctx.test('Y-05', async () => {
  const { a, b, rid } = ctx
  const aPane = panesOf(workspaceNamed(a.session(), ctx.alpha).tabs[0])[0].id
  await a.setCategory(TEXT_LABEL, true)
  await a.s.escapeAll()
  await a.s.focusPane(aPane)
  await a.s.run(aPane, `$e=[char]27; $b=[char]7; Write-Host ("$e]52;c;?$b" + "$e]6973;exec;e2e$b" + "$e[8m" + "cache-" + "${rid}" + "$e[0m " + "texte-" + "${rid}")`)
  await waitFile(`${a.dataDir}\\text\\${aPane}.txt`, (text) => text.includes(`texte-${rid}`), 40000)
  ctx.alpha = `Alpha-texte-${rid}`
  await a.palette('Renommer le workspace', ctx.alpha)
  await a.waitSession((session) => !!workspaceNamed(session, ctx.alpha))
  await a.send()
  await b.setCategory(TEXT_LABEL, true)
  const clipboardBefore = await b.clipboardCalls()
  await b.receive()
  const preview = await b.applyPreview()
  const quarantine = b.syncJson().quarantine
  const pane = quarantine.textPanes.find((id) => existsSync(`${b.dataDir}\\text\\${id}.txt`) && readFileSync(`${b.dataDir}\\text\\${id}.txt`, 'utf8').includes(`cache-${rid}`))
  assert(pane, 'aucun pane reçu avec le texte en quarantaine : ' + JSON.stringify(quarantine.textPanes))
  await tool(b.dataDir, 'focus', b.s.caller, { pane }).catch(() => {})
  await sleep(1500)
  const saved = readFileSync(`${b.dataDir}\\text\\${pane}.txt`, 'utf8')
  assert(!hiddenBefore(saved, `cache-${rid}`), 'le texte reçu garde le masquage SGR 8')
  assert((await b.clipboardCalls()) === clipboardBefore, 'requête presse-papiers pendant la restauration')
  const commands = await tool(b.dataDir, 'commands', b.s.caller, { pane })
  assert(!(commands.commands ?? []).length, 'commandes rejouées depuis le texte restauré : ' + JSON.stringify(commands).slice(0, 200))
  const masked = await b.s.read(pane)
  assert(!masked.includes(`cache-${rid}`) && !masked.includes(`texte-${rid}`), 'texte restauré lisible par read_pane avant validation')
  await b.c.shot(`${ctx.out}\\Y-05-texte-restaure.png`)
  await b.clickButton('Valider le texte', `[data-pane-id="${pane}"]`)
  await b.c.waitFor(`!document.querySelector('[data-pane-id="${pane}"]')?.innerText.includes('Valider le texte')`, 8000)
  const released = await b.s.waitText(pane, `cache-${rid}`, 10000)
  assert(released.includes(`texte-${rid}`), 'texte validé incomplet')
  assert(/Texte|texte/.test(preview), 'aperçu sans le texte reçu')
  return 'OSC 52 et 6973 sans effet, aucun accès au presse-papiers, aucune commande, masquage retiré, read_pane vide avant « Valider le texte » puis complet'
})

const tampered = (ctx) => ctx.test('Y-06', async () => {
  const { a, b, rid } = ctx
  ctx.gamma = `Gamma-${rid}`
  await a.s.escapeAll()
  await a.palette('Renommer le workspace', ctx.gamma)
  await a.waitSession((session) => !!workspaceNamed(session, ctx.gamma))
  await a.send()
  const blob = sessionBlob(ctx.drive)
  assert(blob, 'bloc de session introuvable sur le faux Drive')
  const forged = Buffer.from(blob.buffer)
  forged[78] ^= 0x01
  writeFileSync(`${ctx.drive}\\${blob.name}`, forged)
  const sessionBefore = hashOf(`${b.dataDir}\\session.json`)
  const previews = await b.count('sync.preview')
  const applied = await b.count('sync.applied')
  const warned = await b.count('sync.warning')
  try {
    await b.receive()
    await b.c.waitFor(`window.__e2eSync.filter(m => m.type === 'sync.applied').length > ${applied} || window.__e2eSync.filter(m => m.type === 'sync.warning').length > ${warned} || window.__e2eSync.filter(m => m.type === 'sync.preview').length > ${previews}`, 30000)
    await b.waitState(() => true, 30000, 'fin de la réception')
    await sleep(1500)
    const warning = (await b.warnings(applied, warned)).join(' | ')
    assert(warning, 'aucun avertissement')
    const preview = (await b.messages('sync.preview')).slice(previews)
    assert(!preview.some((m) => m.preview.categories.some((c) => c.category === 'session')), 'session falsifiée proposée à l’application')
    assert(hashOf(`${b.dataDir}\\session.json`) === sessionBefore, 'session.json de B modifié')
    return `bloc de session falsifié refusé : « ${warning} », session.json inchangé`
  } finally {
    writeFileSync(`${ctx.drive}\\${blob.name}`, blob.buffer)
    await b.s.escapeAll()
  }
})

const preferences = (ctx) => ctx.test('Y-07', async () => {
  const { a, b } = ctx
  const before = Object.fromEntries(LOCAL_ONLY_FILES.map((name) => [name, hashOf(`${b.dataDir}\\${name}`)]))
  const fontSize = JSON.parse(readFileSync(`${a.dataDir}\\appearance.json`, 'utf8')).fontSize === 17 ? 16 : 17
  await a.post({ type: 'appearance.fontSize', fontSize })
  await waitFile(`${a.dataDir}\\appearance.json`, (text) => JSON.parse(text).fontSize === fontSize, 10000)
  await a.send()
  await b.receive()
  await b.applyPreview()
  await waitFile(`${b.dataDir}\\appearance.json`, (text) => JSON.parse(text).fontSize === fontSize, 15000)
  const changed = LOCAL_ONLY_FILES.filter((name) => hashOf(`${b.dataDir}\\${name}`) !== before[name])
  assert(changed.length === 0, 'fichiers propres au PC modifiés : ' + changed.join(', '))
  return `taille de police ${fontSize} appliquée sur B ; ${LOCAL_ONLY_FILES.join(', ')} identiques octet pour octet`
})

const rescue = (ctx) => ctx.test('Y-09', async () => {
  const backups = readdirSync(`${ctx.b.dataDir}\\sync\\backups`).filter((name) => /^\d{8}-\d{6}-\d{3}$/.test(name)).sort()
  assert(backups.length > 0, 'aucune sauvegarde sur B')
  const dataDir = ctx.b.dataDir
  await ctx.stop('b')
  const marker = `${dataDir}\\sync\\applying.json`
  writeFileSync(marker, JSON.stringify({ request: 1, backup: backups.at(-1), at: new Date().toISOString(), phase: 'applied', startups: 0 }, null, 2))
  const b = await ctx.launch('b')
  const dialog = await b.dialog(RESCUE, 20000)
  await sleep(3000)
  const sentWhileHeld = await b.sent()
  assert(!sentWhileHeld.includes('terminal.create'), 'terminal.create envoyé pendant le dialogue de secours')
  const panes = await b.s.panes()
  for (const pane of panes.filter((p) => p.kind !== 'browser')) {
    const text = await b.s.read(pane.id).catch((e) => e.message)
    assert(!PROMPT.test(text), `shell déjà lancé dans ${pane.id} : ${text.slice(-120)}`)
  }
  await b.clickButton('Garder la configuration reçue', `[role=alertdialog][aria-label="${RESCUE}"]`)
  await b.c.waitFor(`window.__e2eSent.includes('terminal.create')`, 15000)
  await b.s.waitText(b.s.caller, PROMPT, 20000)
  await sleep(1000)
  assert(!existsSync(marker), 'marqueur de secours conservé après le choix')
  return `dialogue « ${dialog.split('\n')[0]} » affiché, ${panes.length} panes sans terminal.create ni shell avant le choix, shells lancés après « Garder la configuration reçue »`
})

export async function contentScenarios(ctx) {
  for (const scenario of [paneText, tampered, preferences, rescue]) await scenario(ctx)
}
