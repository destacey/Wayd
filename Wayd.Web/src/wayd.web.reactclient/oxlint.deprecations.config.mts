import { defineConfig } from 'oxlint'

// Apart from oxlint.config.mts because the rule reads type information, which makes the run slower.
export default defineConfig({
  plugins: ['typescript'],
  categories: { correctness: 'off' },
  // sw.ts is excluded from tsconfig (it compiles against the webworker lib), so it has no type information.
  ignorePatterns: ['src/services/api/**', 'src/app/sw.ts'],
  rules: { 'typescript/no-deprecated': 'warn' },
})
