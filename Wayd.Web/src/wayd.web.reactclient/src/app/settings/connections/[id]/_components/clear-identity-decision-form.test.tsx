import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ExternalIdentityMappingDto } from '@/src/services/api/wayd.schemas'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import ClearIdentityDecisionForm from './clear-identity-decision-form'

const mockUpdate = vi.fn()
const mockError = vi.fn()
const mockSuccess = vi.fn()
const mockHasPermissionClaim = vi.fn((_: string) => true)

// Only the permission check the hook makes.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// Only the toasts the dialog shows.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({ error: mockError, success: mockSuccess }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/components/contexts/messaging'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/components/contexts/messaging')
    >),
  }),
)

// The identity change, so its result can be chosen.
vi.mock(
  import('@/src/store/features/app-integration/connections-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useUpdateConnectionIdentityMutation: () => [mockUpdate],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/app-integration/connections-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/app-integration/connections-api')
    >),
  }),
)

const mapping = {
  id: 'm-3',
  externalId: 'ext-3',
  displayName: 'Grace Hopper',
  status: 'ManuallyMapped',
  employeeId: 'e-5',
  employeeName: 'G. Hopper',
} as unknown as ExternalIdentityMappingDto

const onFormComplete = vi.fn()
const onFormCancel = vi.fn()

const renderForm = async () =>
  await act(async () =>
    render(
      <ClearIdentityDecisionForm
        connectionId="c-2"
        mapping={mapping}
        onFormComplete={onFormComplete}
        onFormCancel={onFormCancel}
      />,
    ),
  )

describe('ClearIdentityDecisionForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockReturnValue(true)
    mockUpdate.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it('clears the decision and closes', async () => {
    // Arrange
    await renderForm()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Clear' }))

    // Assert
    expect(mockUpdate).toHaveBeenCalledWith({
      connectionId: 'c-2',
      mappingId: 'm-3',
      action: 'Clear',
    })
    expect(mockSuccess).toHaveBeenCalledWith(
      'Cleared the decision for Grace Hopper.',
    )
    expect(onFormComplete).toHaveBeenCalledTimes(1)
  })

  it.each(failedSubmits('An error occurred while clearing the decision.'))(
    '%s once and stays open',
    async (_, error, toast) => {
      // Arrange
      mockUpdate.mockReturnValue({ unwrap: () => Promise.reject(error) })
      await renderForm()

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Clear' }))

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(onFormComplete).not.toHaveBeenCalled()
      expect(screen.getByRole('dialog')).toBeInTheDocument()
    },
  )

  it('closes without asking when Connections.Update is missing', async () => {
    // Arrange
    mockHasPermissionClaim.mockReturnValue(false)

    // Act
    await renderForm()

    // Assert
    expect(mockHasPermissionClaim).toHaveBeenCalledWith(
      'Permissions.Connections.Update',
    )
    expect(onFormCancel).toHaveBeenCalledTimes(1)
    expect(mockUpdate).not.toHaveBeenCalled()
  })
})
