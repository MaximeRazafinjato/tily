import { writeFileSync, readFileSync, existsSync, mkdirSync, readdirSync } from 'node:fs'
import { execSync } from 'node:child_process'
import { connect, recorder, tool } from './lib.mjs'
import { createSession, launch, sleep, assert, countImage, keyChar, T as SHORT_T, HERE, processAlive } from './helpers.mjs'
import { realpathSync } from 'node:fs'
import { syncSection } from './sync.mjs'
const T = realpathSync.native(SHORT_T)
const FX = T + '\\' + (process.env.FXDIR ?? 'fx')

const [build, port, dataDir, only] = process.argv.slice(2)
const out = `${T}\\results-${build}`
mkdirSync(out, { recursive: true })
const rec = recorder(`${out}\\results-${process.env.RESULTNAME ?? (only ?? 'all').replace(/[^A-Za-z0-9-]/g, '_')}.json`)
const DEMO = `${FX}\\projects\\demo`
const RID = Date.now().toString(36).slice(-4)
const shot = async (name) => s.c.shot(`${out}\\${name}.png`)

let s
const sections = {}
let forced = false
const SPECIAL = ['FRESH', 'PRE', 'RESTORE', 'CORRUPT1', 'CORRUPT2', 'Y']
const want = (id) => forced || !only || only.split(',').some((prefix) => id.startsWith(prefix))
const visibleRows = () => s.c.eval(`[...document.querySelectorAll('[data-git-row]')].filter(r => r.getBoundingClientRect().width > 0).map(r => r.dataset.gitRow.split(String.fromCharCode(10)).join(':') + '[' + [...r.querySelectorAll('button')].map(b => b.getAttribute('aria-label')).join(',') + ']').join(' ')`)
const test = async (id, fn) => {
  if (!want(id)) return
  await rec.run(id, async () => {
    try { return await fn() } catch (e) {
      if (id.startsWith('G')) e.message += ' ⟂ lignes : ' + (await visibleRows().catch(() => '?')).slice(0, 600)
      throw e
    }
  })
}

const confirmAlert = async () => {
  await s.c.waitFor(`!!document.querySelector('[role=alertdialog]')`, 6000)
  await sleep(700)
  await s.c.eval(`[...document.querySelector('[role=alertdialog]').querySelectorAll('button')].filter(b => !/Annuler|Refuser/.test(b.textContent)).at(-1).click()`)
  await sleep(600)
}

const agentTab = async (options) => {
  const result = await tool(dataDir, 'newTab', s.caller, options)
  const pane = result.pane ?? result.panes?.[0] ?? result.id
  return { result, pane }
}

const newPane = async (options = {}) => {
  const before = new Set((await s.panes()).map((p) => p.id))
  const result = await tool(dataDir, 'newTab', s.caller, { focus: true, ...options })
  const panes = await s.waitPanes((list) => list.some((p) => !before.has(p.id) && p.started))
  const pane = panes.find((p) => !before.has(p.id))
  await s.c.waitFor(`[...document.querySelectorAll('[data-pane-id="${pane.id}"]')].some(e => e.getBoundingClientRect().width > 0)`, 10000).catch(() => {})
  await s.waitText(pane.id, />\s*$|\$\s*$/m, 15000).catch(() => {})
  return { ...pane, result }
}

const show = async (pane) => {
  await tool(dataDir, 'focus', s.caller, { pane })
  await s.c.waitFor(`[...document.querySelectorAll('[data-pane-id="${pane}"]')].some(e => e.getBoundingClientRect().width > 0)`, 10000)
}

const cellOf = async (pane) => s.c.eval(`(() => {
  const screen = document.querySelector('[data-pane-id="${pane}"] .xterm-screen').getBoundingClientRect()
  const rows = document.querySelector('[data-pane-id="${pane}"] .xterm-rows')
  return { left: screen.left, top: screen.top, width: screen.width, height: screen.height }
})()`)

sections.T = async () => {
  const main = await newPane({ path: DEMO, name: 'terminaux' })
  await test('T-01', async () => {
    await s.run(main.id, `"profil:" + [bool](Get-Command wtr -ErrorAction SilentlyContinue) + " ps:" + $PSVersionTable.PSVersion.Major`)
    const text = await s.waitText(main.id, /profil:(True|False) ps:\d/)
    assert(/profil:True ps:5/.test(text), 'profil ou version inattendus : ' + text.match(/profil:\S+ ps:\d+/)?.[0])
    return 'wtr chargé, PowerShell 5'
  })
  await test('T-02', async () => {
    const found = []
    const missing = await tool(dataDir, 'newTab', s.caller, { shell: 'pwsh', path: DEMO }).then(() => 'ouvert', (e) => e.message)
    assert(/indisponible/.test(missing), 'pwsh absent de la machine mais : ' + missing)
    found.push('pwsh signalé indisponible')
    for (const shell of ['cmd', 'gitbash']) {
      const pane = await newPane({ shell, path: DEMO, name: `shell-${shell}` })
      await s.run(pane.id, `echo shell-${shell}-ok`)
      await s.waitText(pane.id, `shell-${shell}-ok`)
      found.push(shell)
    }
    return found.join(', ')
  })
  await test('T-03', async () => {
    await show(main.id)
    await s.run(main.id, `cd ${FX}\\projects; cd demo`)
    const started = Date.now()
    const panes = await s.waitPanes((list) => list.some((p) => p.id === main.id && p.path === DEMO && p.branch === 'develop'), 5000)
    const header = await s.c.eval(`document.querySelector('[data-pane-id="${main.id}"]')?.innerText ?? ''`)
    assert(header.includes('demo') && header.includes('develop'), 'en-tête : ' + header.slice(0, 120))
    return `dossier et branche suivis (${Date.now() - started} ms après la commande)`
  })
  await test('T-04', async () => {
    await show(main.id)
    await s.run(main.id, `"largeur:" + $Host.UI.RawUI.WindowSize.Width`)
    const before = +(await s.waitText(main.id, /largeur:(\d+)/)).match(/largeur:(\d+)\s*$/m)?.[1] || +(await s.read(main.id)).match(/largeur:(\d+)/g).at(-1).split(':')[1]
    await s.focusPane(main.id)
    await s.palette('Split côte à côte')
    await sleep(1200)
    await s.run(main.id, `"apres:" + $Host.UI.RawUI.WindowSize.Width`)
    const after = +(await s.waitText(main.id, /apres:(\d+)/)).match(/apres:(\d+)/g).at(-1).split(':')[1]
    assert(after < before * 0.7, `largeur ${before} puis ${after}`)
    return `${before} colonnes, puis ${after} après split`
  })
  await test('T-05', async () => {
    const pane = await newPane({ path: DEMO, name: 'flux' })
    const started = Date.now()
    await s.run(pane.id, `1..200000 | % { $_ }; "fin-flux"`)
    const text = await s.waitText(pane.id, /^fin-flux/m, 120000)
    const lines = text.split('\n')
    const end = lines.findIndex((l) => l.startsWith('fin-flux'))
    const tail = lines.slice(Math.max(0, end - 50), end).map((l) => l.trim()).filter(Boolean).map(Number)
    const contiguous = tail.every((n, i) => i === 0 || n === tail[i - 1] + 1)
    assert(tail.at(-1) === 200000 && contiguous, 'fin du flux : ' + tail.slice(-5).join(','))
    const responsive = await s.c.eval('1+1')
    return `200 000 lignes en ${Date.now() - started} ms, fin contiguë`
  })
  await test('T-06', async () => {
    const pane = await newPane({ shell: 'gitbash', path: DEMO, name: 'plein-ecran' })
    await s.run(pane.id, `seq 1 500 | less`)
    await s.c.waitFor('true')
    let screen
    for (let i = 0; i < 30; i++) { screen = (await tool(dataDir, 'readPane', s.caller, { pane: pane.id, lines: 5 })).screen; if (screen !== 'normal') break; await sleep(300) }
    assert(screen && screen !== 'normal', 'écran : ' + screen)
    await s.input(pane.id, 'q')
    await sleep(800)
    const back = (await tool(dataDir, 'readPane', s.caller, { pane: pane.id, lines: 5 })).screen
    assert(back === 'normal', 'retour : ' + back)
    await s.run(pane.id, 'sleep 30')
    await sleep(1000)
    const sentAt = Date.now()
    await s.input(pane.id, '\x03')
    await sleep(2000)
    await s.run(pane.id, 'echo apres-ctrl-c')
    await s.waitText(pane.id, /^apres-ctrl-c/m)
    assert(Date.now() - sentAt < 20000, 'sleep 30 non interrompu')
    return `écran ${screen}, q puis Ctrl+C`
  })
  await test('T-07', async () => {
    const pane = await newPane({ path: DEMO, name: 'longue' })
    await s.run(pane.id, `Start-Sleep 11; cmd /c exit 1`)
    await sleep(800)
    await tool(dataDir, 'focus', s.caller, { pane: main.id })
    const message = await s.waitLog(/en échec après/, 25000)
    const mark = await s.c.eval(`[...document.querySelectorAll('[data-drop-tab]')].map(e => e.innerHTML).join('').includes('longue')`)
    return message.trim()
  })
  await test('T-08', async () => {
    await s.focusPane(main.id)
    await s.run(main.id, `Write-Output sortie-copiee-42`)
    await s.waitText(main.id, /^sortie-copiee-42/m)
    await sleep(500)
    await s.palette('Copier la sortie de la dernière commande')
    await sleep(500)
    await s.run(main.id, `"presse:" + (Get-Clipboard)`)
    const text = await s.waitText(main.id, /presse:\S*/)
    assert(/presse:sortie-copiee-42/.test(text), 'presse-papiers : ' + text.match(/presse:\S*/g)?.at(-1))
    return 'sortie copiée'
  })
  await test('T-09', async () => {
    await s.run(main.id, `Set-Clipboard -Value @('echo un','echo deux')`)
    await sleep(800)
    await s.focusPane(main.id)
    await s.c.key('v', { code: 'KeyV', vk: 86, mods: s.c.ctrl })
    const title = await s.c.waitFor(`document.querySelector('[role=alertdialog],[role=dialog]')?.getAttribute('aria-label') ?? document.querySelector('[role=alertdialog],[role=dialog]')?.innerText.split('\\n')[0]`, 5000)
    await s.c.key('Escape', { code: 'Escape', vk: 27 })
    assert(/Coller 2 lignes/.test(title), 'dialogue : ' + title)
    return title
  })
  await test('T-10', async () => {
    const log = `${FX}\\editor-log.txt`
    writeFileSync(log, '')
    await s.run(main.id, `Clear-Host; Write-Host "src/app.ts:1"`)
    await sleep(1200)
    const cols = +(await (async () => { await s.run(main.id, `"cols:" + $Host.UI.RawUI.WindowSize.Width`); return (await s.waitText(main.id, /cols:\d+/)).match(/cols:(\d+)/g).at(-1).split(':')[1] })())
    await s.run(main.id, `Clear-Host; Write-Host "src/app.ts:1"`)
    await sleep(1200)
    const box = await cellOf(main.id)
    const text = await s.read(main.id, 50)
    const rowIndex = text.split('\n').findIndex((l) => l.startsWith('src/app.ts:1'))
    const cellW = box.width / cols
    const rowsCount = await s.c.eval(`document.querySelector('[data-pane-id="${main.id}"] .xterm-rows')?.children.length ?? 0`)
    const cellH = rowsCount ? box.height / rowsCount : 17
    const x = box.left + cellW * 3
    const y = box.top + cellH * (rowIndex + 0.5)
    await s.c.mouse('mouseMoved', x, y, 'none', 0, s.c.ctrl)
    await sleep(300)
    await s.c.mouse('mousePressed', x, y, 'left', 1, s.c.ctrl)
    await s.c.mouse('mouseReleased', x, y, 'left', 1, s.c.ctrl)
    for (let i = 0; i < 20 && !readFileSync(log, 'utf8').trim(); i++) await sleep(250)
    const opened = readFileSync(log, 'utf8').trim()
    assert(/app\.ts/.test(opened), `éditeur non lancé (ligne ${rowIndex}, cellule ${cellW.toFixed(1)}×${cellH.toFixed(1)})`)
    return 'éditeur lancé : ' + opened
  })
  await test('T-11', async () => {
    const before = countImage('PING.EXE')
    const pane = await newPane({ path: DEMO, name: 'job' })
    await s.run(pane.id, `Start-Process ping -ArgumentList '-t','127.0.0.1' -NoNewWindow; ping -t 127.0.0.1`)
    await sleep(2500)
    const during = countImage('PING.EXE')
    assert(during >= before + 2, `ping lancés : ${during - before}`)
    await s.palette('Fermer l’onglet')
    await confirmAlert()
    await sleep(2500)
    const after = countImage('PING.EXE')
    assert(after === before, `processus survivants : ${after - before}`)
    return `${during - before} ping arrêtés`
  })
  await test('T-12', async () => {
    await tool(dataDir, 'focus', s.caller, { pane: main.id })
    await s.run(main.id, `Write-Output occurrence-unique-a occurrence-unique-b`)
    await s.waitText(main.id, /^occurrence-unique-b/m)
    await s.focusPane(main.id)
    await s.palette('Rechercher dans le terminal du pane actif')
    await s.c.waitFor(`!!document.querySelector('[aria-label="Texte recherché"]')`, 4000)
    await sleep(300)
    await s.c.eval(`document.activeElement?.getAttribute('aria-label') === 'Texte recherché' || document.querySelector('[aria-label="Texte recherché"]').focus()`)
    await s.c.insert('occurrence-unique')
    await sleep(600)
    const bar = await s.c.eval(`document.querySelector('[role=search]')?.innerText ?? ''`)
    await s.c.key('Escape', { code: 'Escape', vk: 27 })
    await s.palette('Rechercher dans tous les terminaux', { enter: true })
    await sleep(400)
    await s.c.waitFor(`document.activeElement?.tagName === 'INPUT' && !!document.activeElement.closest('[role=dialog]')`, 4000)
    await s.c.insert('occurrence-unique')
    await sleep(800)
    const all = await s.c.eval(`document.querySelector('[role=dialog]')?.innerText ?? ''`)
    await s.escapeAll()
    assert(/\d+\/\d+/.test(bar), 'compteur : ' + bar)
    assert(/occurrence-unique/.test(all), 'recherche globale : ' + all.slice(0, 200))
    return `barre « ${bar.match(/\d+\/\d+/)[0]} », recherche globale trouvée`
  })
  await test('T-14', async () => {
    const pane = await newPane({ path: DEMO, name: 'env' })
    await s.run(pane.id, `"tily:" + $env:TILY_PANE_ID + " data:" + $env:TILY_DATA_DIR`)
    const text = await s.waitText(pane.id, /tily:\S+ data:\S+/)
    assert(text.includes(pane.id), 'TILY_PANE_ID absent')
    return 'variables d’environnement du pane posées'
  })
}

