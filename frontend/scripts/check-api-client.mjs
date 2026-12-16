// NFR-MNT-04 / ADR-010: fails when src/shared/api/schema.d.ts is out of date with contracts/openapi.json.
import { execFileSync } from 'node:child_process'
import { mkdtempSync, readFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import path from 'node:path'

const root = path.resolve(import.meta.dirname, '..')
const committed = path.join(root, 'src/shared/api/schema.d.ts')
const generated = path.join(mkdtempSync(path.join(tmpdir(), 'nexora-api-')), 'schema.d.ts')
const cli = path.join(root, 'node_modules/openapi-typescript/bin/cli.js')

// Relative input path: the CLI treats absolute Windows paths (C:\...) as URLs.
execFileSync(process.execPath, [cli, '../contracts/openapi.json', '-o', generated], {
  cwd: root,
  stdio: 'ignore',
})

const normalize = (s) => s.replace(/\r\n/g, '\n')
if (normalize(readFileSync(committed, 'utf8')) !== normalize(readFileSync(generated, 'utf8'))) {
  console.error('API client is out of date. Run: npm run api:generate')
  process.exit(1)
}
console.log('API client matches contracts/openapi.json')
