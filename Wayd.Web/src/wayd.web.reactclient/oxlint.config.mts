import { defineConfig } from 'oxlint'

// Library components that have a house replacement. See docs/contributing/design-system.mdx.
const restrictedAntdTable = {
  name: 'antd',
  importNames: ['Table'],
  message:
    'Use WaydGrid (@/src/components/common/wayd-grid) — variant="simple" for a small table in a section or form. See docs/contributing/wayd-grid.mdx.',
}
const restrictedAntdTableTypes = {
  group: [
    'antd/es/table',
    'antd/es/table/**',
    'antd/lib/table',
    'antd/lib/table/**',
  ],
  message:
    'Type the columns with ColumnDef from @/src/components/common/wayd-grid-core and render them in WaydGrid.',
}
const restrictedAntdList = {
  name: 'antd',
  importNames: ['List'],
  message:
    'antd 6 deprecated List. Use WaydList (@/src/components/common/wayd-list). Form.List is unaffected.',
}

// antd hands form-wide settings (Form `disabled` and `size`, ConfigProvider) to its components through
// React contexts. A deep path can load a second copy of those contexts, and a component imported that
// way ignores the form around it. A type has no runtime module, so `import type` stays allowed.
const restrictedAntdDeepImports = {
  regex: '^antd/(es|lib)(/|$)',
  allowTypeImports: true,
  message:
    "Import the component from 'antd' (const { TextArea } = Input). A deep path can load a second copy of antd's contexts, so the component ignores <Form disabled>, size and ConfigProvider. Only `import type` may use a deep path.",
}

// Every chart loads through @/src/components/common/charts, whose components render tooltip text as
// text: G2's own tooltip writes it into the page as HTML, and much of it is names users choose. The
// packages beneath @ant-design/charts render the same tooltip, so they and every deep path are covered.
const chartPackages = String.raw`^(@ant-design/(charts|plots)|@antv/(g2|g2plot))(/|$)`
const chartsMessage =
  "Import the chart from '@/src/components/common/charts' so its tooltip renders text, not HTML. See docs/contributing/design-system.mdx#what-lint-enforces."
const restrictedChartsImport = {
  regex: chartPackages,
  allowTypeImports: true,
  message: `${chartsMessage} Only \`import type\` may name the chart packages.`,
}
// no-restricted-imports checks `import('…')` too, but not a template literal.
const restrictedChartsTemplateImport = {
  selector: `ImportExpression[source.type='TemplateLiteral'][source.quasis.0.value.raw=/${chartPackages.replaceAll('/', '\\/')}/]`,
  message: chartsMessage,
}
// For the files that may load the charts with `import('…')`: a static import or a re-export is still refused.
const restrictedChartsStaticImport = {
  selector: `:matches(ImportDeclaration[importKind!='type'], ExportNamedDeclaration[exportKind!='type'], ExportAllDeclaration[exportKind!='type'])[source.value=/${chartPackages.replaceAll('/', '\\/')}/]`,
  message: chartsMessage,
}

/**
 * Files still allowed antd's Table. Migrate a file to WaydGrid and remove it here; never add one.
 */
const legacyAntdTableFiles = [
  'src/app/demand-management/requests/[[]key]/_components/intake-request-score.tsx',
  'src/app/organizations/_components/capacity-plan/capacity-plan-grid.tsx',
  'src/app/organizations/_components/team-capacity/initialize-allocations-form.tsx',
  'src/app/planning/planning-intervals/[[]key]/_components/planning-interval-capacity-section.tsx',
  'src/app/planning/planning-intervals/_components/planning-interval-team-sprint-mappings.tsx',
  'src/app/ppm/projects/_components/change-project-lifecycle-form.tsx',
  'src/app/ppm/projects/_components/scoring/project-score-detail.tsx',
  'src/app/ppm/strategic-initiatives/_components/strategic-initiative-kpi-details-drawer.tsx',
  'src/app/settings/auth/providers/_components/stage-tenant-migration-form.tsx',
  'src/app/settings/background-jobs/_components/job-details-drawer.tsx',
  'src/app/settings/connections/[[]id]/_components/sync-history-tab.tsx',
  'src/app/settings/connections/[[]id]/azure-devops/projects.tsx',
  'src/app/settings/status-workflows/_components/status-remap-table.tsx',
  'src/app/settings/status-workflows/_components/workflow-transitions-editor.tsx',
  'src/components/common/import/import-columns-table.tsx',
  'src/components/common/work/backlog-health/backlog-health-report.tsx',
  'src/components/common/work/cadence-metrics/team-cadence-metrics-report.tsx',
  'src/components/common/work/sprint-metrics/team-sprint-metrics-report.tsx',
  'src/components/common/work/work-distribution/work-distribution-breakdown.tsx',
  'src/components/common/work/work-distribution/work-distribution-over-time.tsx',
  'src/components/common/work/work-distribution/work-distribution-team-matrix.tsx',
]

