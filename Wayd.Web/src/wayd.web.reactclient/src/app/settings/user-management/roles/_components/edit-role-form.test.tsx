import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import EditRoleForm from './edit-role-form'

const mockError = vi.fn()
const mockSuccess = vi.fn()
const mockWarning = vi.fn()
const mockHasPermissionClaim = vi.fn((_: string) => true)

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// Only the toasts the form shows.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({
        error: mockError,
        success: mockSuccess,
        warning: mockWarning,
      }),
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

// The real useModalForm, reporting the form valid because jsdom never refires useWatch.
vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

const mockUpsertRole = vi.fn()
// The save the form submits.
vi.mock(
  import('@/src/store/features/user-management/roles-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useUpsertRoleMutation: () => [mockUpsertRole],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/user-management/roles-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/user-management/roles-api')
    >),
  }),
)

const onFormComplete = vi.fn()

const renderForm = async () =>
  await act(async () =>
    render(
      <EditRoleForm
        role={{ id: 'r-3', name: 'Readers', description: 'Read only' }}
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    ),
  )

const save = () => userEvent.click(screen.getByRole('button', { name: 'Save' }))

describe('EditRoleForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockUpsertRole.mockReturnValue({ unwrap: () => Promise.resolve('r-3') })
  })

  it('saves the role and closes', async () => {
    // Arrange
    await renderForm()

    // Act
    await save()

    // Assert
    expect(mockUpsertRole).toHaveBeenCalledWith({
      id: 'r-3',
      name: 'Readers',
      description: 'Read only',
    })
    expect(onFormComplete).toHaveBeenCalledTimes(1)
  })

  it('marks the name a 422 names and stays open', async () => {
    // Arrange
    mockUpsertRole.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { Name: ['Readers already exists.'] },
          }),
        ),
    })
    await renderForm()

    // Act
    await save()

    // Assert
    expect(
      await screen.findByText('Readers already exists.'),
    ).toBeInTheDocument()
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits('An unexpected error occurred while updating the role.'),
  )('%s and stays open', async (_, error, toast) => {
    // Arrange
    mockUpsertRole.mockReturnValue({ unwrap: () => Promise.reject(error) })
    await renderForm()

    // Act
    await save()

    // Assert
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockError).toHaveBeenCalledWith(toast)
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
