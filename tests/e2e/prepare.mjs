import { mkdirSync, writeFileSync, rmSync, existsSync, copyFileSync, realpathSync } from 'node:fs'
import { T as SHORT_T, HERE } from './helpers.mjs'

const T = realpathSync.native(SHORT_T)
const [dataName, fxName] = process.argv.slice(2)
const data = `${T}\\${dataName}`
const fx = `${T}\\${fxName}`
if (existsSync(data)) rmSync(data, { recursive: true, force: true })
mkdirSync(data, { recursive: true })
copyFileSync(`${HERE}\\editor.cmd`, `${fx}\\editor.cmd`)
writeFileSync(`${data}\\editor.json`, JSON.stringify({ command: `${fx}\\editor.cmd` }, null, 2))
writeFileSync(`${data}\\projects.json`, JSON.stringify({ root: `${fx}\\projects`, worktrees: { folder: '', defaultBase: 'develop' }, additionalRoots: [] }, null, 2))
console.log(data)
