import { withSerwist } from '@serwist/turbopack'
import { responseSecurityHeaders } from './security-headers.mjs'

/**
 * @type {import('next').NextConfig}
 */
const nextConfig = {
  output: 'standalone',
  reactCompiler: true,
  // Loaded from node_modules rather than bundled: the auto-instrumentations pull in
  // systeminformation (via the host-metrics instrumentation), whose platform-specific
  // binary lookups Turbopack cannot resolve, and instrumentations patch modules by
  // hooking require, which only works on unbundled packages.
  serverExternalPackages: [
    '@opentelemetry/api',
    '@opentelemetry/sdk-node',
    '@opentelemetry/sdk-trace',
    '@opentelemetry/auto-instrumentations-node',
  ],
  // @opentelemetry/instrumentation-http loads forwarded-parse through a
  // createRequire wrapper that output tracing cannot follow, so the standalone
  // build leaves it out and the server crashes loading instrumentation.
  outputFileTracingIncludes: {
    '/*': ['./node_modules/forwarded-parse/**/*'],
  },
  // In a route's trace a pattern matches anywhere in a file's path, not from
  // the project root, so it must not also match inside node_modules: `./src/**`
  // would strip every package's src/ folder.
  outputFileTracingExcludes: {
    // '*' covers every route and the server trace. The server runs on glibc
    // (node:*-slim), but npm installs sharp's musl build alongside it and the
    // server trace copies both.
    '*': ['./node_modules/@img/*linuxmusl*/**'],
  },
  experimental: {
    // Puts the server span's traceparent into the document so browser API
    // calls can continue that trace. Client navigations use the traceresponse
    // header instead; the meta tag is the full page load.
    clientTraceMetadata: ['traceparent', 'tracestate'],
    optimizePackageImports: ['antd', '@ant-design/icons', '@ant-design/charts'],
    // typescript-eslint has no TS 7 support yet (typescript-eslint#10940), so
    // `typescript` is aliased to @typescript/typescript6 and the real TS 7
    // compiler is installed as @typescript/native (see package.json).
    //
    // Next's default CLI type-check shells out to `bin.tsc` of whatever the
    // `typescript` package resolves to, and the alias publishes `bin.tsc6`
    // instead — so that lookup fails. Using the JS compiler API keeps Next's
    // build-time type checking enabled, since the alias does provide it.
    useTypeScriptCli: false,
  },
  poweredByHeader: false,
  // Every response, assets included. HSTS is added only for a production build.
  async headers() {
    return responseSecurityHeaders()
  },
  async redirects() {
    return [
      // Where password managers send a user to change a saved password
      // (W3C "A Well-Known URL for Changing Passwords"). The spec asks for a
      // temporary redirect, so the destination can move without browsers
      // caching the old one.
      {
        source: '/.well-known/change-password',
        destination: '/account/profile',
        permanent: false,
      },
      // Sprint URLs from before the pages moved under /work, still in bookmarks and shared links.
      {
        source: '/planning/sprints',
        destination: '/work/sprints',
        permanent: true,
      },
      {
        source: '/planning/sprints/:key',
        destination: '/work/sprints/:key',
        permanent: true,
      },
      // The in-app docs page for the report once named the Allocation Report.
      {
        source: '/docs/user-guide/work-management/allocation-report',
        destination:
          '/docs/user-guide/work-management/work-distribution-report',
        permanent: true,
      },
      // Bookmarks to the removed Work Statuses page.
      {
        source: '/settings/work-management/work-statuses',
        destination: '/settings/work-management/work-processes',
        permanent: true,
      },
      // Bookmarks to settings pages from before they moved to the group of the area they are about.
      {
        source: '/settings/system/sprint-metrics',
        destination: '/settings/work-management/sprint-metrics',
        permanent: true,
      },
      {
        source: '/settings/organization/kpi-categories',
        destination: '/settings/system/kpi-categories',
        permanent: true,
      },
    ]
  },
}

export default withSerwist(nextConfig)
