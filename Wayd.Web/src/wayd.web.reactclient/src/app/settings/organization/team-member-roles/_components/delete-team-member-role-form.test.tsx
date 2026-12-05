import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-response-error'
import type { TeamMemberRoleDto } from '@/src/services/api/wayd.schemas'
import DeleteTeamMemberRoleForm from './delete-team-member-role-form'

const mockSuccess = vi.fn()
const mockError = vi.fn()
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
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

const mockDelete = vi.fn()
vi.mock(
  import('@/src/store/features/organization/team-member-roles-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useDeleteTeamMemberRoleMutation: (() => [
      mockDelete,
    ]) as unknown as typeof import('@/src/store/features/organization/team-member-roles-api').useDeleteTeamMemberRoleMutation,
  }),
)

const refused = (status: number, detail: string): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/organization/team-member-roles/role-1',
  headers: {},
  detail,
})

const role = { id: 'role-1', key: 1, name: 'Engineer' } as TeamMemberRoleDto

const renderForm = () => {
  const onFormComplete = vi.fn()
  render(
    <DeleteTeamMemberRoleForm
      role={role}
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )
  return { onFormComplete }
}

const confirm = () =>
  userEvent.click(screen.getByRole('button', { name: 'Delete' }))

describe('DeleteTeamMemberRoleForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('deletes the role and completes', async () => {
    // Arrange
    mockDelete.mockResolvedValue({ data: null })
    const { onFormComplete } = renderForm()

    // Act
    await confirm()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalledTimes(1))
    expect(mockDelete).toHaveBeenCalledWith('role-1')
    expect(mockSuccess).toHaveBeenCalledWith(
      'Team member role "Engineer" deleted.',
    )
  })

  it.each([
    [
      'a 400 shows its detail',
      refused(400, 'The role is assigned to team members.'),
      'The role is assigned to team members.',
    ],
    [
      "a 500 shows the form's message",
      refused(500, 'DbUpdateException'),
      'An error occurred while deleting the team member role.',
    ],
  ])(
    'stays open instead of claiming success when the delete fails: %s',
    async (_, error, shown) => {
      // Arrange
      mockDelete.mockResolvedValue({ error })
      const { onFormComplete } = renderForm()

      // Act
      await confirm()

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockSuccess).not.toHaveBeenCalled()
      expect(onFormComplete).not.toHaveBeenCalled()
    },
  )
})
