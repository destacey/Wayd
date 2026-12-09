import { describe, expect, it } from 'vitest'
import { hstsHeader, responseSecurityHeaders, sharedSecurityHeaders } from '../../security-headers.mjs'

describe('responseSecurityHeaders', () => {
  it('sends the shared headers and a one-day HSTS in production', () => {
    const headers = responseSecurityHeaders('production')[0]?.headers

    expect(headers).toEqual([...sharedSecurityHeaders, hstsHeader])
    expect(hstsHeader).toEqual({ key: 'Strict-Transport-Security', value: 'max-age=86400' })
  })

  it('leaves HSTS off outside production', () => {
    const headers = responseSecurityHeaders('development')[0]?.headers

    expect(headers).toEqual(sharedSecurityHeaders)
    expect(headers?.map((header) => header.key)).not.toContain('Strict-Transport-Security')
  })
})