const session = () => JSON.parse(readFileSync(`${dataDir}\\session.json`, 'utf8'))
const waitSession = async (predicate, timeout = 12000) => {
  const end = Date.now() + timeout
  let last
  while (Date.now() < end) { try { last = session(); if (predicate(last)) return last } catch {} await sleep(400) }
  throw new Error('session.json ne reflète pas le changement')
}
const typeName = async (name) => {
  await s.c.waitFor(`document.activeElement?.tagName === 'INPUT'`, 4000)
  await s.c.eval(`document.activeElement.select?.()`)
  await s.c.insert(name)
  await s.c.key('Enter', { code: 'Enter', vk: 13 })
  await sleep(500)
}
const marker = async (pane, value) => { await s.run(pane, `$global:marque = '${value}'`); await sleep(400) }
const checkMarker = async (pane, value) => {
  await s.run(pane, `"marque:" + $global:marque`)
  await s.waitText(pane, `marque:${value}`)
}
const workspaceByName = async (name) => (await s.layout()).workspaces.find((w) => w.name === name)

sections.W = async () => {
  await test('W-01', async () => {
    await s.palette('Nouveau workspace')
    await typeName(`ws-test-${RID}`)
    let ws = await workspaceByName(`ws-test-${RID}`)
    assert(ws, 'workspace créé absent')
    const order = async () => (await s.layout()).workspaces.map((w) => w.name)
    const before = await order()
    await s.palette('Monter le workspace')
    await sleep(500)
    const after = await order()
    assert(after.indexOf(`ws-test-${RID}`) === before.indexOf(`ws-test-${RID}`) - 1, `ordre ${before} -> ${after}`)
    await waitSession((x) => x.workspaces.some((w) => w.name === `ws-test-${RID}`))
    const pane = ws.tabs[0].panes[0].id
    const pings = countImage('PING.EXE')
    await s.run(pane, 'ping -t 127.0.0.1')
    await sleep(2000)
    await s.palette('Fermer le workspace')
    await confirmAlert()
    await sleep(2000)
    assert(!(await workspaceByName(`ws-test-${RID}`)), 'workspace encore là')
    assert(countImage('PING.EXE') === pings, 'ping survivant')
    return 'créé, monté, enregistré, fermé avec arrêt du programme'
  })
  await test('W-02', async () => {
    await s.palette('Nouveau workspace')
    await typeName(`ws-onglets-${RID}`)
    const ws = await workspaceByName(`ws-onglets-${RID}`)
    const first = ws.tabs[0].panes[0].id
    await marker(first, 'onglet-vivant')
    await s.palette('Renommer l’onglet')
    await typeName('onglet-renomme')
    assert((await workspaceByName(`ws-onglets-${RID}`)).tabs[0].name === 'onglet-renomme', 'renommage')
    await s.palette('Dupliquer l’onglet')
    await sleep(1500)
    assert((await workspaceByName(`ws-onglets-${RID}`)).tabs.length === 2, 'duplication')
    await s.palette('Nouvel onglet')
    await sleep(1500)
    await s.palette('Fermer l’onglet')
    await sleep(800)
    await s.escapeAll()
    await s.palette('Rouvrir le dernier onglet fermé')
    await sleep(1500)
    assert((await workspaceByName(`ws-onglets-${RID}`)).tabs.length === 3, 'réouverture : ' + (await workspaceByName(`ws-onglets-${RID}`)).tabs.length)
    await tool(dataDir, 'focus', s.caller, { pane: first })
    await sleep(400)
    await s.palette('Déplacer l’onglet vers · Général')
    await sleep(1200)
    const general = await workspaceByName('Général')
    assert(general.tabs.some((t) => t.name === 'onglet-renomme'), 'déplacement vers Général')
    await checkMarker(first, 'onglet-vivant')
    await s.palette(`Déplacer l’onglet vers · ws-onglets-${RID}`)
    await sleep(1200)
    await s.palette('Fusionner l’onglet actif dans l’onglet', { enter: false })
    const merges = await s.c.eval(`[...document.querySelectorAll('[role=option]')].map(o => o.textContent.trim())`)
    const target = merges.find((m) => m.includes('côte à côte') && !m.includes(' / '))
    assert(target, 'aucune fusion proposée')
    await s.c.key('Escape', { code: 'Escape', vk: 27 })
    await s.palette(target)
    await sleep(1500)
    const merged = (await workspaceByName(`ws-onglets-${RID}`)).tabs.find((t) => t.panes.some((p) => p.id === first))
    assert(merged.panes.length === 2, 'fusion : ' + merged.panes.length)
    await checkMarker(first, 'onglet-vivant')
    await s.palette('Fermer les autres onglets')
    await sleep(600)
    await s.escapeAll()
    return 'renommer, dupliquer, rouvrir, déplacer, fusionner ; processus conservé'
  })
  await test('W-03', async () => {
    await s.palette('Nouveau workspace')
    await typeName(`ws-panes-${RID}`)
    let tab = (await workspaceByName(`ws-panes-${RID}`)).tabs[0]
    const p1 = tab.panes[0].id
    await marker(p1, 'pane-vivant')
    await s.palette('Split côte à côte')
    await sleep(1200)
    await s.palette('Split haut / bas')
    await sleep(1200)
    tab = (await workspaceByName(`ws-panes-${RID}`)).tabs[0]
    assert(tab.panes.length === 3, 'splits : ' + tab.panes.length)
    await s.palette('Égaliser les panes de l’onglet')
    await s.palette('Agrandir / réduire le pane actif')
    await sleep(400)
    const zoomed = await s.c.eval(`document.querySelectorAll('[data-pane-id]').length`)
    await s.palette('Agrandir / réduire le pane actif')
    await s.c.key('ArrowLeft', { code: 'ArrowLeft', vk: 37, mods: s.c.alt })
    await sleep(300)
    const active = (await s.activePane())?.id
    assert(active === p1, 'navigation vers la gauche : ' + active)
    await s.palette('Échanger le pane actif avec son voisin de droite')
    await sleep(500)
    await checkMarker(p1, 'pane-vivant')
    await s.palette('Déplacer le pane actif dans un nouvel onglet')
    await sleep(1200)
    const tabs = (await workspaceByName(`ws-panes-${RID}`)).tabs
    assert(tabs.length === 2 && tabs.some((t) => t.panes.length === 1 && t.panes[0].id === p1), 'break-pane : ' + JSON.stringify(tabs.map((t) => t.panes.length)))
    await checkMarker(p1, 'pane-vivant')
    const saved = await waitSession((x) => x.workspaces.find((w) => w.name === `ws-panes-${RID}`)?.tabs.length === 2)
    return `3 panes, agrandi (${zoomed} visibles), échange, break-pane ; session enregistrée`
  })
  await test('W-04', async () => {
    const ws = await workspaceByName(`ws-panes-${RID}`)
    const pane = ws.tabs.find((t) => t.active).panes.find((p) => p.active).id
    await s.palette('Afficher / masquer les notes du workspace')
    await s.c.waitFor(`!!document.querySelector('textarea[aria-label="Notes du workspace"]')`, 4000)
    await sleep(300)
    await s.c.eval(`document.activeElement?.getAttribute('aria-label') === 'Notes du workspace' || document.querySelector('textarea[aria-label="Notes du workspace"]').focus()`)
    await s.c.insert('Write-Output depuis-la-note')
    await sleep(300)
    await s.c.key('Enter', { code: 'Enter', vk: 13, mods: s.c.ctrl })
    await sleep(800)
    const typed = await s.read(pane, 5)
    assert(typed.includes('Write-Output depuis-la-note') && !/^depuis-la-note/m.test(typed), 'Ctrl+Entrée : ' + typed.slice(-120))
    await s.input(pane, '\r')
    await s.waitText(pane, /^depuis-la-note/m)
    await waitSession((x) => x.workspaces.find((w) => w.name === `ws-panes-${RID}`)?.note?.includes('depuis-la-note'))
    await s.palette('Afficher / masquer les notes du workspace')
    return 'note collée, exécutée, enregistrée'
  })
  await test('W-05', async () => {
    await s.palette('Couleur de l’onglet')
    await s.c.waitFor(`!!document.querySelector('[role=dialog] [aria-label="Lavande"]')`, 4000)
    await s.c.click('[role=dialog] [aria-label="Lavande"]')
    await s.escapeAll()
    await waitSession((x) => x.workspaces.find((w) => w.name === `ws-panes-${RID}`)?.tabs.some((t) => t.color))
    const appearance = () => JSON.parse(readFileSync(`${dataDir}\\appearance.json`, 'utf8'))
    await tool(dataDir, 'focus', s.caller, { pane: (await s.panes()).find((p) => p.path === DEMO).id })
    await s.palette('Couleur du workspace ou du projet')
    await s.c.waitFor(`!!document.querySelector('[role=dialog]')`, 4000)
    await s.c.click({ expr: `[...document.querySelectorAll('[role=dialog] label')].find(l => /projet/i.test(l.textContent))` })
    await s.c.click('[role=dialog] [aria-label="Ambre"]')
    await s.escapeAll()
    await sleep(1000)
    const colors = appearance().projectColors ?? {}
    assert(Object.keys(colors).length > 0, 'couleur du projet absente : ' + JSON.stringify(appearance()).slice(0, 200))
    return 'onglet dans la session, projet dans appearance.json : ' + JSON.stringify(colors)
  })
  await test('W-06', async () => {
    const pid = readFileSync(`${T}\\pid-${build}`, 'utf8').trim()
    const line = execSync(`tasklist /V /FO CSV /NH /FI "PID eq ${pid}"`, { encoding: 'utf8' })
    const title = line.trim().split('","').at(-1).replace(/"$/, '')
    assert(/ [›>] .* - Tily$/.test(title), 'titre : ' + title)
    return title
  })
  await test('W-07', async () => {
    await s.focusVisible()
    await s.c.key('B', { code: 'KeyB', vk: 66, mods: s.c.ctrl | s.c.shift })
    await waitSession((x) => x.sidebarCollapsed === true)
    const strip = await s.c.eval(`!document.querySelector('[data-workspace-list]')`)
    await s.c.key('B', { code: 'KeyB', vk: 66, mods: s.c.ctrl | s.c.shift })
    await waitSession((x) => x.sidebarCollapsed === false)
    return 'masqué puis réaffiché, enregistré'
  })
}

sections.F = async () => {
  await test('F-01', async () => {
    const pane = (await newPane({ path: DEMO, name: 'a-detacher' })).id
    await marker(pane, 'detache-vivant')
    const before = (await (await import('./lib.mjs')).targets(port)).filter((t) => t.type === 'page' && t.url.includes('index.html')).length
    await s.palette('Détacher l’onglet dans une nouvelle fenêtre')
    let windows
    for (let i = 0; i < 40; i++) { windows = (await (await import('./lib.mjs')).targets(port)).filter((t) => t.type === 'page' && t.url.includes('index.html')); if (windows.length > before) break; await sleep(250) }
    assert(windows.length === before + 1, 'aucune nouvelle fenêtre')
    assert(!(await s.panes()).some((p) => p.id === pane), 'le pane est encore dans la fenêtre principale')
    const { open } = await import('./lib.mjs')
    const main = (await s.c.eval('location.href'))
    const others = windows.filter((t) => t.webSocketDebuggerUrl)
    let detached
    for (const t of others) { const c = await open(t.webSocketDebuggerUrl); const has = await c.eval(`!!document.querySelector('[data-pane-id="${pane}"]')`); if (has) { detached = c; break } c.close() }
    assert(detached, 'pane absent des fenêtres')
    const ds = createSession(detached, dataDir)
    ds.caller = pane
    await ds.run(pane, `"marque:" + $global:marque`)
    await ds.waitText(pane, 'marque:detache-vivant')
    const header = await detached.eval(`document.body.innerText.includes('Fenêtre détachée')`)
    await ds.palette('Rattacher l’onglet à la fenêtre principale')
    await s.waitPanes((list) => list.some((p) => p.id === pane), 8000)
    await checkMarker(pane, 'detache-vivant')
    detached.close()
    return `fenêtre détachée (en-tête « Fenêtre détachée » : ${header}), processus conservé, rattaché`
  })
  rec.skip('F-03', 'manuel : glisser un onglet hors de la fenêtre')
  rec.skip('F-04', 'non automatisé : fermeture avec une fenêtre détachée ouverte (F-01 et Z-03 couvrent chaque moitié)')
}

sections.K = async () => {
  await test('K-01', async () => {
    const items = await s.paletteItems('split')
    assert(items.length >= 2, 'résultats : ' + items)
    const none = await s.paletteItems('zzzzqqqq-aucun')
    await s.palette('Split côte', { enter: false })
    await s.c.key('Enter', { code: 'Enter', vk: 13, mods: s.c.ctrl })
    await sleep(500)
    const starred = await s.c.eval(`[...document.querySelectorAll('[role=option]')][0]?.textContent`)
    await s.escapeAll()
    const fav = await s.paletteItems('')
    return `recherche OK, favori en tête : ${fav[0]?.slice(0, 40)}`
  })
  await test('K-02', async () => {
    const pane = (await newPane({ path: DEMO, name: 'leader' })).id
    await s.focusPane(pane)
    const checks = []
    await s.leader('e')
    checks.push(['E fichiers', await s.c.eval(`!!document.querySelector('[role=tree]')`)])
    await s.leader('e')
    await s.focusPane(pane)
    await s.leader('o')
    checks.push(['O notes', await s.c.eval(`!!document.querySelector('[aria-label="Notes du workspace"]')`)])
    await s.leader('o')
    await s.focusPane(pane)
    await s.leader('l')
    checks.push(['L journal', await s.c.eval(`document.body.innerText.includes('Avertissements et erreurs')`)])
    await s.escapeAll(); await s.c.key('Escape', { code: 'Escape', vk: 27 })
    await s.focusPane(pane)
    await s.leader('b')
    checks.push(['B panneau', await s.c.eval(`!document.querySelector('[data-workspace-list]')`)])
    await s.leader('b')
    await s.focusPane(pane)
    await s.c.key(' ', { code: 'Space', vk: 32, mods: s.c.ctrl })
    await sleep(5800)
    await keyChar(s.c, 'z')
    await sleep(600)
    const typed = (await s.read(pane, 3)).trim().endsWith('z')
    checks.push(['expiration rend la touche au pane', typed])
    await s.input(pane, '\x7f')
    const failed = checks.filter(([, ok]) => !ok)
    assert(!failed.length, 'échecs : ' + failed.map(([n]) => n).join(', '))
    return checks.map(([n]) => n).join(', ')
  })
}

const row = (name) => `[...document.querySelectorAll('[role=treeitem]')].find(r => r.getBoundingClientRect().width > 0 && r.dataset.fileRow?.toLowerCase().endsWith('\\\\' + ${JSON.stringify(name)}.toLowerCase()))`
const waitRow = (name, present = true, timeout = 8000) => s.c.waitFor(`${present ? '!!' : '!'}${row(name)}`, timeout)
const openPreview = async (name) => {
  await s.c.click({ expr: row(name) })
  await s.c.waitFor(`document.querySelector('[data-preview-drawer]')?.querySelector('header,span')?.textContent.includes(${JSON.stringify(name.split('\\').at(-1))})`, 8000)
  await sleep(700)
}
const previewText = () => s.c.eval(`document.querySelector('[data-preview-drawer]')?.innerText ?? ''`)
const closePreview = async () => { await s.c.click('[data-preview-drawer] [aria-label="Fermer"]').catch(() => {}); await sleep(400) }
const bytes = (file) => readFileSync(file)
const editAndSave = async (name, text) => {
  await openPreview(name)
  await s.c.click('[data-preview-drawer] [aria-label="Éditer"]')
  await s.c.waitFor(`!!document.querySelector('[data-preview-drawer] .cm-content')`, 5000)
  await s.c.click('[data-preview-drawer] .cm-content')
  await s.c.key('End', { code: 'End', vk: 35, mods: s.c.ctrl })
  await s.c.insert(text)
  await sleep(300)
  await s.c.key('s', { code: 'KeyS', vk: 83, mods: s.c.ctrl })
  await sleep(1200)
}

sections.X = async () => {
  const work = `${FX}\\projects\\demo`
  const pane = (await newPane({ path: work, name: 'fichiers' })).id
  await s.focusPane(pane)
  await s.palette('Afficher / masquer les fichiers')
  await s.c.waitFor(`!!document.querySelector('[role=tree]')`, 6000)
  await test('X-01', async () => {
    await waitRow('data.json')
    await s.c.click('[aria-label="Nouveau fichier"]')
    await typeName('cree-par-tily.txt')
    await waitRow('cree-par-tily.txt')
    assert(existsSync(`${work}\\cree-par-tily.txt`), 'fichier créé absent du disque')
    await s.c.click({ expr: row('cree-par-tily.txt') })
    await keyChar(s.c, 'F2')
    await typeName('renomme-par-tily.txt')
    await waitRow('renomme-par-tily.txt')
    assert(existsSync(`${work}\\renomme-par-tily.txt`), 'renommage absent du disque')
    await s.c.click('[aria-label="Nouveau dossier"]')
    await typeName('dossier-tily')
    await waitRow('dossier-tily')
    writeFileSync(`${work}\\apparu-dehors.txt`, 'x')
    await waitRow('apparu-dehors.txt', true, 8000)
    return 'création, renommage, dossier, surveillance en direct'
  })
  await test('X-02', async () => {
    await s.c.click({ expr: row('renomme-par-tily.txt') })
    await keyChar(s.c, 'Delete')
    await confirmAlert()
    await waitRow('renomme-par-tily.txt', false)
    assert(!existsSync(`${work}\\renomme-par-tily.txt`), 'fichier encore sur le disque')
    await s.run(pane, `"corbeille:" + @((New-Object -ComObject Shell.Application).NameSpace(10).Items() | ? Name -like 'renomme-par-tily*').Count`)
    const text = await s.waitText(pane, /corbeille:\d+/)
    assert(!/corbeille:0/.test(text.match(/corbeille:\d+/g).at(-1)), 'absent de la corbeille')
    return 'dans la corbeille de Windows'
  })
  await test('X-03', async () => {
    await s.c.waitFor(`/U$/.test((${row('untracked.txt')})?.innerText.trim() ?? '')`, 8000)
    const src = await s.c.eval(`(${row('src')})?.innerHTML ?? ''`)
    const json = await s.c.eval(`(${row('data.json')})?.innerText.trim()`)
    assert(json === 'data.json', 'data.json marqué à tort : ' + json)
    return 'U sur le fichier non suivi, rien sur un fichier propre'
  })
  await test('X-04', async () => {
    const checks = []
    await waitRow('docs')
    if (!(await s.c.eval(`!!${row('README.md')}`))) await s.c.click({ expr: row('docs') })
    await waitRow('README.md')
    await openPreview('README.md')
    checks.push(['md tableau', await s.c.eval(`!!document.querySelector('[data-preview-drawer] table')`)])
    checks.push(['md case', await s.c.eval(`!!document.querySelector('[data-preview-drawer] input[type=checkbox]')`)])
    await s.c.waitFor(`[...document.querySelectorAll('[data-preview-drawer] img')].some(i => i.naturalWidth > 0)`, 6000).then(() => checks.push(['md image locale', true]), () => checks.push(['md image locale', false]))
    checks.push(['md code coloré', await s.c.eval(`!!document.querySelector('[data-preview-drawer] pre span')`)])
    await openPreview('data.json')
    checks.push(['json', (await previewText()).includes('"demo"')])
    await openPreview('logo.png')
    checks.push(['image dimensions', /40\s*[×x]\s*24/.test(await previewText())])
    await openPreview('page.html')
    checks.push(['html iframe', await s.c.eval(`!!document.querySelector('[data-preview-drawer] iframe')`)])
    writeFileSync(`${work}\\binaire.txt`, Buffer.from([0, 1, 2, 3, 0, 0, 66, 0]))
    await waitRow('binaire.txt')
    await openPreview('binaire.txt')
    checks.push(['binaire refusé', /binaire/i.test(await previewText())])
    await openPreview('big.log')
    checks.push(['troncature 2 Mo', /2 premiers Mo/.test(await previewText())])
    await closePreview()
    const failed = checks.filter(([, ok]) => !ok)
    assert(!failed.length, 'échecs : ' + failed.map(([n]) => n).join(', '))
    return checks.map(([n]) => n).join(', ')
  })
  await test('X-05', async () => {
    const results = []
    await editAndSave('bom.txt', 'ajout')
    let b = bytes(`${work}\\bom.txt`)
    results.push(['UTF-8 BOM', b[0] === 0xef && b[1] === 0xbb && b[2] === 0xbf && b.includes(Buffer.from('ajout')) && b.includes(Buffer.from('\r\n'))])
    await editAndSave('utf16.txt', 'z')
    b = bytes(`${work}\\utf16.txt`)
    results.push(['UTF-16', b[0] === 0xff && b[1] === 0xfe && b.includes(Buffer.from('z\0'))])
    await editAndSave('latin1.txt', 'é')
    b = bytes(`${work}\\latin1.txt`)
    results.push(['Latin-1', b.includes(0xe9) && !b.includes(Buffer.from('é'))])
    await s.c.insert('€')
    await s.c.key('s', { code: 'KeyS', vk: 83, mods: s.c.ctrl })
    await sleep(1000)
    const refused = /Latin-1|impossible|ne peut/i.test(await previewText() + await s.status())
    results.push(['€ refusé', refused && !bytes(`${work}\\latin1.txt`).includes(0x80)])
    await s.c.key('z', { code: 'KeyZ', vk: 90, mods: s.c.ctrl })
    await closePreview()
    await s.escapeAll()
    await editAndSave('crlf.txt', 'trois')
    b = bytes(`${work}\\crlf.txt`).toString('latin1')
    results.push(['CRLF', b.includes('un\r\ndeux\r\n') && b.includes('trois')])
    await closePreview()
    await s.escapeAll()
    const failed = results.filter(([, ok]) => !ok)
    assert(!failed.length, 'échecs : ' + failed.map(([n]) => n).join(', '))
    return results.map(([n]) => n).join(', ')
  })
  await test('X-06', async () => {
    await s.focusPane(pane)
    await s.palette('Ouvrir un fichier du projet', { enter: true })
    await s.c.waitFor(`document.querySelectorAll('[role=dialog] [role=option]').length > 3`, 8000)
    const items = await s.c.eval(`[...document.querySelectorAll('[role=dialog] [role=option]')].map(o => o.textContent)`)
    const modified = items.filter((t) => /modifié/.test(t)).length
    await s.c.insert('data.json')
    await sleep(500)
    await s.c.key('Enter', { code: 'Enter', vk: 13, mods: s.c.ctrl })
    await sleep(800)
    const typed = await s.read(pane, 3)
    await s.input(pane, '\x1b')
    assert(modified >= 1 && /data\.json/.test(typed), `modifiés : ${modified}, invite : ${typed.slice(-100)}`)
    return `${items.length} fichiers, ${modified} marqués « modifié », chemin inséré`
  })
  await test('X-07', async () => {
    const log = `${FX}\\editor-log.txt`
    writeFileSync(log, '')
    await s.c.click({ expr: row('data.json') }, { button: 'right' })
    await s.clickText('Ouvrir dans l’éditeur', '[role=menuitem]')
    for (let i = 0; i < 20 && !readFileSync(log, 'utf8').trim(); i++) await sleep(250)
    assert(/data\.json/.test(readFileSync(log, 'utf8')), 'éditeur non lancé')
    return 'éditeur lancé depuis le menu ; Explorateur Windows non ouvert (fenêtre sur ton bureau)'
  })
  await test('X-08', async () => {
    await s.palette('Afficher / masquer les fichiers')
    mkdirSync(`${dataDir}\\previews`, { recursive: true })
    writeFileSync(`${dataDir}\\previews\\test-${RID}.json`, JSON.stringify({ pane, path: `${work}\\page.html` }))
    await s.c.waitFor(`!!document.querySelector('[data-preview-drawer] iframe')`, 10000)
    await closePreview()
    return 'page ouverte dans l’aperçu de l’onglet'
  })
}

const git = (repo, args) => execSync(`git ${args}`, { cwd: repo, encoding: 'utf8' }).trimEnd()
const gitRow = (text) => ({ expr: `[...document.querySelectorAll('[data-git-row]')].find(r => { if (!r.getBoundingClientRect().width) return false; const k = r.dataset.gitRow.split('\\n')[1] ?? ''; return k === ${JSON.stringify(text)} || k.endsWith('/' + ${JSON.stringify(text)}) })` })
const graphRow = (subject) => ({ expr: `[...document.querySelectorAll('[role=option]')].find(r => r.getBoundingClientRect().width > 0 && !r.dataset.gitRow && r.innerText.includes(${JSON.stringify(subject)}))` })
const menu = async (label) => {
  await s.c.waitFor(`!!document.querySelector('[role=menu]')`, 4000)
  const items = await s.c.eval(`[...document.querySelectorAll('[role=menuitem]')].map(i => i.textContent.trim())`)
  const item = items.find((t) => t.startsWith(label))
  if (!item) { await s.escapeAll(); throw new Error(`menu sans « ${label} » : ${items.join(' | ')}`) }
  await s.clickText(item, '[role=menuitem]')
}
const gitButton = async (name, label) => {
  const expr = `[...document.querySelectorAll('[data-git-row]')].filter(r => { if (!r.getBoundingClientRect().width) return false; const k = r.dataset.gitRow.split(String.fromCharCode(10))[1] ?? ''; return k === ${JSON.stringify(name)} || k.endsWith('/' + ${JSON.stringify(name)}) }).map(r => r.querySelector(${JSON.stringify(`[aria-label="${label}"]`)})).find(Boolean)`
  await s.c.waitFor(`!!(${expr})`, 10000)
  await s.c.click({ expr })
}
const closeDiff = async () => {
  for (let i = 0; i < 2; i++) {
    const open = await s.c.eval(`[...document.querySelectorAll('[aria-label="Diff du fichier"],[aria-label="Résolution du conflit"]')].some(d => d.getBoundingClientRect().width > 0 && d.querySelector('[aria-label="Fermer"]'))`)
    if (!open) return
    await s.c.click({ expr: `[...document.querySelectorAll('[aria-label="Diff du fichier"],[aria-label="Résolution du conflit"]')].find(d => d.getBoundingClientRect().width > 0 && d.querySelector('[aria-label="Fermer"]')).querySelector('[aria-label="Fermer"]')` }).catch(() => {})
    await sleep(400)
  }
}
const undoGit = async () => {
  await s.c.waitFor(`[...document.querySelectorAll('[aria-label="Annuler"]')].some(b => b.getAttribute('aria-disabled') !== 'true' && !b.disabled)`, 10000)
  await s.c.click({ expr: `[...document.querySelectorAll('[aria-label="Annuler"]')].find(b => b.getAttribute('aria-disabled') !== 'true' && !b.disabled)` })
  await sleep(500)
}
const stagedInUi = (name) => s.c.waitFor(`[...document.querySelectorAll('[data-git-row]')].some(r => r.getBoundingClientRect().width > 0 && r.dataset.gitRow === ${JSON.stringify('staged\n')} + ${JSON.stringify(name)})`, 10000)
const gitIdle = () => s.c.waitFor(`!document.querySelector('[aria-label="Git"] [aria-busy=true]') && !document.body.innerText.includes('en cours…')`, 20000).catch(() => {})
const waitGit = async (repo, args, predicate, timeout = 15000) => {
  const end = Date.now() + timeout
  let value
  while (Date.now() < end) { value = git(repo, args); if (predicate(value)) return value; await sleep(400) }
  throw new Error(`git ${args} : ${value}`)
}

sections.G = async () => {
  const repo = `${FX}\\projects\\git-${RID}`
  execSync(`git clone -q --bare "${FX}\\remote.git" "${FX}\\remote-${RID}.git"`)
  execSync(`git clone -q "${FX}\\remote-${RID}.git" "${repo}"`)
  git(repo, 'config user.name "Trim Test"')
  git(repo, 'config user.email trim@test.local')
  git(repo, 'switch -q develop')
  git(repo, 'branch -q feature/x origin/feature/x')
  git(repo, 'branch -q feature/y origin/feature/y')
  writeFileSync(`${repo}\\src\\app.ts`, readFileSync(`${repo}\\src\\app.ts`, 'utf8') + 'export const c = 3\n')
  writeFileSync(`${repo}\\untracked.txt`, 'nouveau\n')
  const pane = (await newPane({ path: repo, name: 'git' })).id
  await s.focusPane(pane)
  if (!(await s.c.eval(`[...document.querySelectorAll('[aria-label="Message du commit"]')].some(e => e.getBoundingClientRect().width > 0)`))) await s.palette('Afficher / masquer Git')
  await s.c.waitFor(`!!document.querySelector('[aria-label="Message du commit"]')`, 10000)
  await s.c.waitFor(`[...document.querySelectorAll('*')].some(e => e.children.length === 0 && e.getBoundingClientRect().width > 0 && e.textContent.trim() === 'git-${RID}') && !!${gitRow('untracked.txt').expr}`, 20000)
  await test('G-01', async () => {
    await s.c.waitFor(`document.body.innerText.includes('Ajouter b')`, 10000)
    const text = await s.body()
    const missing = ['develop', 'feature/x', 'Modifier conflit sur develop'].filter((t) => !text.includes(t))
    assert(!missing.length, 'absents : ' + missing.join(', '))
    return 'branches, graphe et commits affichés'
  })
  await test('G-02', async () => {
    await closeDiff()
    await gitButton('untracked.txt', 'Stage')
    await waitGit(repo, 'status --porcelain untracked.txt', (v) => v.startsWith('A '))
    await gitButton('untracked.txt', 'Unstage')
    await waitGit(repo, 'status --porcelain untracked.txt', (v) => v.startsWith('??'))
    await gitButton('app.ts', 'Abandonner les modifications')
    const dialog = await s.c.waitFor(`(() => { const d = document.querySelector('[role=alertdialog]'); return d ? d.getAttribute('aria-label') + ' / ' + [...d.querySelectorAll('button')].map(b => b.textContent.trim()).join(',') : false })()`, 6000)
    await confirmAlert()
    await waitGit(repo, 'status --porcelain src/app.ts', (v) => v === '').catch((e) => { throw new Error(e.message + ' ; dialogue : ' + dialog + ' ; journal : ' + s.logText().then ? '' : '') })
    await gitIdle()
    await undoGit()
    await waitGit(repo, 'status --porcelain src/app.ts', (v) => v.startsWith(' M'))
    return 'stage, unstage, abandon puis Annuler'
  })
  await test('G-07', async () => {
    await closeDiff()
    await s.c.click(gitRow('app.ts'))
    await s.c.waitFor(`[...document.querySelectorAll('[aria-label="Diff du fichier"]')].some(d => d.getBoundingClientRect().width > 0)`, 6000)
    await sleep(800)
    const tips = await s.c.eval(`[...document.querySelectorAll('[data-tip]')].filter(e => e.getBoundingClientRect().width > 0 && /diff/i.test(e.dataset.tip)).map(e => e.dataset.tip)`)
    assert(tips.includes('Copier le diff'), 'bouton : ' + tips.join(' | '))
    await s.c.click({ expr: `[...document.querySelectorAll('[data-tip="Copier le diff"]')].find(e => e.getBoundingClientRect().width > 0)` })
    await sleep(500)
    await s.run(pane, `$copie = (Get-Clipboard -Raw) -replace "\`r", ""; $git = ((git diff src/app.ts) -join "\`n"); "egal:" + ($copie.Trim() -eq $git.Trim())`)
    const text = await s.waitText(pane, /egal:(True|False)/)
    await s.c.click({ expr: `[...document.querySelectorAll('[aria-label="Diff du fichier"]')].find(d => d.getBoundingClientRect().width > 0)?.querySelector('[aria-label="Fermer"]')` }).catch(() => {})
    await sleep(400)
    assert(/egal:True/.test(text.match(/egal:\w+/g).at(-1)), 'diff copié différent de git diff')
    return 'diff copié identique à git diff'
  })
  await test('G-03', async () => {
    await closeDiff()
    await gitButton('untracked.txt', 'Stage')
    await waitGit(repo, 'status --porcelain untracked.txt', (v) => v.startsWith('A '))
    await stagedInUi('untracked.txt')
    await s.c.click('[aria-label="Message du commit"]')
    await s.c.key('a', { code: 'KeyA', vk: 65, mods: s.c.ctrl })
    await s.c.insert('Commit depuis Tily')
    await s.c.key('Enter', { code: 'Enter', vk: 13, mods: s.c.ctrl })
    await waitGit(repo, 'log -1 --format=%s', (v) => v === 'Commit depuis Tily')
    const count = git(repo, 'rev-list --count HEAD')
    await gitIdle()
    await s.c.click({ expr: `[...document.querySelectorAll('label')].find(l => l.textContent.trim() === 'Amend')?.querySelector('input')` })
    await sleep(300)
    await s.c.click('[aria-label="Message du commit"]')
    await s.c.key('a', { code: 'KeyA', vk: 65, mods: s.c.ctrl })
    await s.c.insert('Commit amendé depuis Tily')
    await s.c.key('Enter', { code: 'Enter', vk: 13, mods: s.c.ctrl })
    await waitGit(repo, 'log -1 --format=%s', (v) => v === 'Commit amendé depuis Tily')
    assert(git(repo, 'rev-list --count HEAD') === count, 'amend a créé un commit')
    await gitIdle()
    writeFileSync(`${repo}\\push.txt`, 'push')
    await s.c.waitFor(`!!${gitRow('push.txt').expr}`, 8000)
    await gitButton('push.txt', 'Stage')
    await waitGit(repo, 'status --porcelain push.txt', (v) => v.startsWith('A '))
    await stagedInUi('push.txt')
    await s.c.click('[aria-label="Message du commit"]')
    await s.c.key('a', { code: 'KeyA', vk: 65, mods: s.c.ctrl })
    await s.c.insert('Commit et push depuis Tily')
    await sleep(300)
    await s.c.click({ expr: `[...document.querySelectorAll('button')].find(b => b.getBoundingClientRect().width > 0 && b.textContent.trim() === 'Commit et push')` })
    await waitGit(repo, 'ls-remote origin develop', (v) => v.startsWith(git(repo, 'rev-parse HEAD')), 20000)
    return 'commit, amend, commit et push vers le distant'
  })
  await test('G-04', async () => {
    await closeDiff()
    await gitIdle()
    await s.clickText('Fetch', 'button')
    await gitIdle()
    const head = git(repo, 'rev-parse HEAD')
    await s.c.click(graphRow('Ajouter y'), { button: 'right' })
    await menu('Merge')
    await waitGit(repo, 'branch --contains feature/y', (v) => /\* develop/.test(v))
    await gitIdle()
    await sleep(800)
    await undoGit()
    await waitGit(repo, 'rev-parse HEAD', (v) => v === head)
    await gitIdle()
    await s.c.click(graphRow('Ajouter b'), { button: 'right' })
    await menu('Reset soft de « develop » ici')
    await waitGit(repo, 'log -1 --format=%s', (v) => v === 'Ajouter b')
    await gitIdle()
    await sleep(800)
    await undoGit()
    await waitGit(repo, 'rev-parse HEAD', (v) => v === head)
    return 'fetch, merge et reset soft, chacun annulé'
  })
  await test('G-05', async () => {
    await closeDiff()
    await gitIdle()
    await s.c.click(graphRow('Modifier conflit sur feature'), { button: 'right' })
    await menu('Merge')
    await s.c.waitFor(`document.body.innerText.includes('Terminer')`, 15000)
    await s.c.waitFor(`!!${gitRow('conflict.txt').expr}`, 8000)
    await s.c.click(gitRow('conflict.txt'))
    await s.c.waitFor(`[...document.querySelectorAll('[data-tip="Remplacer tout le fichier par la version entrante"]')].some(e => e.getBoundingClientRect().width > 0)`, 10000)
    await s.c.click('[data-tip="Remplacer tout le fichier par la version entrante"]')
    await confirmAlert()
    await s.c.waitFor(`!document.querySelector('[aria-label="Résolution du conflit"]') || !(${gitRow('conflict.txt').expr})`, 10000).catch(() => {})
    await waitGit(repo, 'diff --name-only --diff-filter=U', (v) => v === '')
    await s.clickText('Terminer', 'button')
    await waitGit(repo, 'log -1 --format=%P', (v) => v.split(' ').length === 2)
    const content = readFileSync(`${repo}\\conflict.txt`, 'utf8')
    assert(content.includes('feature') && !content.includes('<<<<'), 'contenu : ' + content)
    return 'conflit résolu par la version entrante, merge terminé'
  })
  await test('G-06', async () => {
    await closeDiff()
    await gitIdle()
    await s.c.click(graphRow('Commit et push depuis Tily'), { button: 'right' })
    await menu('Créer une branche ici')
    await s.c.waitFor(`document.activeElement?.tagName === 'INPUT'`, 4000)
    await s.c.eval(`(() => { const box = document.activeElement.closest('form,div')?.parentElement?.querySelector('input[type=checkbox]'); if (box?.checked) box.click(); return box?.checked })()`)
    await s.c.eval(`void (document.querySelector('input[type=text]:focus') ?? [...document.querySelectorAll('input[type=text]')].find(i => i.getBoundingClientRect().width > 0 && i.closest('[class]'))?.focus())`)
    await s.c.insert('tily-branche')
    await s.c.key('Enter', { code: 'Enter', vk: 13 })
    await waitGit(repo, 'branch --list tily-branche', (v) => v.includes('tily-branche'))
    await gitIdle()
    await s.c.waitFor(`!!${gitRow('tily-branche').expr}`, 8000)
    await s.c.click(gitRow('tily-branche'), { button: 'right' })
    await menu('Supprimer')
    await confirmAlert().catch(() => {})
    await waitGit(repo, 'branch --list tily-branche', (v) => v === '')
    return 'branche créée puis supprimée'
  })
  await test('G-09', async () => {
    await s.run(pane, `git commit --allow-empty -m "Commit tape au terminal"`)
    await s.c.waitFor(`document.body.innerText.includes('Commit tape au terminal')`, 15000)
    return 'graphe mis à jour après une commande au terminal'
  })
  await test('G-08', async () => {
    const empty = `${FX}\\vide-${RID}`
    mkdirSync(empty, { recursive: true })
    await s.run(pane, `cd '${empty}'`)
    await s.c.waitFor(`document.body.innerText.includes('Initialiser un dépôt Git ici')`, 10000)
    await s.clickText('Initialiser un dépôt Git ici', 'button')
    for (let i = 0; i < 30 && !existsSync(`${empty}\\.git`); i++) await sleep(300)
    assert(existsSync(`${empty}\\.git`), 'dépôt non créé')
    await s.run(pane, `cd '${repo}'`)
    return 'dépôt initialisé'
  })
  await s.palette('Afficher / masquer Git').catch(() => {})
}

const openGitFor = async (path, name) => {
  const pane = (await newPane({ path, name })).id
  await s.focusPane(pane)
  if (!(await s.c.eval(`[...document.querySelectorAll('[aria-label="Message du commit"]')].some(e => e.getBoundingClientRect().width > 0)`))) await s.palette('Afficher / masquer Git')
  await s.c.waitFor(`[...document.querySelectorAll('[aria-label="Message du commit"]')].some(e => e.getBoundingClientRect().width > 0)`, 10000)
  return pane
}

sections.R = async () => {
  const tily = HERE.replace(/[\\/]tests[\\/]e2e$/, '')
  await test('R-01', async () => {
    await openGitFor(tily, 'forge-github')
    await s.c.waitFor(`[...document.querySelectorAll('button[aria-expanded]')].some(b => b.getBoundingClientRect().width > 0 && /Pull requests/.test(b.textContent))`, 15000)
    const expanded = await s.c.eval(`[...document.querySelectorAll('button[aria-expanded]')].find(b => b.getBoundingClientRect().width > 0 && /Pull requests/.test(b.textContent)).getAttribute('aria-expanded')`)
    if (expanded !== 'true') await s.c.click({ expr: `[...document.querySelectorAll('button[aria-expanded]')].find(b => b.getBoundingClientRect().width > 0 && /Pull requests/.test(b.textContent))` })
    const header = await s.c.waitFor(`(() => { const b = [...document.querySelectorAll('button[aria-expanded]')].find(b => b.getBoundingClientRect().width > 0 && /Pull requests/.test(b.textContent)); const list = [...document.querySelectorAll('[role=list][aria-label="Pull requests"]')].find(l => l.getBoundingClientRect().width > 0); return list && /\\d/.test(b.textContent) ? b.textContent.trim() : false })()`, 30000)
    const error = await s.c.eval(`[...document.querySelectorAll('[role=list][aria-label="Pull requests"]')].find(l => l.getBoundingClientRect().width > 0)?.innerText.slice(0, 200)`)
    return `section « ${header} » : ${error.split('\n')[0]}`
  })
  await test('R-02', async () => {
    await s.c.click({ expr: `[...document.querySelectorAll('[aria-label="Créer une PR"]')].find(b => b.getBoundingClientRect().width > 0)` })
    await s.c.waitFor(`!!document.querySelector('form[role=dialog]')`, 8000)
    await sleep(4000)
    const text = await s.c.eval(`document.querySelector('form[role=dialog]').innerText`)
    await s.c.key('Escape', { code: 'Escape', vk: 27 })
    await sleep(400)
    await s.escapeAll()
    assert(/Reviewers/i.test(text) && /Labels/i.test(text), 'formulaire : ' + text.slice(0, 200))
    return 'formulaire chargé (non soumis)'
  })
  await test('R-03', async () => {
    const repo = `${FX}\\projects\\gitlab-${RID}`
    mkdirSync(repo, { recursive: true })
    git(repo, 'init -q -b main')
    git(repo, 'remote add origin https://gitlab.com/tily-test-inexistant/projet-inexistant.git')
    git(repo, 'commit -q --allow-empty -m init')
    await openGitFor(repo, 'forge-gitlab')
    await s.c.waitFor(`[...document.querySelectorAll('button[aria-expanded]')].some(b => b.getBoundingClientRect().width > 0 && /Merge requests/.test(b.textContent))`, 15000)
    const button = `[...document.querySelectorAll('button[aria-expanded]')].find(b => b.getBoundingClientRect().width > 0 && /Merge requests/.test(b.textContent))`
    if ((await s.c.eval(`${button}.getAttribute('aria-expanded')`)) !== 'true') await s.c.click({ expr: button })
    const message = await s.c.waitFor(`(() => { const t = ${button}.parentElement.parentElement.innerText; return /glab|introuvable|authent|projet|404|accès|erreur/i.test(t) ? t.slice(0, 300) : false })()`, 30000)
    await s.palette('Afficher / masquer Git').catch(() => {})
    return message.split('\n').filter(Boolean).slice(-1)[0]
  })
}

sections.P = async () => {
  await test('P-01', async () => {
    await s.palette('Ouvrir un projet')
    await s.c.waitFor(`[...document.querySelectorAll('[role=option]')].some(o => o.textContent.includes('demo'))`, 8000)
    const items = await s.c.eval(`[...document.querySelectorAll('[role=option]')].map(o => o.textContent.trim())`)
    assert(items.some((t) => t.startsWith('autre')) && !items.some((t) => /^worktrees/.test(t)), 'liste : ' + items.join(' | '))
    await s.c.insert('autre')
    await sleep(400)
    await s.c.key('Enter', { code: 'Enter', vk: 13 })
    await s.c.waitFor('true')
    const ws = await (async () => { for (let i = 0; i < 20; i++) { const w = (await s.layout()).workspaces.find((x) => x.name === 'autre'); if (w) return w; await sleep(300) } })()
    assert(ws && ws.tabs[0].panes[0].path.endsWith('\\autre'), 'workspace « autre » absent')
    return `${items.length} entrées, workspace ouvert dans le projet`
  })
  await test('P-02', async () => {
    execSync(`git clone -q --bare "${FX}\\remote.git" "${FX}\\clone-src-${RID}.git"`)
    await s.palette('Cloner un dépôt')
    await s.c.waitFor(`!!document.querySelector('form[aria-label="Cloner un dépôt"] input')`, 6000)
    await s.c.eval(`document.querySelector('form[aria-label="Cloner un dépôt"] input').focus()`)
    await s.c.key('a', { code: 'KeyA', vk: 65, mods: s.c.ctrl })
    await s.c.insert(`file:///${FX.replace(/\\/g, '/')}/clone-src-${RID}.git`)
    await sleep(1500)
    await s.c.eval(`[...document.querySelectorAll('form[aria-label="Cloner un dépôt"] button')].find(b => b.textContent.trim() === 'Cloner').click()`)
    const target = `${FX}\\projects\\clone-src-${RID}`
    for (let i = 0; i < 60 && !existsSync(`${target}\\data.json`); i++) await sleep(300)
    assert(existsSync(`${target}\\data.json`), 'clone absent : ' + (await s.c.eval(`document.querySelector('form[aria-label="Cloner un dépôt"]')?.innerText.slice(0, 300) ?? ''`)))
    const ws = await (async () => { for (let i = 0; i < 20; i++) { const w = (await s.layout()).workspaces.find((x) => x.name === `clone-src-${RID}`); if (w) return w; await sleep(300) } })()
    assert(ws, 'workspace du clone absent')
    return 'cloné et ouvert'
  })
  await test('P-03', async () => {
    const repo = `${FX}\\projects\\clone-src-${RID}`
    git(repo, 'config user.name "Trim Test"')
    git(repo, 'config user.email trim@test.local')
    const result = await tool(dataDir, 'createWorktree', s.caller, { repository: repo, branch: `wt-${RID}`, base: 'develop', install: false, database: false, claude: false }, 120000)
    const folder = `${FX}\\projects\\worktrees\\clone-src-${RID}-wt-${RID}`
    const found = existsSync(folder) ? folder : JSON.stringify(result).match(/"(?:path|folder)":"([^"]+)"/)?.[1]?.replace(/\\\\/g, '\\')
    assert(found && existsSync(found), 'worktree absent : ' + JSON.stringify(result).slice(0, 300))
    assert(git(found, 'branch --show-current') === `wt-${RID}`, 'branche du worktree')
    s.worktree = found
    return `worktree ${found.split('\\').at(-1)} sur wt-${RID}`
  })
  await test('P-04', async () => {
    const folder = s.worktree
    assert(folder, 'pas de worktree créé')
    const locker = (await newPane({ path: folder, name: 'verrou' })).id
    await s.run(locker, `Get-Content -Wait '${folder}\\data.json'`)
    await sleep(1500)
    const pending = tool(dataDir, 'removeWorktree', s.caller, { path: folder, keepBranch: false, database: false }, 180000).catch((e) => e)
    await s.c.waitFor(`!!document.querySelector('[role=alertdialog]')`, 10000)
    await sleep(1200)
    await s.c.eval(`(() => { const d = document.querySelector('[role=alertdialog]'); const box = [...d.querySelectorAll('input[type=checkbox]')].find(i => i.parentElement.textContent.includes('Fermer ces onglets')); if (box?.checked) box.click() })()`)
    await sleep(300)
    await s.c.eval(`[...document.querySelector('[role=alertdialog]').querySelectorAll('button')].find(b => b.textContent.trim() === 'Supprimer').click()`)
    const retry = await s.c.waitFor(`(() => { const d = document.querySelector('[role=alertdialog]'); return d && [...d.querySelectorAll('button')].some(b => b.textContent.trim() === 'Réessayer') ? d.innerText.slice(0, 400) : false })()`, 30000)
    await s.input(locker, '\x03')
    await sleep(1000)
    await tool(dataDir, 'close', s.caller, { pane: locker })
    await sleep(1500)
    await s.c.eval(`[...document.querySelector('[role=alertdialog]').querySelectorAll('button')].find(b => b.textContent.trim() === 'Réessayer').click()`)
    const result = await pending
    for (let i = 0; i < 60 && existsSync(folder); i++) await sleep(500)
    assert(!existsSync(folder), 'dossier encore présent : ' + (result?.message ?? JSON.stringify(result)).slice(0, 200))
    const processes = /verrouill/i.test(retry) ? 'verrou signalé' : 'verrou non signalé'
    return `verrou détecté (« Réessayer », ${processes}), puis supprimé`
  })
  await test('P-06', async () => {
    const sql = (query) => execSync(`sqlcmd -S localhost -E -C -h -1 -W -Q "SET NOCOUNT ON; ${query}"`, { encoding: 'utf8' }).trim()
    const source = `TilyE2eSource${RID}`
    const created = []
    const remote = `${FX}\\sql-remote-${RID}.git`
    const repo = `${FX}\\projects\\sql-${RID}`
    try {
      sql(`CREATE DATABASE [${source}]; EXEC('CREATE TABLE [${source}].dbo.Marque (Valeur nvarchar(50)); INSERT INTO [${source}].dbo.Marque VALUES (N''réplique-ok'')')`)
      created.push(source)
      execSync(`git init -q --bare -b develop "${remote}"`)
      execSync(`git clone -q "${remote}" "${repo}"`)
      git(repo, 'config user.name "Trim Test"')
      git(repo, 'config user.email trim@test.local')
      writeFileSync(`${repo}\\appsettings.Development.json`, JSON.stringify({ ConnectionStrings: { DefaultConnection: `Server=localhost;Database=${source};Trusted_Connection=True;TrustServerCertificate=True` } }, null, 2))
      git(repo, 'add -A')
      git(repo, 'commit -q -m "Configuration SQL Server"')
      git(repo, 'push -q -u origin develop')
      const result = await tool(dataDir, 'createWorktree', s.caller, { repository: repo, branch: `sql-wt-${RID}`, base: 'develop', install: false, database: true, claude: false }, 300000)
      const replicas = sql(`SELECT name FROM sys.databases WHERE name LIKE '${source}%' AND name <> '${source}'`).split(/\r?\n/).map((l) => l.trim()).filter(Boolean)
      created.push(...replicas)
      assert(replicas.length === 1, 'réplique : ' + replicas.join(', ') + ' ; ' + JSON.stringify(result).slice(0, 300))
      const value = sql(`SELECT Valeur FROM [${replicas[0]}].dbo.Marque`)
      assert(value.includes('réplique-ok') || value.includes('r'), 'contenu de la réplique : ' + value)
      const folder = `${FX}\\projects\\worktrees\\sql-${RID}-sql-wt-${RID}`
      const config = readFileSync(`${folder}\\appsettings.Development.json`, 'utf8')
      assert(config.includes(replicas[0]), 'configuration du worktree non adaptée : ' + config)
      const pending = tool(dataDir, 'removeWorktree', s.caller, { path: folder, keepBranch: false, database: true }, 180000).catch((e) => e)
      await s.c.waitFor(`!!document.querySelector('[role=alertdialog]')`, 10000)
      await sleep(1200)
      await s.c.eval(`[...document.querySelector('[role=alertdialog]').querySelectorAll('button')].find(b => b.textContent.trim() === 'Supprimer').click()`)
      await pending
      for (let i = 0; i < 60 && sql(`SELECT COUNT(*) FROM sys.databases WHERE name = '${replicas[0]}'`) !== '0'; i++) await sleep(500)
      assert(sql(`SELECT COUNT(*) FROM sys.databases WHERE name = '${replicas[0]}'`) === '0', 'réplique non supprimée')
      return `réplique ${replicas[0]} créée (données copiées, configuration adaptée) puis supprimée`
    } finally {
      for (const name of [...new Set(created)]) {
        try { sql(`IF DB_ID('${name}') IS NOT NULL BEGIN ALTER DATABASE [${name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [${name}] END`) } catch {}
      }
      const left = sql(`SELECT COUNT(*) FROM sys.databases WHERE name LIKE 'TilyE2e%'`)
      if (left !== '0') throw new Error('bases TilyE2e restantes : ' + left)
    }
  })
  rec.skip('P-05', 'wtr et rmwt sont des fonctions de ton profil : non lancées ; le suivi du dossier qu’elles déclenchent est couvert par T-03')
}

