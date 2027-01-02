/**
 * Reports an import that nothing in the file uses. Oxlint's own `no-unused-vars` cannot report imports
 * without also reporting every unused local variable.
 */
const noUnusedImports = {
  meta: { type: 'problem' },
  create(context) {
    return {
      ImportDeclaration(node) {
        for (const variable of context.sourceCode.getDeclaredVariables(node)) {
          if (variable.references.length === 0) {
            context.report({
              node: variable.identifiers[0],
              message: `'${variable.name}' is imported but never used.`,
            })
          }
        }
      },
    }
  },
}

/** Lint rules of the client's own, loaded by oxlint.config.mts. */
const plugin = {
  meta: { name: 'wayd' },
  rules: { 'no-unused-imports': noUnusedImports },
}

export default plugin
