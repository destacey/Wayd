import type * as Hooks from '.'

/**
 * A `vi.mock` factory for `@/src/hooks` that keeps the real `useModalForm` but
 * reports the form valid from the start. Under jsdom, `Form.useWatch` does not
 * refire after typing, so the hook's own check would never enable OK. OK still
 * validates the fields, submits, and maps a failure as the real hook does.
 *
 * ```ts
 * vi.mock(import('@/src/hooks'), async (importOriginal) =>
 *   (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
 *     importOriginal,
 *   ),
 * )
 * ```
 */
export const alwaysValidModalForm = async (
  importOriginal: () => Promise<typeof Hooks>,
): Promise<typeof Hooks> => {
  const hooks = await importOriginal()
  return {
    ...hooks,
    useModalForm: ((options) => ({
      ...hooks.useModalForm(options),
      isValid: true,
    })) as typeof hooks.useModalForm,
  }
}
