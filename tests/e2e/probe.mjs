import { connect, tool } from './lib.mjs'
const [port, action, ...rest] = process.argv.slice(2)
const dataDir = process.env.DATA
if (action === 'eval') { const c = await connect(port); console.log(JSON.stringify(await c.eval(rest.join(' ')), null, 1)); c.close() }
else if (action === 'shot') { const c = await connect(port); await c.shot(rest[0]); c.close(); console.log(rest[0]) }
else if (action === 'tool') { console.log(JSON.stringify(await tool(dataDir, rest[0], rest[1] || null, JSON.parse(rest[2] ?? '{}')), null, 1)) }
process.exit(0)
