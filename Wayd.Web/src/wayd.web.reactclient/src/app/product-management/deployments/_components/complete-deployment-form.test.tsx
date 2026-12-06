import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import {
  DeploymentDto,
  ProductStatusAlias,
  StatusCategory,
} from '@/src/services/api/wayd.schemas'
import CompleteDeploymentForm from './complete-deployment-form'
import { asInstant } from '@/src/utils/instant'

const succeedDeployment = vi.fn()
const failDeployment = vi.fn()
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
  import('@/src/store/features/product-management/deployments-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useSucceedDeploymentMutation: (() => [
      succeedDeployment,
    ]) as unknown as typeof import('@/src/store/features/product-management/deployments-api').useSucceedDeploymentMutation,
    useFailDeploymentMutation: (() => [
      failDeployment,
    ]) as unknown as typeof import('@/src/store/features/product-management/deployments-api').useFailDeploymentMutation,
  }),
)

const deployment = (): DeploymentDto =>
  ({
    id: '11111111-1111-1111-1111-111111111111',
    key: 1,
    version: { id: 'v', key: 2, name: '4.10.0' },
    environment: { id: 'e', key: 3, name: 'prod-eu' },
    startedAt: asInstant('2026-04-01T10:00:00Z'),
    status: {
      id: 's',
      name: 'In Progress',
      category: StatusCategory.Active,
      alias: 20,
    },
    outcome: ProductStatusAlias.InProgress,
    isComplete: false,
    isChangeFailure: false,
  }) as DeploymentDto

const renderForm = async (outcome: 'Succeeded' | 'Failed') => {
  const onFormComplete = vi.fn()
  const result = await act(async () =>
    render(
      <CompleteDeploymentForm
        deployment={deployment()}
        outcome={outcome}
        onFormComplete={onFormComplete}
        onFormCancel={() => {}}
      />,
    ),
  )
  return { ...result, onFormComplete }
}

const submit = (outcome: 'Succeeded' | 'Failed') =>
  userEvent.click(
    screen.getByRole('button', {
      name: outcome === 'Failed' ? 'Record Failure' : 'Record Success',
    }),
  )

beforeEach(() => {
  vi.clearAllMocks()
  succeedDeployment.mockResolvedValue({ data: undefined })
  failDeployment.mockResolvedValue({ data: undefined })
})

describe('CompleteDeploymentForm', () => {
  it('offers a reason only when recording a failure', async () => {
    // Arrange / Act
    const { unmount } = await renderForm('Succeeded')

    // Assert — a success has no reason to give.
    expect(screen.queryByLabelText('Reason')).not.toBeInTheDocument()

    unmount()
    await renderForm('Failed')
    expect(screen.getByLabelText('Reason')).toBeInTheDocument()
  })

  it('sends a success through the succeed mutation with no completion date', async () => {
    // Arrange — an omitted date means "now", which the server fills in.
    const { onFormComplete } = await renderForm('Succeeded')

    // Act
    await submit('Succeeded')

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(succeedDeployment).toHaveBeenCalledTimes(1)
    expect(failDeployment).not.toHaveBeenCalled()
    expect(
      succeedDeployment.mock.calls[0][0].request.completedAt,
    ).toBeUndefined()
    expect(successMessage).toHaveBeenCalledWith(
      'Deployment recorded as succeeded.',
    )
  })

  it('sends a failure through the fail mutation, never succeed', async () => {
    // Arrange — the two outcomes share a form, so the wrong mutation is a live possibility.
    const { onFormComplete } = await renderForm('Failed')

    // Act
    await submit('Failed')

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(failDeployment).toHaveBeenCalledTimes(1)
    expect(succeedDeployment).not.toHaveBeenCalled()
  })

  it('addresses the deployment it was opened for', async () => {
    // Arrange
    const { onFormComplete } = await renderForm('Succeeded')

    // Act
    await submit('Succeeded')

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(succeedDeployment.mock.calls[0][0]).toMatchObject({
      id: '11111111-1111-1111-1111-111111111111',
      cacheKey: 1,
    })
  })

  it('marks the reason when the API refuses it', async () => {
    // Arrange
    failDeployment.mockResolvedValue({
      error: refused({
        status: 422,
        errors: {
          Reason: ['The reason cannot be longer than 1024 characters.'],
        },
      }),
    })
    const { onFormComplete } = await renderForm('Failed')

    // Act
    await submit('Failed')

    // Assert
    expect(
      await screen.findByText(
        'The reason cannot be longer than 1024 characters.',
      ),
    ).toBeInTheDocument()
    expect(errorMessage).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits(
      'An error occurred while succeeding the deployment. Please try again.',
    ),
  )('stays open when the success is refused: %s', async (_, error, shown) => {
    // Arrange — a deployment already completed is refused with a 400.
    succeedDeployment.mockResolvedValue({ error })
    const { onFormComplete } = await renderForm('Succeeded')

    // Act
    await submit('Succeeded')

    // Assert
    await waitFor(() => expect(errorMessage).toHaveBeenCalledWith(shown))
    expect(errorMessage).toHaveBeenCalledTimes(1)
    expect(successMessage).not.toHaveBeenCalled()
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