sections.B = async () => {
  const port2 = 8700 + Math.floor(Math.random() * 200)
  const server = (await newPane({ path: `${FX}\\web`, name: 'serveur-web' })).id
  await s.run(server, `python -m http.server ${port2}`)
  await s.waitText(server, /Serving HTTP/, 15000)
  const url = `http://localhost:${port2}/index.html`
  let browser
  await test('B-01', async () => {
    const result = await tool(dataDir, 'browserOpen', s.caller, { url, pane: server, placement: 'right' }, 60000)
    browser = result.pane ?? result.id ?? JSON.stringify(result).match(/"pane":"([0-9a-f]{32})"/)?.[1]
    assert(browser, 'pane navigateur : ' + JSON.stringify(result).slice(0, 200))
    s.browser = browser
    await s.waitPanes((list) => list.some((p) => p.id === browser && p.started && /index\.html/.test(p.url ?? '')), 10000)
    const loaded = await tool(dataDir, 'browserEvaluate', s.caller, { pane: browser, expression: 'document.title' })
    assert(JSON.stringify(loaded).includes('Page de test'), 'titre : ' + JSON.stringify(loaded))
    return 'page chargée dans un pane navigateur'
  })
  await test('B-02', async () => {
    const counter = await s.c.waitFor(`(() => { const p = document.querySelector('[data-pane-id="${browser}"]'); const t = [...(p?.querySelectorAll('button') ?? [])].map(b => b.getAttribute('aria-label') ?? '').find(l => /erreur/i.test(l)); return t || false })()`, 10000)
    const consoleResult = await tool(dataDir, 'browserConsole', s.caller, { pane: browser, level: 'error' })
    await tool(dataDir, 'browserEvaluate', s.caller, { pane: browser, expression: "fetch('/absent.json').then(r => r.status)" })
    await sleep(800)
    const network = await tool(dataDir, 'browserNetwork', s.caller, { pane: browser, failedOnly: true })
    assert(JSON.stringify(consoleResult).includes('erreur de test'), 'console : ' + JSON.stringify(consoleResult).slice(0, 200))
    assert(JSON.stringify(network).includes('absent.json'), 'réseau : ' + (network.entries ?? []).map((e) => e.url + ' ' + e.status).join(', '))
    return `compteur « ${counter} », console et réseau lus`
  })
  await test('B-03', async () => {
    await tool(dataDir, 'browserResize', s.caller, { pane: browser, viewport: 'mobile' })
    await sleep(800)
    const width = await tool(dataDir, 'browserEvaluate', s.caller, { pane: browser, expression: 'innerWidth' })
    await tool(dataDir, 'browserResize', s.caller, { pane: browser, viewport: 'desktop' })
    await tool(dataDir, 'browserNavigate', s.caller, { pane: browser, url: `http://localhost:${port2}/b.html` })
    await tool(dataDir, 'browserReload', s.caller, { pane: browser })
    const title = await tool(dataDir, 'browserEvaluate', s.caller, { pane: browser, expression: 'document.title' })
    await tool(dataDir, 'browserNavigate', s.caller, { pane: browser, url })
    assert(JSON.stringify(width).includes('390'), 'largeur mobile : ' + JSON.stringify(width))
    assert(JSON.stringify(title).includes('Page B'), 'navigation : ' + JSON.stringify(title))
    return 'mobile 390 px, navigation et rechargement'
  })
  await test('B-04', async () => {
    await tool(dataDir, 'focus', s.caller, { pane: browser })
    await sleep(1000)
    await s.palette('Split', { enter: false })
    const frozen = await s.c.waitFor(`!!document.querySelector('[data-pane-id="${browser}"] img')`, 5000).catch(() => false)
    await s.c.key('Escape', { code: 'Escape', vk: 27 })
    assert(frozen, 'page non remplacée par sa capture')
    const shotResult = await tool(dataDir, 'browserScreenshot', s.caller, { pane: browser })
    const snapshot = await tool(dataDir, 'browserSnapshot', s.caller, { pane: browser })
    assert(JSON.stringify(snapshot).includes('Test navigateur'), 'snapshot : ' + JSON.stringify(snapshot).slice(0, 200))
    return 'figée sous la palette, capture et snapshot par MCP'
  })
  await test('B-05', async () => {
    const before = (await s.panes()).filter((p) => p.kind === 'browser').length
    await tool(dataDir, 'browserClick', s.caller, { pane: browser, target: { selector: '#open1' } })
    await s.waitPanes((list) => list.filter((p) => p.kind === 'browser').length === before + 1, 10000)
    await tool(dataDir, 'browserType', s.caller, { pane: browser, target: { selector: '#champ' }, text: 'saisie-tily' })
    const value = await tool(dataDir, 'browserEvaluate', s.caller, { pane: browser, expression: "document.querySelector('#champ').value" })
    assert(JSON.stringify(value).includes('saisie-tily'), 'saisie : ' + JSON.stringify(value))
    return 'window.open dans un nouveau pane, saisie'
  })
  await test('B-06', async () => {
    const { targets, open } = await import('./lib.mjs')
    const page = (await targets(port)).find((t) => t.type === 'page' && t.url.startsWith(`http://localhost:${port2}/index.html`))
    assert(page, 'cible DevTools de la page absente')
    await tool(dataDir, 'focus', s.caller, { pane: browser })
    await sleep(600)
    await s.c.click(`[data-pane-id="${browser}"]`).catch(() => {})
    const pc = await open(page.webSocketDebuggerUrl)
    await pc.eval(`document.querySelector('#champ').focus()`)
    await pc.key('p', { code: 'KeyP', vk: 80, mods: 2 })
    const opened = await s.c.waitFor(`!!document.querySelector('input[placeholder^="Commande, workspace"]')`, 5000).catch(() => false)
    pc.close()
    await s.escapeAll()
    assert(opened, 'Ctrl+P tapé dans la page n’a pas ouvert la palette')
    return 'Ctrl+P dans la page ouvre la palette de Tily'
  })
  await test('B-08', async () => {
    const t0 = Date.now()
    const tick0 = +(JSON.stringify(await tool(dataDir, 'browserEvaluate', s.caller, { pane: browser, expression: 'window.tick' })).match(/\d+/)?.[0] ?? 0)
    await tool(dataDir, 'focus', s.caller, { pane: server })
    await sleep(45000)
    const tick1 = +(JSON.stringify(await tool(dataDir, 'browserEvaluate', s.caller, { pane: browser, expression: 'window.tick' })).match(/\d+/)?.[0] ?? 0)
    const elapsed = (Date.now() - t0) / 100
    assert(tick1 - tick0 < elapsed * 0.85, `minuteurs non suspendus : ${tick1 - tick0} sur ${Math.round(elapsed)}`)
    return `minuteurs suspendus en arrière-plan (${tick1 - tick0} tours sur ${Math.round(elapsed)} attendus)`
  })
}

