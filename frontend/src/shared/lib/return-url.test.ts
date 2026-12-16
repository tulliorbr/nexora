import { safeReturnUrl } from './return-url'

describe('safeReturnUrl (AUTH-003.AC-07)', () => {
  it.each([
    ['/o/acme/members', '/o/acme/members'],
    ['/o/acme?tab=teams#top', '/o/acme?tab=teams#top'],
    ['/', '/'],
  ])('accepts the local path %s', (input, expected) => {
    expect(safeReturnUrl(input)).toBe(expected)
  })

  it.each([
    'https://malicioso.com',
    '//malicioso.com',
    '/\\malicioso.com',
    '\\\\malicioso.com',
    'javascript:alert(1)',
    'o/acme',
    '/\tmalicioso',
    '',
    undefined,
    42,
  ])('rejects %s', (input) => {
    expect(safeReturnUrl(input)).toBeUndefined()
  })
})
