// Lighthouse CI config: the thresholds (assert) and where the reports go (upload).
// The results are collected by e2e/lighthouse.ts, not by Lighthouse CI itself, because
// most pages need a login first (see that file). `npm run test:lighthouse` runs all steps.
module.exports = {
  ci: {
    assert: {
      assertions: {
        'categories:performance': ['warn', { minScore: 0.9 }],
        'categories:accessibility': ['error', { minScore: 0.95 }],
        'categories:best-practices': ['error', { minScore: 0.9 }],
        'categories:seo': ['warn', { minScore: 0.9 }],
      },
    },
    upload: {
      target: 'filesystem',
      outputDir: './lighthouse-reports',
    },
  },
}
