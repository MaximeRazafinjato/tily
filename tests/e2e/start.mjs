import { writeFileSync } from 'node:fs'
import { launch, T } from './helpers.mjs'

const [build, port, dataDir] = process.argv.slice(2)
const { c, pid, startMs } = await launch(build, port, dataDir)
writeFileSync(`${T}\\pid-${build}`, String(pid))
console.log(JSON.stringify({ pid, startMs }))
c.close()
process.exit(0)