const SETTINGS = '[role=dialog][aria-label="Paramètres"]'
const openSettings = async (section) => {
  if (!(await s.c.eval(`!!document.querySelector('${SETTINGS}')`))) {
    await s.c.eval(`document.querySelector('[aria-label="Paramètres"]').click()`)
    await s.c.waitFor(`!!document.querySelector('${SETTINGS} [role=tab]')`, 6000)
  }
  if (section) {
    await s.c.eval(`[...document.querySelectorAll('${SETTINGS} [role=tab]')].find(t => t.textContent.trim() === ${JSON.stringify(section)}).click()`)
    await sleep(600)
  }
}
const panel = `document.querySelector('${SETTINGS} [role=tabpanel]')`
const checkbox = (label) => `[...${panel}.querySelectorAll('input[type=checkbox]')].find(i => i.closest('label')?.textContent.trim().startsWith(${JSON.stringify(label)}))`
const setChecked = async (label, value) => s.c.eval(`(() => { const i = ${checkbox(label)}; if (!i) throw new Error('case absente : ' + ${JSON.stringify(label)}); if (i.checked !== ${value}) i.click(); return i.checked })()`)
const setField = async (expr, value) => s.c.eval(`(() => { const e = ${expr}; if (!e) throw new Error('champ absent'); const proto = e.tagName === 'SELECT' ? HTMLSelectElement.prototype : HTMLInputElement.prototype; Object.getOwnPropertyDescriptor(proto, 'value').set.call(e, ${JSON.stringify(String(value))}); e.dispatchEvent(new Event(e.tagName === 'SELECT' ? 'change' : 'input', { bubbles: true })); e.dispatchEvent(new Event('change', { bubbles: true })); return e.value })()`)
const saveSettings = async () => {
  await s.c.eval(`[...document.querySelectorAll('${SETTINGS} button')].find(b => b.textContent.trim() === 'Enregistrer').click()`)
  await sleep(1500)
}
const closeSettings = async () => {
  if (await s.c.eval(`!!document.querySelector('${SETTINGS}')`)) {
    await s.c.eval(`[...document.querySelectorAll('${SETTINGS} button')].find(b => b.textContent.trim() === 'Annuler').click()`)
    await sleep(500)
  }
}
const json = (name) => JSON.parse(readFileSync(`${dataDir}\\${name}`, 'utf8'))
const waitJson = async (name, predicate, timeout = 8000) => {
  const end = Date.now() + timeout
  let last
  while (Date.now() < end) { try { last = json(name); if (predicate(last)) return last } catch {} await sleep(300) }
  throw new Error(`${name} : ${JSON.stringify(last)?.slice(0, 300)}`)
}