export default defineConfig({
  plugins: ['nextjs', 'react', 'import', 'jsx-a11y', 'typescript'],
  jsPlugins: [
    './lint-plugin.mjs',
    // ESLint's own rules, for those Oxlint does not have.
    { name: 'eslint-js', specifier: 'oxlint-plugin-eslint' },
  ],
  options: { reportUnusedDisableDirectives: 'warn' },
  // Only the rules listed here run, so a new Oxlint version does not add any.
  categories: { correctness: 'off' },
  ignorePatterns: [
    '.next/**',
    'out/**',
    'build/**',
    'next-env.d.ts',
    'coverage/**',
    'src/services/api/**',
  ],
  rules: {
    'wayd/no-unused-imports': 'warn',

    'no-array-constructor': 'error',
    'no-var': 'error',
    'prefer-const': 'error',
    'prefer-rest-params': 'error',
    'prefer-spread': 'error',

    'nextjs/google-font-display': 'warn',
    'nextjs/google-font-preconnect': 'warn',
    'nextjs/next-script-for-ga': 'warn',
    'nextjs/no-async-client-component': 'warn',
    'nextjs/no-before-interactive-script-outside-document': 'warn',
    'nextjs/no-css-tags': 'warn',
    'nextjs/no-head-element': 'warn',
    'nextjs/no-html-link-for-pages': 'error',
    'nextjs/no-img-element': 'warn',
    'nextjs/no-page-custom-font': 'warn',
    'nextjs/no-styled-jsx-in-document': 'warn',
    'nextjs/no-sync-scripts': 'error',
    'nextjs/no-title-in-document-head': 'warn',
    'nextjs/no-typos': 'warn',
    'nextjs/no-unwanted-polyfillio': 'warn',
    'nextjs/inline-script-id': 'error',
    'nextjs/no-assign-module-variable': 'error',
    'nextjs/no-document-import-in-page': 'error',
    'nextjs/no-duplicate-head': 'error',
    'nextjs/no-head-import-in-document': 'error',
    'nextjs/no-script-component-in-head': 'error',

    'react/display-name': 'error',
    'react/jsx-key': 'error',
    'react/jsx-no-comment-textnodes': 'error',
    'react/jsx-no-duplicate-props': 'error',
    'react/jsx-no-undef': 'error',
    'react/no-children-prop': 'error',
    'react/no-danger-with-children': 'error',
    'react/no-direct-mutation-state': 'error',
    'react/no-find-dom-node': 'error',
    'react/no-is-mounted': 'error',
    'react/no-render-return-value': 'error',
    'react/no-string-refs': 'error',
    'react/no-unescaped-entities': 'error',
    'react/rules-of-hooks': 'error',
    'react/exhaustive-deps': 'warn',
    'react/static-components': 'error',
    'react/use-memo': 'error',
    'react/preserve-manual-memoization': 'error',
    'react/incompatible-library': 'warn',
    'react/immutability': 'error',
    'react/globals': 'error',
    'react/refs': 'error',
    'react/set-state-in-effect': 'error',
    'react/error-boundaries': 'error',
    'react/purity': 'error',
    'react/set-state-in-render': 'error',
    'react/unsupported-syntax': 'warn',

    'typescript/ban-ts-comment': 'error',
    'typescript/no-duplicate-enum-values': 'error',
    'typescript/no-extra-non-null-assertion': 'error',
    'typescript/no-misused-new': 'error',
    'typescript/no-namespace': 'error',
    'typescript/no-non-null-asserted-optional-chain': 'error',
    'typescript/no-require-imports': 'error',
    'typescript/no-this-alias': 'error',
    'typescript/no-unnecessary-type-constraint': 'error',
    'typescript/no-unsafe-declaration-merging': 'error',
    'typescript/no-unsafe-function-type': 'error',
    'typescript/no-wrapper-object-types': 'error',
    'typescript/prefer-as-const': 'error',
    'typescript/prefer-namespace-keyword': 'error',
    'typescript/triple-slash-reference': 'error',

    'import/no-anonymous-default-export': 'warn',

    'jsx-a11y/alt-text': ['warn', { elements: ['img'], img: ['Image'] }],
    'jsx-a11y/aria-props': 'warn',
    'jsx-a11y/aria-proptypes': 'warn',
    'jsx-a11y/aria-unsupported-elements': 'warn',
    'jsx-a11y/role-has-required-aria-props': 'warn',
    'jsx-a11y/role-supports-aria-props': 'warn',

    // An override replaces these options whole, so each one repeats every restriction it keeps.
    'no-restricted-imports': [
      'error',
      {
        paths: [restrictedAntdTable, restrictedAntdList],
        patterns: [
          restrictedAntdTableTypes,
          restrictedAntdDeepImports,
          restrictedChartsImport,
        ],
      },
    ],
    'eslint-js/no-restricted-syntax': ['error', restrictedChartsTemplateImport],
  },
  overrides: [
    {
      // The one module that loads @ant-design/charts, wrapping each chart in the text-only tooltip, and
      // the test that mocks the package beneath it.
      files: [
        'src/components/common/charts/charts.tsx',
        'src/components/common/charts/charts.test.tsx',
      ],
      rules: {
        'no-restricted-imports': [
          'error',
          {
            paths: [restrictedAntdTable, restrictedAntdList],
            patterns: [restrictedAntdTableTypes, restrictedAntdDeepImports],
          },
        ],
        'eslint-js/no-restricted-syntax': [
          'error',
          restrictedChartsTemplateImport,
          restrictedChartsStaticImport,
        ],
      },
    },
    {
      files: legacyAntdTableFiles,
      rules: {
        'no-restricted-imports': [
          'error',
          {
            paths: [restrictedAntdList],
            patterns: [restrictedAntdDeepImports, restrictedChartsImport],
          },
        ],
      },
    },
    {
      // The wrapper itself is the one place that imports antd's List.
      files: ['src/components/common/wayd-list.tsx'],
      rules: {
        'no-restricted-imports': [
          'error',
          {
            paths: [restrictedAntdTable],
            patterns: [
              restrictedAntdTableTypes,
              restrictedAntdDeepImports,
              restrictedChartsImport,
            ],
          },
        ],
      },
    },
  ],
})
