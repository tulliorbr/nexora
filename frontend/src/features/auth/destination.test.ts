import { postLoginDestination } from './destination'

const acme = { id: 'org-1', slug: 'acme' }
const beta = { id: 'org-2', slug: 'beta' }

describe('postLoginDestination (AUTH-003.FR-08, AC-07, AC-08)', () => {
  it('prefers a valid local returnUrl', () => {
    expect(
      postLoginDestination({
        returnUrl: '/o/beta/teams',
        organizations: [acme],
        lastActiveOrganizationId: null,
      }),
    ).toBe('/o/beta/teams')
  })

  it.each(['https://malicioso.com', '//malicioso.com'])('ignores the external returnUrl %s', (returnUrl) => {
    expect(postLoginDestination({ returnUrl, organizations: [], lastActiveOrganizationId: null })).toBe(
      '/onboarding',
    )
  })

  it('goes to the last used organization when the membership is still active', () => {
    expect(postLoginDestination({ organizations: [acme, beta], lastActiveOrganizationId: 'org-2' })).toBe(
      '/o/beta',
    )
  })

  it('goes to the selector with 2+ organizations and no valid last one', () => {
    expect(
      postLoginDestination({ organizations: [acme, beta], lastActiveOrganizationId: 'org-removed' }),
    ).toBe('/orgs')
  })

  it('goes to the only organization', () => {
    expect(postLoginDestination({ organizations: [acme], lastActiveOrganizationId: null })).toBe('/o/acme')
  })

  it('goes to onboarding without organizations', () => {
    expect(postLoginDestination({ organizations: [], lastActiveOrganizationId: null })).toBe('/onboarding')
  })
})