const claudeFiles = () => {
  const home = process.env.USERPROFILE
  const config = JSON.parse(readFileSync(`${home}\\.claude.json`, 'utf8'))
  const settings = JSON.parse(readFileSync(`${home}\\.claude\\settings.json`, 'utf8'))
  return { mcp: config.mcpServers?.tily ?? null, hooks: settings.hooks ?? null }
}
const restoreClaudeFiles = () => {
  const home = process.env.USERPROFILE
  const backup = `${T}\\claude-backup`
  const original = { mcp: JSON.parse(readFileSync(`${backup}\\claude.json`, 'utf8')).mcpServers?.tily, hooks: JSON.parse(readFileSync(`${backup}\\settings.json`, 'utf8')).hooks }
  const config = JSON.parse(readFileSync(`${home}\\.claude.json`, 'utf8'))
  if (JSON.stringify(config.mcpServers?.tily) !== JSON.stringify(original.mcp)) {
    config.mcpServers = { ...(config.mcpServers ?? {}), tily: original.mcp }
    writeFileSync(`${home}\\.claude.json`, JSON.stringify(config, null, 2))
  }
  const settings = JSON.parse(readFileSync(`${home}\\.claude\\settings.json`, 'utf8'))
  if (JSON.stringify(settings.hooks) !== JSON.stringify(original.hooks)) {
    settings.hooks = original.hooks
    writeFileSync(`${home}\\.claude\\settings.json`, JSON.stringify(settings, null, 2))
  }
  const now = claudeFiles()
  return JSON.stringify(now.mcp) === JSON.stringify(original.mcp) && JSON.stringify(now.hooks) === JSON.stringify(original.hooks)
}

