import { assert, sleep } from './helpers.mjs'
import { allPanesOf, dialogSelector, MERGE_MODE, panesOf, PREVIEW, REINSTATE, REPLACE_MODE, workspaceNamed } from './syncDriver.mjs'

const UP_TO_DATE = 'Ce PC est déjà à jour avec le Drive.'
const LONG_PROGRAM = 'ping -n 900 127.0.0.1 > $null'

const checkedMode = (instance, title) =>
  instance.c.eval(`[...document.querySelector(${JSON.stringify(dialogSelector(title))}).querySelectorAll('label')].find(l => l.querySelector('input[type=radio]')?.checked)?.textContent ?? null`)

const dialogText = (instance, title) => instance.c.eval(`document.querySelector(${JSON.stringify(dialogSelector(title))}).innerText`)

const firstPaneOf = (session, name) => panesOf(workspaceNamed(session, name).tabs[0])[0].id

const startProgram = async (instance, pane) => {
  await instance.s.focusPane(pane)
  await sleep(1500)
  await instance.s.run(pane, LONG_PROGRAM)
  await sleep(2000)
}

const runningCount = (text) => Number(text.match(/(\d+) panes? (?:a|ont) un programme en cours/)?.[1] ?? 0)

const mergeChoice = (ctx) => ctx.test('Y-14', async () => {
  const { a, b, rid, out } = ctx
  const delta = `Delta-${rid}`
  const kappa = `Kappa-${rid}`
  await b.s.escapeAll()
  await b.palette('Nouveau workspace', kappa)
  const withKappa = await b.waitSession((session) => !!workspaceNamed(session, kappa))
  const keptWorkspace = workspaceNamed(withKappa, kappa).id
  const keptPane = firstPaneOf(withKappa, kappa)
  await startProgram(b, keptPane)
  await b.s.escapeAll()
  await b.palette('Nouveau workspace', delta)
  const replacedPane = firstPaneOf(await b.waitSession((session) => !!workspaceNamed(session, delta)), delta)
  await startProgram(b, replacedPane)
  await a.s.escapeAll()
  await a.palette('Nouveau workspace', delta)
  await a.waitSession((session) => !!workspaceNamed(session, delta))
  await a.send()
  await b.receive()
  const merged = await b.dialog(PREVIEW, 40000)
  assert((await checkedMode(b, PREVIEW))?.startsWith(MERGE_MODE), 'mode par défaut autre que l’ajout : ' + (await checkedMode(b, PREVIEW)))
  assert(merged.includes('Remplacés par la version reçue') && merged.includes(delta), 'workspace homonyme absent des remplacés : ' + merged.slice(0, 600))
  assert(runningCount(merged) === 1, 'ajout : seul le programme du workspace remplacé devrait être arrêté : ' + merged.slice(0, 800))
  await b.c.shot(`${out}\\Y-14-apercu-ajout.png`)
  await b.chooseMode(REPLACE_MODE)
  await sleep(400)
  const replaced = await dialogText(b, PREVIEW)
  assert(runningCount(replaced) >= 2, 'remplacement : les deux programmes devraient être arrêtés : ' + replaced.slice(0, 800))
  await b.c.shot(`${out}\\Y-14-apercu-remplacement.png`)
  await b.chooseMode(MERGE_MODE)
  const applied = await b.count('sync.applied')
  await sleep(900)
  await b.clickButton('Appliquer', dialogSelector(PREVIEW))
  await b.c.waitFor(`[...document.querySelectorAll('[role=alertdialog] button')].some(b => b.textContent.trim() === 'Arrêter et appliquer')`, 5000)
  const confirmation = await b.c.eval(`document.querySelector('[role=alertdialog]').innerText`)
  await b.c.shot(`${out}\\Y-14-confirmation-ajout.png`)
  await b.clickButton('Arrêter et appliquer', '[role=alertdialog]')
  await b.c.waitFor(`window.__e2eSync.filter(m => m.type === 'sync.applied').length > ${applied}`, 40000)
  const after = await b.waitSession((session) => !allPanesOf(session).some((pane) => pane.id === replacedPane))
  const names = after.workspaces.map((workspace) => workspace.name)
  assert(names.filter((name) => name === delta).length === 1, 'workspace homonyme non remplacé : ' + names.join(', '))
  assert(after.workspaces.some((workspace) => workspace.id === keptWorkspace) && allPanesOf(after).some((pane) => pane.id === keptPane), 'workspace local gardé recréé : ' + names.join(', '))
  assert(!b.syncJson().quarantine.workspaces.includes(keptWorkspace), 'workspace gardé mis en quarantaine')
  await b.s.escapeAll()
  await b.c.shot(`${out}\\Y-14-apres-ajout.png`)
  await b.s.input(keptPane, '\x03')
  b.s.caller = keptPane
  return `aperçu en ajout par défaut (1 programme arrêté) puis en remplacement (${runningCount(replaced)}), ajout appliqué : ${names.join(', ')} ; confirmation : ${confirmation.replace(/\s+/g, ' ').slice(0, 160)}`
})

const reinstate = (ctx) => ctx.test('Y-15', async () => {
  const { a, out } = ctx
  const sent = a.session().workspaces.map((workspace) => workspace.name)
  for (let index = 0; index < sent.length; index++) {
    await a.s.escapeAll()
    await a.s.palette('Fermer le workspace')
    await a.confirmLast(2000)
    await sleep(600)
  }
  await a.waitSession((session) => session.workspaces.length === 0)
  await a.c.shot(`${out}\\Y-15-workspaces-fermes.png`)
  await a.receive()
  const text = await a.dialog(REINSTATE, 40000)
  assert(text.includes('Le Drive n’a rien de plus récent'), 'aperçu sans explication de la remise : ' + text.slice(0, 400))
  assert((await checkedMode(a, REINSTATE)) === null, 'choix proposé alors qu’aucun workspace local ne reste')
  await a.c.shot(`${out}\\Y-15-remettre-drive.png`)
  await a.applyPreview({ title: REINSTATE })
  const restored = await a.waitSession((session) => sent.every((name) => !!workspaceNamed(session, name)))
  const applied = await a.count('sync.applied')
  await a.receive()
  const done = await a.waitMessage('sync.applied', (message) => message.message === UP_TO_DATE, 30000)
  assert((await a.count('sync.applied')) === applied + 1 && done.categories.length === 0, 'récupération suivante inattendue')
  await a.c.waitFor(`document.body.innerText.includes(${JSON.stringify(UP_TO_DATE)})`, 5000)
  await a.c.shot(`${out}\\Y-15-deja-a-jour.png`)
  await a.s.escapeAll()
  await a.palette('Nouveau workspace', `Local-${ctx.rid}`)
  a.s.caller = firstPaneOf(await a.waitSession((session) => !!workspaceNamed(session, `Local-${ctx.rid}`)), `Local-${ctx.rid}`)
  return `workspaces fermés, « ${REINSTATE} » remet ${restored.workspaces.map((workspace) => workspace.name).join(', ')}, puis « ${UP_TO_DATE} »`
})

export async function mergeScenarios(ctx) {
  await mergeChoice(ctx)
  await reinstate(ctx)
}
