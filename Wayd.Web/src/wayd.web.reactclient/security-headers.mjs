// Headers on every response. The Content-Security-Policy and X-Frame-Options vary by page
// and carry a per-request nonce, so src/proxy.ts sets those.
export const sharedSecurityHeaders = [
  { key: 'X-Content-Type-Options', value: 'nosniff' },
  { key: 'Referrer-Policy', value: 'strict-origin-when-cross-origin' },
  {
    key: 'Permissions-Policy',
    value: 'camera=(), microphone=(), geolocation=(), payment=()',
  },
]

// One day, and not includeSubDomains: a browser that has seen this refuses plain HTTP to the
// host for max-age, and it cannot be recalled. Raise it (and add includeSubDomains) only after
// the hostname has been served over HTTPS alone. Container Apps ingress does not send this.
export const hstsHeader = {
  key: 'Strict-Transport-Security',
  value: 'max-age=86400',
}

export function responseSecurityHeaders(nodeEnv = process.env.NODE_ENV) {
  const headers =
    nodeEnv === 'production' ? [...sharedSecurityHeaders, hstsHeader] : sharedSecurityHeaders

  return [{ source: '/:path*', headers }]
}