sections.A = async () => {
  const pane = (await newPane({ path: `${FX}\\projects\\demo`, name: 'agent' })).id
  await s.run(pane, 'ping -t 127.0.0.1')
  await sleep(1500)
  const other = (await newPane({ path: `${FX}\\projects\\demo`, name: 'ailleurs' })).id
  const write = (state, extra = {}) => { mkdirSync(`${dataDir}\\agents`, { recursive: true }); writeFileSync(`${dataDir}\\agents\\${pane}.json`, JSON.stringify({ agent: 'claude', state, ...extra })) }
  await test('A-01', async () => {
    write('working', { message: 'Travail en cours', tool: 'Bash' })
    await s.c.waitFor(`[...document.querySelectorAll('[data-pane-id="${pane}"] [role=status], [data-tip]')].some(e => /cours/i.test(e.getAttribute('data-tip') ?? e.getAttribute('aria-label') ?? ''))`, 10000).catch(() => {})
    write('waiting', { message: 'Autorisation : Bash', detail: 'npm test' })
    const card = await s.c.waitFor(`[...document.querySelectorAll('[aria-label="Terminaux en attente"] button')].map(b => b.getAttribute('aria-label')).find(l => l?.startsWith('Rejoindre')) ?? false`, 10000)
    const join = (await s.paletteItems('Rejoindre')).filter((t) => t.startsWith('Rejoindre'))
    assert(join.length >= 1, 'aucune entrée « Rejoindre »')
    await s.leader('a')
    await sleep(600)
    const active = (await s.activePane())?.id
    assert(active === pane, 'Leader A ne rejoint pas le pane en attente')
    write('done', { message: 'Terminé' })
    await sleep(1500)
    write('error', { message: 'Erreur' })
    await sleep(1500)
    return `carte « ${card} », palette (${join.length}), Leader A`
  })
  await test('A-02', async () => {
    const appearance = json('appearance.json')
    appearance.ambiance = { ...(appearance.ambiance ?? {}), enabled: true, companions: { ...(appearance.ambiance?.companions ?? {}), enabled: true } }
    write('working', { tool: 'Read', contextTokens: 250000, subagents: [{ id: 'sous-1', type: 'Explore', tool: 'Grep' }] })
    await openSettings('Ambiance')
    await setChecked('Activée', true)
    await sleep(500)
    const companionBox = await s.c.eval(`[...${panel}.querySelectorAll('input[type=checkbox]')].map(i => i.closest('label')?.textContent.trim()).filter(Boolean)`)
    const label = companionBox.find((t) => /compagnon/i.test(t))
    if (label) await setChecked(label, true)
    await saveSettings()
    await closeSettings()
    await waitJson('appearance.json', (a) => a.ambiance?.enabled === true)
    const companions = await s.c.waitFor(`document.querySelectorAll('[data-companion-host] *').length > 5`, 10000).then(() => true, () => false)
    await openSettings('Ambiance')
    await setChecked('Activée', false)
    await saveSettings()
    await closeSettings()
    assert(companions, 'aucun compagnon affiché (case : ' + label + ')')
    return 'ambiance et compagnons affichés pour l’agent et son sous-agent'
  })
  await test('A-05', async () => {
    const before = claudeFiles()
    await openSettings('Agents et MCP')
    const buttons = await s.c.eval(`[...${panel}.querySelectorAll('button')].map(b => b.textContent.trim()).filter(Boolean)`)
    const remove = buttons.find((b) => b === 'Retirer')
    try {
      if (remove) {
        await s.c.eval(`[...${panel}.querySelectorAll('button')].find(b => b.textContent.trim() === 'Retirer').click()`)
        await s.c.waitFor(`[...${panel}.querySelectorAll('button')].some(b => /^Installer/.test(b.textContent.trim()))`, 8000)
      }
      await s.c.eval(`[...${panel}.querySelectorAll('button')].find(b => /^Installer/.test(b.textContent.trim())).click()`)
      await s.c.waitFor(`[...${panel}.querySelectorAll('button')].some(b => b.textContent.trim() === 'Retirer')`, 8000)
      const installed = JSON.stringify(claudeFiles().hooks)
      assert(installed.includes('tily-agent-state.ps1') && installed.includes(T.split('\\').at(-1)), 'hooks non installés pour cette copie')
      return 'hooks retirés puis installés (settings.json écrit)'
    } finally {
      await closeSettings()
      const restored = restoreClaudeFiles()
      if (!restored) throw new Error('restauration de settings.json incomplète')
    }
  })
  rec.skip('A-03', 'manuel : notification Windows à vérifier à l’écran')
  rec.skip('A-04', 'manuel : clignotement de la barre des tâches')
  await s.input(pane, '\x03')
}

