import { readCookie } from './cookies'
import { cn } from './utils'

describe('readCookie', () => {
  it('reads and decodes a cookie among others', () => {
    expect(readCookie('XSRF-TOKEN', 'a=1; XSRF-TOKEN=x%2By; b=2')).toBe('x+y')
  })

  it('returns undefined when missing or only a prefix matches', () => {
    expect(readCookie('XSRF-TOKEN', 'XSRF-TOKEN2=1')).toBeUndefined()
  })
})

describe('cn', () => {
  it('merges conflicting Tailwind classes', () => {
    expect(cn('px-2', 'px-4', { hidden: false })).toBe('px-4')
  })
})
