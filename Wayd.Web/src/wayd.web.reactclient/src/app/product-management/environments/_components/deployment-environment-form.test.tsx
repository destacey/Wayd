import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import {
  DeploymentEnvironmentDto,
  EnvironmentCategory,
} from '@/src/services/api/wayd.schemas'
import DeploymentEnvironmentForm from './deployment-environment-form'

const createEnvironment = vi.fn()
const updateEnvironment = vi.fn()
const mockSuccess = vi.fn()
const mockError = vi.fn()
const mockHasPermissionClaim = vi.fn()

// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: mockSuccess,
    error: mockError,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: mockHasPermissionClaim,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

vi.mock(
  import('@/src/store/features/product-management/deployment-environments-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useCreateDeploymentEnvironmentMutation: (() => [
      createEnvironment,
    ]) as unknown as typeof import('@/src/store/features/product-management/deployment-environments-api').useCreateDeploymentEnvironmentMutation,
    useUpdateDeploymentEnvironmentMutation: (() => [
      updateEnvironment,
    ]) as unknown as typeof import('@/src/store/features/product-management/deployment-environments-api').useUpdateDeploymentEnvironmentMutation,
  }),
)

const environment = {
  id: '11111111-1111-1111-1111-111111111111',
  key: 5,
  name: 'Production',
  category: EnvironmentCategory.Production,
  ringOrder: 4,
  isActive: true,
} as DeploymentEnvironmentDto

const renderForm = async (existing?: DeploymentEnvironmentDto) => {
  const onFormComplete = vi.fn()
  await act(async () => {
    render(
      <DeploymentEnvironmentForm
        environment={existing}
        onFormComplete={onFormComplete}
        onFormCancel={() => {}}
      />,
    )
  })
  return { onFormComplete }
}

const nameField = () => screen.getByRole('textbox', { name: 'Name' })

describe('DeploymentEnvironmentForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockReturnValue(true)
    createEnvironment.mockResolvedValue({ data: 'new-id' })
    updateEnvironment.mockResolvedValue({ data: undefined })
  })

  describe('creating', () => {
    it('creates the environment with what was entered', async () => {
      // Arrange
      const { onFormComplete } = await renderForm()
      await userEvent.type(nameField(), 'prod-eu')

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Create' }))

      // Assert
      await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
      expect(createEnvironment).toHaveBeenCalledWith({
        name: 'prod-eu',
        category: EnvironmentCategory.Development,
        ringOrder: 1,
      })
      expect(mockSuccess).toHaveBeenCalledWith(
        'Environment created successfully.',
      )
      expect(mockHasPermissionClaim).toHaveBeenCalledWith(
        'Permissions.DeploymentEnvironments.Create',
      )
    })

    it('marks the name when the API refuses it', async () => {
      // Arrange
      createEnvironment.mockResolvedValue({
        error: refused({
          status: 422,
          errors: { Name: ['An environment named prod-eu already exists.'] },
        }),
      })
      const { onFormComplete } = await renderForm()
      await userEvent.type(nameField(), 'prod-eu')

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Create' }))

      // Assert
      expect(
        await screen.findByText('An environment named prod-eu already exists.'),
      ).toBeInTheDocument()
      expect(mockError).toHaveBeenCalledWith(
        'Correct the validation error(s) to continue.',
      )
      expect(onFormComplete).not.toHaveBeenCalled()
    })
  })

  describe('editing', () => {
    it('saves the environment it was opened for', async () => {
      // Arrange
      const { onFormComplete } = await renderForm(environment)

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Save' }))

      // Assert
      await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
      expect(updateEnvironment).toHaveBeenCalledWith({
        id: environment.id,
        request: {
          id: environment.id,
          name: 'Production',
          category: EnvironmentCategory.Production,
          ringOrder: 4,
        },
      })
      expect(mockHasPermissionClaim).toHaveBeenCalledWith(
        'Permissions.DeploymentEnvironments.Update',
      )
    })

    it.each(
      failedSubmits(
        'An error occurred while updating the environment. Please try again.',
      ),
    )('stays open when the save fails: %s', async (_, error, shown) => {
      // Arrange — a missing environment is refused with a 400.
      updateEnvironment.mockResolvedValue({ error })
      const { onFormComplete } = await renderForm(environment)

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Save' }))

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(mockSuccess).not.toHaveBeenCalled()
      expect(onFormComplete).not.toHaveBeenCalled()
    })
  })
})