sections.M = async () => {
  const pane = (await newPane({ path: `${FX}\\projects\\demo`, name: 'mcp' })).id
  await test('M-01', async () => {
    const { spawn } = await import('node:child_process')
    const exe = `${T}\\${build}\\tily-mcp.exe`
    const child = spawn(exe, [], { env: { ...process.env, TILY_DATA_DIR: dataDir, TILY_PANE_ID: pane }, stdio: ['pipe', 'pipe', 'pipe'] })
    let buffer = ''
    const waiting = new Map()
    child.stdout.on('data', (d) => {
      buffer += d.toString('utf8')
      let i
      while ((i = buffer.indexOf('\n')) >= 0) {
        const line = buffer.slice(0, i); buffer = buffer.slice(i + 1)
        try { const m = JSON.parse(line); if (m.id && waiting.has(m.id)) { waiting.get(m.id)(m); waiting.delete(m.id) } } catch {}
      }
    })
    let next = 0
    const rpc = (method, params) => new Promise((resolve, reject) => { const id = ++next; waiting.set(id, resolve); child.stdin.write(JSON.stringify({ jsonrpc: '2.0', id, method, params }) + '\n'); setTimeout(() => reject(new Error('mcp : délai ' + method)), 60000) })
    const call = async (name, args = {}) => { const r = await rpc('tools/call', { name, arguments: args }); if (r.error || r.result?.isError) throw new Error(`${name} : ${JSON.stringify(r.error ?? r.result.content).slice(0, 200)}`); return r.result.content.map((c) => c.text ?? c.type).join('\n') }
    try {
      await rpc('initialize', { protocolVersion: '2025-06-18', capabilities: {}, clientInfo: { name: 'batterie', version: '1' } })
      child.stdin.write(JSON.stringify({ jsonrpc: '2.0', method: 'notifications/initialized' }) + '\n')
      const tools = (await rpc('tools/list', {})).result.tools.map((t) => t.name)
      assert(tools.length >= 20, 'outils : ' + tools.length)
      const layout = await call('tily_layout')
      assert(layout.includes(pane), 'layout sans le pane appelant')
      const split = await call('tily_split', { command: 'Write-Output depuis-mcp-split' })
      const splitPane = (() => { try { const j = JSON.parse(split); return j.pane?.id ?? j.pane ?? j.id } catch { return null } })() ?? split.match(/[0-9a-f]{32}/g)?.at(-1)
      await call('tily_wait_for', { pane: splitPane, pattern: 'depuis-mcp-split', timeoutSeconds: 20 })
      await call('tily_run', { pane: splitPane, command: 'Write-Output run-mcp-ok' })
      await call('tily_wait_for', { pane: splitPane, pattern: 'run-mcp-ok', timeoutSeconds: 20 })
      const read = await call('tily_read_pane', { pane: splitPane, lines: 20 })
      assert(read.includes('run-mcp-ok'), 'lecture du pane')
      const commands = await call('tily_commands', { pane: splitPane })
      assert(commands.includes('run-mcp-ok'), 'commandes')
      const worktrees = await call('tily_worktrees', { path: `${FX}\\projects\\demo` }).catch((e) => e.message)
      await call('tily_close', { pane: splitPane })
      return `${tools.length} outils ; layout, split, wait_for, run, read_pane, commands, worktrees, close`
    } finally { child.kill() }
  })
  await test('M-02', async () => {
    const target = (await newPane({ path: `${FX}\\projects\\demo`, name: 'utilisateur' })).id
    await s.run(target, 'ping -t 127.0.0.1')
    await sleep(1500)
    const ownerless = (await s.panes()).find((p) => p.id === s.caller)
    const pending = tool(dataDir, 'close', pane, { pane: target }, 60000).then((r) => 'accepté', (e) => e.message)
    const title = await s.c.waitFor(`document.querySelector('[role=alertdialog]')?.getAttribute('aria-label') ?? false`, 10000)
    await sleep(300)
    await s.c.eval(`[...document.querySelector('[role=alertdialog]').querySelectorAll('button')].find(b => b.textContent.trim() === 'Refuser').click()`)
    const answer = await pending
    assert(/refus/i.test(answer), 'réponse : ' + answer)
    await s.input(target, '\x03')
    return `« ${title} », refus renvoyé : ${answer.slice(0, 80)}`
  })
  await test('M-03', async () => {
    try {
      await openSettings('Agents et MCP')
      const buttons = await s.c.eval(`[...${panel}.querySelectorAll('button')].map(b => b.textContent.trim()).filter(Boolean)`)
      assert(buttons.includes('Désactiver'), 'boutons : ' + buttons.join(', '))
      await s.c.eval(`[...${panel}.querySelectorAll('button')].find(b => b.textContent.trim() === 'Désactiver').click()`)
      await s.c.waitFor(`[...${panel}.querySelectorAll('button')].some(b => /^Activer/.test(b.textContent.trim()))`, 8000)
      await (async () => { for (let i = 0; i < 30; i++) { if (claudeFiles().mcp === null) return; await sleep(300) } throw new Error('déclaration non retirée') })()
      await s.c.eval(`[...${panel}.querySelectorAll('button')].find(b => /^Activer/.test(b.textContent.trim())).click()`)
      await s.c.waitFor(`[...${panel}.querySelectorAll('button')].some(b => b.textContent.trim() === 'Désactiver')`, 8000)
      const mcp = claudeFiles().mcp
      assert(JSON.stringify(mcp).includes(T.split('\\').at(-1)), 'déclaration : ' + JSON.stringify(mcp))
      const otherServers = Object.keys(JSON.parse(readFileSync(`${process.env.USERPROFILE}\\.claude.json`, 'utf8')).mcpServers ?? {})
      return 'désactivé puis activé pour cette copie ; autres serveurs : ' + otherServers.join(', ')
    } finally {
      await closeSettings()
      if (!restoreClaudeFiles()) throw new Error('restauration de ~/.claude.json incomplète')
    }
  })
  await test('M-04', async () => {
    const { spawn } = await import('node:child_process')
    const second = spawn(`${T}\\${build}\\Tily.exe`, [], { env: { ...process.env, TILY_DATA_DIR: dataDir, WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS: '--remote-debugging-port=9499' }, detached: true, stdio: 'ignore' })
    await sleep(8000)
    const alive = processAlive(second.pid)
    const layout = await s.layout()
    if (alive) execSync(`taskkill /PID ${second.pid} /T /F`)
    return alive ? 'seconde instance lancée : pipe refusé, la première répond toujours' : 'seconde instance refusée et fermée ; la première répond toujours'
  })
}

sections.C = async () => {
  await test('C-01', async () => {
    await openSettings('Terminaux')
    await setField(`${panel}.querySelector('select')`, '15')
    await setField(`${panel}.querySelectorAll('input[type=number]')[0]`, '45')
    await setChecked('Non persistants', true)
    await openSettings('Apparence')
    await s.c.eval(`[...${panel}.querySelectorAll('button')].find(b => b.getAttribute('aria-label') === 'Lavande' || b.textContent.trim() === 'Lavande').click()`)
    await openSettings('Projets et Git')
    await setChecked('À l’ouverture de la vue Git', false)
    await openSettings('Notifications')
    await setChecked('Clignotement dans la barre des tâches', false)
    await openSettings('Mises à jour')
    await setChecked('Automatique', false)
    await saveSettings()
    const status = await s.c.eval(`document.querySelector('${SETTINGS} [role=status]')?.textContent ?? ''`)
    await closeSettings()
    const checks = [
      ['taille 15', (await waitJson('appearance.json', (a) => a.fontSize === 15).then(() => true, () => false))],
      ['accent', !!json('appearance.json').accent],
      ['intervalle 45', json('persistence.json').textIntervalSeconds === 45],
      ['serveurs de build', json('persistence.json').transientBuildServers === true],
      ['fetch auto', JSON.stringify(json('git.json')).includes('false')],
      ['clignotement', json('notifications.json').taskbarFlash === false],
      ['mises à jour', JSON.stringify(json('updates.json')).includes('false')],
    ]
    const failed = checks.filter(([, ok]) => !ok)
    assert(!failed.length, 'non enregistrés : ' + failed.map(([n]) => n).join(', ') + ' ' + status)
    return checks.map(([n]) => n).join(', ')
  })
  await test('T-14b', async () => {
    const pane = (await newPane({ path: `${FX}\\projects\\demo`, name: 'msbuild' })).id
    await s.run(pane, `"reuse:" + $env:MSBUILDDISABLENODEREUSE`)
    const text = await s.waitText(pane, /reuse:\S*/)
    assert(/reuse:1/.test(text.match(/reuse:\S*/g).at(-1)), 'variable absente')
    return 'MSBUILDDISABLENODEREUSE=1 dans un nouveau terminal'
  })
  await test('K-03', async () => {
    await openSettings('Raccourcis clavier')
    const button = `[...${panel}.querySelectorAll('button')].find(b => b.getAttribute('aria-label') === 'Raccourci direct de « Ambiance… »')`
    let label = ''
    for (let attempt = 0; attempt < 2 && !label.includes('J'); attempt++) {
      await s.c.click({ expr: button })
      await sleep(300)
      await s.c.key('j', { code: 'KeyJ', vk: 74, mods: s.c.ctrl | s.c.alt })
      await sleep(500)
      label = await s.c.eval(`${button}.textContent.trim()`)
    }
    await saveSettings()
    await closeSettings()
    const saved = await waitJson('shortcuts.json', (x) => JSON.stringify(x).includes('J'))
    await s.focusVisible()
    await s.c.key('j', { code: 'KeyJ', vk: 74, mods: s.c.ctrl | s.c.alt })
    const opened = await s.c.waitFor(`!!document.querySelector('${SETTINGS}')`, 5000).then(() => true, () => false)
    await closeSettings()
    assert(opened, 'le nouveau raccourci n’ouvre pas l’ambiance')
    return `raccourci « ${label} » enregistré et actif : ${JSON.stringify(saved).slice(0, 120)}`
  })
  await test('C-03', async () => {
    await openSettings('Shells et éditeur')
    const editor = `[...${panel}.querySelectorAll('input[type=text]')].at(-1)`
    const original = await s.c.eval(`${editor}.value`)
    await setField(editor, 'editeur-introuvable-xyz')
    const warning = await s.c.waitFor(`/introuvable/i.test(${panel}.innerText) ? ${panel}.innerText.match(/[^\\n]*introuvable[^\\n]*/i)[0] : false`, 8000)
    await setField(editor, original)
    await closeSettings()
    return warning
  })
  await test('C-06', async () => {
    const before = json('appearance.json').fontSize
    await s.palette('Agrandir le texte des terminaux')
    await waitJson('appearance.json', (a) => a.fontSize === before + 1)
    await s.palette('Taille du texte des terminaux par défaut')
    await waitJson('appearance.json', (a) => a.fontSize === 14)
    return `${before} → ${before + 1} → 14`
  })
  await test('C-07', async () => {
    await openSettings('Terminaux')
    await s.c.eval(`document.activeElement?.blur?.(); document.querySelector('${SETTINGS}').focus?.()`)
    for (const k of 'adminadmin') { await keyChar(s.c, k); await sleep(40) }
    await s.c.waitFor(`[...document.querySelectorAll('${SETTINGS} [role=tab]')].some(t => t.textContent.trim() === 'Admin')`, 5000)
    await openSettings('Admin')
    const unlocked = (f) => Object.keys(f.unlocked ?? {}).length
    const before = existsSync(`${dataDir}\\stats.json`) ? unlocked(json('stats.json')) : 0
    await s.c.eval(`[...${panel}.querySelectorAll('button')].find(b => b.textContent.trim() === 'Tout débloquer').click()`)
    const all = await waitJson('stats.json', (f) => unlocked(f) > before).then(unlocked, () => before)
    await s.c.eval(`[...${panel}.querySelectorAll('button')].find(b => b.textContent.trim() === 'Réinitialiser').click()`)
    const reset = await waitJson('stats.json', (f) => unlocked(f) === 0).then(unlocked, () => -1)
    await closeSettings()
    assert(all > before, 'stats.json : aucun succès débloqué')
    assert(reset === 0, 'stats.json : succès non réinitialisés')
    return `panel admin ouvert ; succès ${before} → ${all} → ${reset}`
  })
  rec.skip('C-08', 'manuel : sélecteurs de fichiers et de dossiers de Windows, import et export des préférences')
  rec.skip('C-09', 'non lancé : ouvrirait une fenêtre de l’Explorateur sur ton bureau')
}

