import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import {
  IntakeDeskRole,
  IntakeDeskVisibility,
} from '@/src/services/api/wayd.schemas'
import CreateIntakeDeskForm from './create-intake-desk-form'

const mockError = vi.fn()

vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: () => true, hasClaim: () => true }),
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
// test names, keyed by the field it renders for.
vi.mock(
  import('@/src/components/common/organizations'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      EmployeeSelect: ({
        id,
        onChange,
      }: {
        id: string
        onChange: (value: string[]) => void
      }) => {
        // Form.Item prefixes the field name with the form's name.
        const field = id.split('_').pop() ?? id
        return (
          <button
            type="button"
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

const mockCreate = vi.fn()
vi.mock(
  import('@/src/store/features/demand-management/demand-management-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useCreateIntakeDeskMutation: () => [mockCreate],
      useGetIntakeDeskVisibilitiesQuery: () => ({
        data: [
          {
            id: 1,
            code: 'Open',
            name: 'Open',
            description:
              'Anyone who can view requests reads the whole request.',
            order: 1,
          },
          {
            id: 3,
            code: 'Private',
            name: 'Private',
            description:
              "Only the desk and the request's own people know the request exists.",
            order: 3,
          },
        ],
      }),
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

const renderForm = async (onFormComplete = vi.fn()) =>
  await act(async () =>
    render(
      <CreateIntakeDeskForm
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    ),
  )

describe('CreateIntakeDeskForm', () => {
  beforeEach(() => {
    mockCreate.mockReset()
    mockPicks = {}
  })

  const fillRequired = async () => {
    await userEvent.type(screen.getByLabelText('Name'), 'IT')
    await userEvent.type(
      screen.getByLabelText('What to bring here'),
      'Laptops, access and software',
    )
    await userEvent.click(screen.getByText('Open'))
  }

  it('offers the visibilities from the lookup, with what each exposes', async () => {
    // Arrange / Act
    await renderForm()

    // Assert
    expect(screen.getByText('Open')).toBeInTheDocument()
    expect(
      screen.getByText(
        "Only the desk and the request's own people know the request exists.",
      ),
    ).toBeInTheDocument()
  })

  it('asks whether requesters may add participants only for a private desk', async () => {
    // Arrange
    await renderForm()
    expect(
      screen.queryByText('Requesters may add participants'),
    ).not.toBeInTheDocument()

    // Act
    await userEvent.click(screen.getByText('Private'))

    // Assert
    expect(
      await screen.findByText('Requesters may add participants'),
    ).toBeInTheDocument()
  })

  it('creates the desk with what was entered', async () => {
    // Arrange
    mockCreate.mockReturnValue({
      unwrap: () => Promise.resolve({ id: 'd-1', key: 1 }),
    })
    const onFormComplete = vi.fn()
    await renderForm(onFormComplete)
    await fillRequired()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Create' }))

    // Assert
    expect(mockCreate).toHaveBeenCalledWith({
      name: 'IT',
      description: 'Laptops, access and software',
      visibility: IntakeDeskVisibility.Open,
      isRequesterSelectable: true,
      isOpen: true,
      requesterMayAddParticipants: true,
      members: [],
    })
    expect(onFormComplete).toHaveBeenCalled()
  })

  it('names the chosen Desk Admins and Agents with their roles', async () => {
    // Arrange
    mockCreate.mockReturnValue({
      unwrap: () => Promise.resolve({ id: 'd-1', key: 1 }),
    })
    mockPicks = { adminIds: ['e-1'], agentIds: ['e-2', 'e-3'] }
    await renderForm()
    await fillRequired()
    await userEvent.click(screen.getByText('pick adminIds'))
    await userEvent.click(screen.getByText('pick agentIds'))

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Create' }))

    // Assert
    expect(mockCreate).toHaveBeenCalledWith(
      expect.objectContaining({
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
    mockPicks = { adminIds: ['e-1'], agentIds: ['e-1'] }
    await renderForm()
    await fillRequired()
    await userEvent.click(screen.getByText('pick adminIds'))
    await userEvent.click(screen.getByText('pick agentIds'))

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Create' }))

    // Assert
    expect(
      await screen.findByText(
        'Someone holds one role on a desk: a Desk Admin already does everything an agent does.',
      ),
    ).toBeInTheDocument()
    expect(mockCreate).not.toHaveBeenCalled()
  })

  it('marks the name when the API refuses it', async () => {
    // Arrange
    mockError.mockClear()
    mockCreate.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { Name: ['A desk with this name already exists.'] },
          }),
        ),
    })
    const onFormComplete = vi.fn()
    await renderForm(onFormComplete)
    await fillRequired()

    // Act
    await act(() =>
      userEvent.click(screen.getByRole('button', { name: 'Create' })),
    )

    // Assert
    expect(
      await screen.findByText('A desk with this name already exists.'),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(failedSubmits('Failed to create the desk.'))(
    'stays open when the create fails: %s',
    async (_, error, shown) => {
      // Arrange
      mockError.mockClear()
      mockCreate.mockReturnValue({ unwrap: () => Promise.reject(error) })
      const onFormComplete = vi.fn()
      await renderForm(onFormComplete)
      await fillRequired()

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Create' }))

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(onFormComplete).not.toHaveBeenCalled()
    },
  )
})
