import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import {
  IntakeDeskRole,
  IntakeDeskVisibility,
} from '@/src/services/api/wayd.schemas'
import EditIntakeDeskMembersForm from './edit-intake-desk-members-form'

const mockError = vi.fn()

const mockHasPermissionClaim = vi.fn(() => true)

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({ error: mockError, success: vi.fn() }),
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

vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

let mockPicks: Record<string, string[]> = {}

// The employee picker is an antd Select, which jsdom drives poorly; each stand-in picks the employees its
// test names, and shows whether it is disabled.
vi.mock(
  import('@/src/components/common/organizations'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      EmployeeSelect: ({
        id,
        disabled,
        onChange,
      }: {
        id: string
        disabled?: boolean
        onChange: (value: string[]) => void
      }) => {
        // Form.Item prefixes the field name with the form's name.
        const field = id.split('_').pop() ?? id
        return (
          <button
            type="button"
            disabled={disabled}
            onClick={() => onChange(mockPicks[field] ?? [])}
          >
            {`pick ${field}`}
          </button>
        )
      },
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/components/common/organizations'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/components/common/organizations')
    >),
  }),
)

const mockUpdate = vi.fn()
vi.mock(
  import('@/src/store/features/demand-management/demand-management-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useUpdateIntakeDeskMutation: () => [mockUpdate],
      useGetIntakeEmployeeOptionsQuery: () => ({ data: [] }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/demand-management/demand-management-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/demand-management/demand-management-api')
    >),
  }),
)

const desk = (overrides: Record<string, unknown> = {}) =>
  ({
    id: 'd-1',
    key: 1,
    name: 'IT',
    description: 'Laptops, access and software',
    visibility: IntakeDeskVisibility.Open,
    isOpen: true,
    isRequesterSelectable: true,
    requesterMayAddParticipants: true,
    members: [
      {
        employee: { id: 'e-1', key: 1, name: 'Avery' },
        role: IntakeDeskRole.Admin,
      },
      {
        employee: { id: 'e-2', key: 2, name: 'Blake' },
        role: IntakeDeskRole.Agent,
      },
    ],
    canManage: true,
    canAdminister: false,
    canDelete: false,
    revision: 4,
    ...overrides,
  }) as any

let rerenderWith: (d: ReturnType<typeof desk>) => void = () => undefined

const renderForm = async (d = desk()) =>
  await act(async () => {
    const element = (next: ReturnType<typeof desk>) => (
      <EditIntakeDeskMembersForm
        desk={next}
        onFormComplete={vi.fn()}
        onFormCancel={vi.fn()}
      />
    )
    const view = render(element(d))
    rerenderWith = (next) => view.rerender(element(next))
  })

describe('EditIntakeDeskMembersForm', () => {
  beforeEach(() => {
    mockUpdate.mockReset()
    mockUpdate.mockReturnValue({ unwrap: () => Promise.resolve() })
    mockPicks = {}
  })

  it('keeps Desk Admins out of reach of a Desk Admin', async () => {
    // Arrange / Act
    await renderForm(desk({ canAdminister: false }))

    // Assert
    expect(screen.getByText('pick adminIds')).toBeDisabled()
    expect(screen.getByText('pick agentIds')).toBeEnabled()
  })

  it('saves the agents a Desk Admin names, keeping the Desk Admins as they were', async () => {
    // Arrange
    mockPicks = { agentIds: ['e-2', 'e-3'] }
    await renderForm()
    await userEvent.click(screen.getByText('pick agentIds'))

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockUpdate).toHaveBeenCalledWith(
      expect.objectContaining({
        expectedRevision: 4,
        members: [
          { employeeId: 'e-1', role: IntakeDeskRole.Admin },
          { employeeId: 'e-2', role: IntakeDeskRole.Agent },
          { employeeId: 'e-3', role: IntakeDeskRole.Agent },
        ],
      }),
    )
  })

  it('refuses to name someone as both a Desk Admin and an Agent', async () => {
    // Arrange
    mockPicks = { agentIds: ['e-1', 'e-2'] }
    await renderForm()
    await userEvent.click(screen.getByText('pick agentIds'))

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(
      await screen.findByText(
        'Someone holds one role on a desk: a Desk Admin already does everything an agent does.',
      ),
    ).toBeInTheDocument()
    expect(mockUpdate).not.toHaveBeenCalled()
  })

  it('keeps the revision it opened with when the page refetches the desk, so a retry stays refused', async () => {
    // Arrange — a failed save refetches the desk; the form must not adopt the newer revision with older values
    await renderForm(desk({ revision: 4 }))
    await act(async () =>
      rerenderWith(desk({ revision: 5, name: 'Changed by someone else' })),
    )

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockUpdate).toHaveBeenCalledWith(
      expect.objectContaining({ expectedRevision: 4 }),
    )
  })

  it.each(failedSubmits('Failed to update the members.'))(
    'says once why the save failed: %s',
    async (_, error, shown) => {
      // Arrange
      mockError.mockClear()
      mockUpdate.mockReturnValue({ unwrap: () => Promise.reject(error) })
      await renderForm()

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Save' }))

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockError).toHaveBeenCalledTimes(1)
    },
  )
})