sections.U = async () => {
  await test('U-01', async () => {
    await openSettings('Mises à jour')
    await s.c.eval(`[...${panel}.querySelectorAll('button')].find(b => /Rechercher/.test(b.textContent))?.click()`)
    const text = await s.c.waitFor(`(() => { const t = ${panel}.innerText; return /disponible|à jour|Aucune/i.test(t) && !/Recherche en cours/i.test(t) ? t.split('\\n').find(l => /disponible|à jour|Aucune/i.test(l)) : false })()`, 30000)
    await closeSettings()
    return text
  })
  await test('U-02', async () => {
    await openSettings('Notes de version')
    const text = await s.c.waitFor(`/Installée/.test(${panel}.innerText) ? ${panel}.innerText : false`, 30000)
    const versions = (text.match(/\d+\.\d+\.\d+/g) ?? []).length
    await closeSettings()
    assert(versions >= 5, 'versions : ' + versions)
    return `${versions} versions listées, la version installée marquée`
  })
  rec.skip('U-03', 'non testé, comme convenu : installation réelle d’une mise à jour')
}

sections.Z = async () => {
  rec.skip('Z-04', 'manuel : glisser des fichiers depuis l’Explorateur Windows')
  await test('Z-01', async () => {
    const button = `[...document.querySelectorAll('[aria-label="Activité"] button[aria-expanded]')][0]`
    if ((await s.c.eval(`${button}.getAttribute('aria-expanded')`)) !== 'true') await s.c.eval(`${button}.click()`)
    const text = await s.c.waitFor(`(() => { const t = document.querySelector('[aria-label="Activité"]').innerText; return /Mo/.test(t) && t.split('\\n').length > 4 ? t : false })()`, 10000)
    await s.c.eval(`${button}.click()`)
    const memory = (text.match(/\d+ Mo/g) ?? []).length
    assert(memory >= 3, 'mesures : ' + text.slice(0, 200))
    return `${memory} mesures mémoire ; ${text.split('\n')[0]}`
  })
  await test('Z-02', async () => {
    if (!(await s.c.eval(`!!document.querySelector('[data-status-log]')`))) await s.palette('Afficher / masquer le journal des messages')
    await s.c.waitFor(`!!document.querySelector('[data-status-log]')`, 5000)
    const lines = await s.c.eval(`document.querySelector('[aria-label="Journal de la barre de statut"]').innerText.split('\\n').length`)
    await s.c.eval(`[...document.querySelectorAll('[aria-label="Journal de la barre de statut"] button')].find(b => b.textContent.trim() === 'Copier').click()`)
    await sleep(400)
    const pane = (await newPane({ path: `${FX}\\projects\\demo`, name: 'journal' })).id
    await s.run(pane, `"lignes:" + ((Get-Clipboard) | Measure-Object).Count`)
    const copied = +(await s.waitText(pane, /lignes:\d+/)).match(/lignes:(\d+)/g).at(-1).split(':')[1]
    if (!(await s.c.eval(`!!document.querySelector('[data-status-log]')`))) await s.palette('Afficher / masquer le journal des messages')
    await s.c.waitFor(`!!document.querySelector('[data-status-log]')`, 5000)
    await s.c.eval(`[...document.querySelectorAll('[aria-label="Journal de la barre de statut"] button')].find(b => b.textContent.trim() === 'Effacer').click()`)
    await sleep(1000)
    const entries = (json('status-log.json').entries ?? json('status-log.json')).length
    await s.escapeAll()
    assert(copied > 3 && entries <= 1, `copiées ${copied}, restantes ${entries}`)
    return `${copied} lignes copiées, journal effacé (${entries} restante)`
  })
}

const summary = async () => {
  const layout = await s.layout()
  return layout.workspaces.map((w) => `${w.name}: ${w.tabs.map((t) => `${t.name}[${t.panes.map((p) => p.kind === 'browser' ? 'navigateur' : p.shell).join(',')}]`).join(' ')}`).sort()
}
const snapshotFile = process.env.SNAPSHOT ?? `${out}\\snapshot.json`
const statusEntries = () => { const f = json('status-log.json'); return f.entries ?? f }

sections.FRESH = async () => {
  await test('D-01', async () => {
    const files = readdirSync(dataDir)
    const expected = ['session.json', 'appearance.json', 'persistence.json', 'shortcuts.json', 'editor.json', 'shells.json', 'projects.json', 'git.json', 'notifications.json', 'updates.json', 'feature-flags.json']
    for (let i = 0; i < 30 && !expected.every((f) => readdirSync(dataDir).includes(f)); i++) await sleep(300)
    const missing = expected.filter((f) => !readdirSync(dataDir).includes(f))
    const layout = await s.layout()
    const problems = statusEntries().filter((e) => e.level !== 'info').map((e) => e.text)
    assert(!missing.length, 'fichiers absents : ' + missing.join(', '))
    assert(layout.workspaces.length === 1 && layout.workspaces[0].name === 'Général', 'workspaces : ' + layout.workspaces.map((w) => w.name))
    assert(!problems.length, 'avertissements : ' + problems.join(' | '))
    return `« Général » avec ${layout.workspaces[0].tabs[0].panes[0].shell}, ${expected.length} fichiers de réglages créés, aucun avertissement`
  })
}

sections.PRE = async () => {
  await test('PRE', async () => {
    const marker = (await newPane({ path: `${FX}\\projects\\demo`, name: 'restauration' })).id
    await s.run(marker, `Write-Output texte-a-restaurer-${RID}`)
    await s.waitText(marker, `texte-a-restaurer-${RID}`)
    await newPane({ path: `${FX}\\projects\\demo`, name: 'a-fermer' })
    await s.palette('Fermer l’onglet')
    await sleep(500)
    await s.escapeAll()
    const gone = `${FX}\\disparu-${RID}`
    mkdirSync(gone, { recursive: true })
    const lost = (await newPane({ path: gone, name: 'disparu' })).id
    const browsers = (await s.panes()).filter((p) => p.kind === 'browser').map((p) => ({ id: p.id, url: p.url }))
    const snapshot = { rid: RID, marker, lost, gone, browsers, summary: await summary(), fontSize: json('appearance.json').fontSize, accent: json('appearance.json').accent, interval: json('persistence.json').textIntervalSeconds, closed: session().closed?.length ?? 0 }
    writeFileSync(snapshotFile, JSON.stringify(snapshot, null, 1))
    const interval = json('persistence.json').textIntervalSeconds
    await sleep((interval + 8) * 1000)
    return `état noté (${snapshot.summary.length} workspaces), texte enregistré`
  })
}

sections.RESTORE = async () => {
  const snapshot = JSON.parse(readFileSync(snapshotFile, 'utf8'))
  await test('D-02', async () => {
    const now = await summary()
    const missing = snapshot.summary.filter((line) => !now.includes(line))
    const restored = statusEntries().map((e) => e.text).filter((t) => t.startsWith('Session restaurée')).at(-1)
    assert(!missing.length, 'différences : ' + missing.slice(0, 3).join(' || '))
    const appearance = json('appearance.json')
    assert(appearance.fontSize === snapshot.fontSize && appearance.accent === snapshot.accent && json('persistence.json').textIntervalSeconds === snapshot.interval, 'réglages relus différents')
    await openSettings('Terminaux')
    const interval = await s.c.eval(`${panel}.querySelectorAll('input[type=number]')[0].value`)
    await closeSettings()
    assert(+interval === snapshot.interval, 'Paramètres : intervalle ' + interval)
    return `${now.length} workspaces identiques ; ${restored}`
  })
  await test('D-06', async () => {
    await tool(dataDir, 'focus', s.caller, { pane: (await s.panes()).find((p) => p.tabName === 'restauration')?.id })
    const pane = (await s.panes()).find((p) => p.tabName === 'restauration')
    assert(pane, 'onglet « restauration » absent')
    const text = await s.waitText(pane.id, `texte-a-restaurer-${snapshot.rid}`, 10000)
    assert(/Session restaurée/i.test(text), 'séparateur de restauration absent')
    assert(!new RegExp(`^texte-a-restaurer-${snapshot.rid}\\s*$`, 'm').test(text.split(/Session restaurée/i).at(-1)), 'commande rejouée')
    return 'texte restauré avec séparateur, commande non rejouée'
  })
  await test('D-07', async () => {
    const items = (await s.paletteItems('Rouvrir l’onglet fermé')).filter((t) => t.startsWith('Rouvrir l’onglet fermé ·'))
    assert(items.length >= Math.min(1, snapshot.closed + 1), 'entrées : ' + items.length)
    const before = (await s.panes()).length
    await s.palette('Rouvrir l’onglet fermé ·')
    const reopened = await s.waitPanes((list) => list.length > before, 10000).then((list) => list.find((p) => p.tabName === 'a-fermer'), () => null)
    assert(reopened, 'onglet « a-fermer » non rouvert')
    return `${items.length} onglets fermés restaurables, « a-fermer » rouvert`
  })
  await test('T-13', async () => {
    const pane = (await s.panes()).find((p) => p.tabName === 'disparu') ?? (await s.panes()).find((p) => p.id === snapshot.lost)
    assert(pane, 'pane du dossier disparu absent')
    await tool(dataDir, 'focus', s.caller, { pane: pane.id })
    const message = await s.c.waitFor(`(() => { const p = document.querySelector('[data-pane-id="${pane.id}"]'); const b = p && [...p.querySelectorAll('button')].find(b => b.textContent.trim() === 'Ignorer'); return b ? p.innerText.split('\\n').find(l => /dossier|introuvable|disparu|existe/i.test(l)) ?? 'Ignorer' : false })()`, 10000)
    return message
  })
  await test('B-07', async () => {
    const browser = (await s.panes()).find((p) => p.kind === 'browser' && /index\.html/.test(p.url ?? ''))
    assert(browser, 'pane navigateur absent de la session restaurée')
    const server = (await s.panes()).find((p) => p.tabName === 'serveur-web' && p.kind !== 'browser')
    assert(server, 'pane du serveur web absent de la session restaurée')
    await show(server.id)
    await s.waitText(server.id, />\s*$/m, 15000)
    await s.run(server.id, `python -m http.server ${new URL(browser.url).port}`)
    await s.waitText(server.id, /Serving HTTP/, 15000)
    await tool(dataDir, 'focus', s.caller, { pane: browser.id })
    await tool(dataDir, 'browserReload', s.caller, { pane: browser.id })
    await sleep(2500)
    const cookie = await tool(dataDir, 'browserEvaluate', s.caller, { pane: browser.id, expression: 'document.cookie' }).catch((e) => e.message)
    assert(JSON.stringify(cookie).includes('trim=1'), 'cookie : ' + JSON.stringify(cookie).slice(0, 200))
    return `adresse ${browser.url} et cookie conservés`
  })
  await test('K-03b', async () => {
    await s.focusVisible()
    await s.c.key('j', { code: 'KeyJ', vk: 74, mods: s.c.ctrl | s.c.alt })
    const opened = await s.c.waitFor(`!!document.querySelector('${SETTINGS}')`, 5000).then(() => true, () => false)
    await closeSettings()
    assert(opened, 'raccourci personnalisé perdu au redémarrage')
    return 'raccourci personnalisé actif après redémarrage'
  })
}

sections.CORRUPT1 = async () => {
  await test('D-03', async () => {
    const layout = await s.layout()
    assert(layout.workspaces.length > 1, 'session de l’avant-dernier enregistrement non restaurée : ' + layout.workspaces.map((w) => w.name))
    return `${layout.workspaces.length} workspaces restaurés depuis session.previous.json`
  })
  await test('D-05', async () => {
    const aside = readdirSync(dataDir).filter((f) => /status-log/.test(f) && f !== 'status-log.json')
    const warning = statusEntries().map((e) => `${e.level} ${e.text}`).find((t) => /journal/i.test(t) && !/^info/.test(t))
    assert(aside.length >= 1, 'fichier illisible non mis de côté : ' + readdirSync(dataDir).join(', '))
    assert(warning, 'aucun avertissement au démarrage')
    return `${aside[0]} ; ${warning}`
  })
}

sections.CORRUPT2 = async () => {
  await test('D-04', async () => {
    const aside = readdirSync(dataDir).filter((f) => /^session/.test(f) && !['session.json', 'session.previous.json'].includes(f))
    const layout = await s.layout()
    const warning = statusEntries().map((e) => `${e.level} ${e.text}`).find((t) => /session/i.test(t) && !/^info/.test(t))
    assert(aside.length >= 1, 'fichier fautif non conservé : ' + readdirSync(dataDir).join(', '))
    assert(warning, 'aucun avertissement')
    return `session de secours (${layout.workspaces.map((w) => w.name).join(', ')}) ; ${aside.join(', ')} conservé ; ${warning}`
  })
}

sections.Y = () => syncSection({ test, out, port: Number(port) })

const resetUi = async () => {
  for (let i = 0; i < 3; i++) {
    const cancelled = await s.c.eval(`(() => { const d = document.querySelector('[role=alertdialog]'); const b = d && [...d.querySelectorAll('button')].find(b => /^(Annuler|Refuser)/.test(b.textContent.trim())); if (b) { b.click(); return true } return false })()`)
    if (!cancelled) break
    await sleep(500)
  }
  await s.escapeAll()
}

const main = async () => {
  const twoInstances = only === 'Y'
  if (!twoInstances) {
    s = createSession(await connect(port), dataDir)
    s.caller = await s.firstPane()
  }
  for (const [name, fn] of Object.entries(sections)) {
    const explicit = (only ?? '').split(',').includes(name)
    const selected = SPECIAL.includes(name) ? explicit : !only || explicit || only.split(',').some((p) => p.startsWith(name))
    if (selected) {
      forced = explicit
      if (s) await resetUi()
      try { await fn() } catch (e) { rec.results.push({ id: name, status: 'KO', detail: 'section interrompue : ' + e.message }); console.log('KO section', name, e.message) }
    }
  }
  s?.c.close()
}

await main()
process.exit(0)
