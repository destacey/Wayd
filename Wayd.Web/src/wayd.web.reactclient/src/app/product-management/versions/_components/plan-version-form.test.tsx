import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import PlanVersionForm from './plan-version-form'

const planVersion = vi.fn()
const cutVersion = vi.fn()
const markReleased = vi.fn()
const errorMessage = vi.fn()
const successMessage = vi.fn()

// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    error: errorMessage,
    success: successMessage,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

vi.mock(
  import('@/src/store/features/product-management/versions-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    usePlanVersionMutation: (() => [
      planVersion,
    ]) as unknown as typeof import('@/src/store/features/product-management/versions-api').usePlanVersionMutation,
    useCutVersionMutation: (() => [
      cutVersion,
    ]) as unknown as typeof import('@/src/store/features/product-management/versions-api').useCutVersionMutation,
    useMarkVersionReleasedMutation: (() => [
      markReleased,
    ]) as unknown as typeof import('@/src/store/features/product-management/versions-api').useMarkVersionReleasedMutation,
  }),
)

vi.mock(
  import('@/src/store/features/product-management/products-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetProductsQuery: (() => ({
      data: [{ id: 'product-1', key: 7, name: 'Wayd API', isReleasable: true }],
      isLoading: false,
    })) as unknown as typeof import('@/src/store/features/product-management/products-api').useGetProductsQuery,
  }),
)

/** Opens the form with its required fields filled: the product it was opened from, and a label. */
const renderForm = async () => {
  const onFormComplete = vi.fn()
  await act(async () => {
    render(
      <PlanVersionForm
        defaultProductId="product-1"
        onFormComplete={onFormComplete}
        onFormCancel={() => {}}
      />,
    )
  })
  await userEvent.type(
    screen.getByRole('textbox', { name: 'Version' }),
    '4.9.0',
  )
  return { onFormComplete }
}

const save = async () => {
  await userEvent.click(screen.getByRole('button', { name: 'Add' }))
}

const typeDate = async (label: string, value: string) => {
  const input = screen.getByLabelText(label)
  await userEvent.click(input)
  await userEvent.type(input, value)
  await userEvent.keyboard('{Enter}')
}

describe('PlanVersionForm', () => {
  beforeEach(() => {
    planVersion
      .mockReset()
      .mockReturnValue({ unwrap: () => Promise.resolve({ id: 'r1', key: 4 }) })
    cutVersion.mockReset().mockResolvedValue({ data: undefined })
    markReleased.mockReset().mockResolvedValue({ data: undefined })
    errorMessage.mockReset()
    successMessage.mockReset()
  })

  it('records only the version when no dates are given', async () => {
    // Arrange — a version genuinely being planned has neither date yet.
    const { onFormComplete } = await renderForm()

    // Act
    await save()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(planVersion).toHaveBeenCalledWith(
      expect.objectContaining({ productId: 'product-1', version: '4.9.0' }),
    )
    expect(cutVersion).not.toHaveBeenCalled()
    expect(markReleased).not.toHaveBeenCalled()
  })

  it('walks the lifecycle for a version entered after it shipped', async () => {
    // Arrange — the case this exists for: someone recording what already happened.
    const { onFormComplete } = await renderForm()
    await typeDate('Cut At', '2026-04-10 09:00:00')
    await typeDate('Released At', '2026-04-20 21:30:00')

    // Act
    await save()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(planVersion).toHaveBeenCalledTimes(1)
    expect(cutVersion).toHaveBeenCalledTimes(1)
    expect(markReleased).toHaveBeenCalledTimes(1)
    // Moments, not days: the times entered reach the API.
    expect(markReleased).toHaveBeenCalledWith(
      expect.objectContaining({
        request: expect.objectContaining({
          releasedAt: new Date(2026, 3, 20, 21, 30).toISOString(),
        }),
      }),
    )
  })

  it('reports the version it created when a later step fails', async () => {
    // Arrange — the version exists by then, so telling someone it failed would invite a second one.
    cutVersion.mockResolvedValue({ error: refused({ status: 400 }) })
    const { onFormComplete } = await renderForm()
    await typeDate('Cut At', '2026-04-10 09:00:00')

    // Act
    await save()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(markReleased).not.toHaveBeenCalled()
    expect(errorMessage).toHaveBeenCalledWith(
      expect.stringContaining('Version 4 was created'),
    )
    expect(successMessage).not.toHaveBeenCalled()
  })

  it('marks the version label when the API refuses it', async () => {
    // Arrange
    planVersion.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { Version: ['This product already has version 4.9.0.'] },
          }),
        ),
    })
    const { onFormComplete } = await renderForm()

    // Act
    await save()

    // Assert
    expect(
      await screen.findByText('This product already has version 4.9.0.'),
    ).toBeInTheDocument()
    expect(errorMessage).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(cutVersion).not.toHaveBeenCalled()
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits(
      'An error occurred while planning the version. Please try again.',
    ),
  )('stays open when the version is refused: %s', async (_, error, shown) => {
    // Arrange
    planVersion.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const { onFormComplete } = await renderForm()

    // Act
    await save()

    // Assert
    await waitFor(() => expect(errorMessage).toHaveBeenCalledWith(shown))
    expect(errorMessage).toHaveBeenCalledTimes(1)
    expect(successMessage).not.toHaveBeenCalled()
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
