import axe from 'axe-core'

/** NFR-A11Y-01: returns serious/critical axe violations (rules needing a real layout engine are disabled). */
export async function seriousA11yViolations(container: Element) {
  const results = await axe.run(container, {
    rules: { 'color-contrast': { enabled: false }, region: { enabled: false } },
  })
  return results.violations
    .filter((v) => v.impact === 'serious' || v.impact === 'critical')
    .map((v) => `${v.id}: ${v.help}`)
}
