import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { createSerwistRoute } from '@serwist/turbopack'

// The build ID keeps the precache revision stable across cold starts; with no
// build (development) each start gets a new one.
let revision: string
try {
  revision = readFileSync(
    join(process.cwd(), '.next', 'BUILD_ID'),
    'utf-8',
  ).trim()
} catch {
  revision = crypto.randomUUID()
}

export const { dynamic, dynamicParams, revalidate, generateStaticParams, GET } =
  createSerwistRoute({
    additionalPrecacheEntries: [{ url: '/', revision }],
    swSrc: 'src/app/sw.ts',
    useNativeEsbuild: true,
  })

