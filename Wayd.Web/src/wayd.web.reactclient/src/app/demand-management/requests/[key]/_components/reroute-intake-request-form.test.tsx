import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import { IntakeDeskVisibility } from '@/src/services/api/wayd.schemas'
import RerouteIntakeRequestForm, {
  wideningNotice,
} from './reroute-intake-request-form'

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

const desk = (
  id: string,
  name: string,
  visibility: IntakeDeskVisibility,
  overrides: Record<string, unknown> = {},
) => ({
  id,
  key: 1,
  name,
  visibility,
  isOpen: true,
  members: [],
  ...overrides,
})

const mockReroute = vi.fn()
const arrival = (defaultStatusId?: string) => ({
  data: {
    statuses: [
      { id: 's-submitted', name: 'Submitted' },
      { id: 's-review', name: 'In Review' },
    ],
    defaultStatusId,
  },
  isFetching: false,
})
const mockArrival = vi.fn((_args?: { deskId: string }): any =>
  arrival('s-submitted'),
)
const mockDesks = [
  desk('d-private', 'Security', IntakeDeskVisibility.Private),
  desk('d-open', 'Product delivery', IntakeDeskVisibility.Open, {
    members: [{ employee: { id: 'e-7', key: 7, name: 'Casey Agent' } }],
  }),
  desk('d-closed', 'Retired desk', IntakeDeskVisibility.Private, {
    isOpen: false,
  }),
  desk('d-other-private', 'Legal', IntakeDeskVisibility.Private),
  desk('d-summary', 'Finance', IntakeDeskVisibility.SummaryOnly),
]
vi.mock(
  import('@/src/store/features/demand-management/demand-management-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useRerouteIntakeRequestMutation: () => [mockReroute],
      useGetIntakeDesksQuery: () => ({ data: mockDesks }),
      useGetIntakeRequestArrivalStatusesQuery: (args: { deskId: string }) =>
        mockArrival(args),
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

const request = (assignee?: { id: string; name: string }) =>
  ({
    summary: {
      id: 'r-42',
      key: 42,
      desk: { id: 'd-private', key: 1, name: 'Security' },
      assignee,
    },
    canReroute: true,
  }) as any

const renderForm = async (r = request()) =>
  await act(async () =>
    render(
      <RerouteIntakeRequestForm
        request={r}
        onFormComplete={vi.fn()}
        onFormCancel={vi.fn()}
      />,
    ),
  )

// The desk is the first choice; the status it arrives in appears once a desk is chosen.
const chooseDesk = async (name: string) => {
  await userEvent.click(screen.getAllByRole('combobox')[0])
  await userEvent.click(await screen.findByTitle(name))
}

const submit = async () => {
  await userEvent.click(screen.getByRole('button', { name: 'Move' }))
}

describe('wideningNotice', () => {
  it.each([
    [IntakeDeskVisibility.Open, IntakeDeskVisibility.Private],
    [IntakeDeskVisibility.SummaryOnly, IntakeDeskVisibility.Private],
    [IntakeDeskVisibility.Private, IntakeDeskVisibility.Private],
  ])('says nothing for a move from %s to %s', (from, to) => {
    // Act
    const notice = wideningNotice(from, to)

    // Assert
    expect(notice).toBeNull()
  })

  it('names the summary and its history for a private request reaching a summary-only desk', () => {
    // Act
    const notice = wideningNotice(
      IntakeDeskVisibility.Private,
      IntakeDeskVisibility.SummaryOnly,
    )

    // Assert
    expect(notice).toBe(
      'Everyone who can view requests will see its title, requester, channel, need-by date and assignee, with earlier titles, past assignees and every desk it has been on, including this one.',
    )
  })

  it('names the whole request and its full history for a private request reaching an open desk', () => {
    // Act
    const notice = wideningNotice(
      IntakeDeskVisibility.Private,
      IntakeDeskVisibility.Open,
    )

    // Assert
    expect(notice).toBe(
      'Everyone who can view requests will see the whole request: its title, requester, channel, need-by date and assignee, with earlier titles, past assignees and every desk it has been on, including this one; and its description, expected benefits and participants, who submitted it and where it came from, earlier versions of the description, and who made each change in its history.',
    )
  })

  it('names the detail, participants and their history for a summary-only request reaching an open desk', () => {
    // Act
    const notice = wideningNotice(
      IntakeDeskVisibility.SummaryOnly,
      IntakeDeskVisibility.Open,
    )

    // Assert
    expect(notice).toBe(
      'Everyone who can view requests will see its description, expected benefits and participants, who submitted it and where it came from, earlier versions of the description, and who made each change in its history.',
    )
  })
})

describe('RerouteIntakeRequestForm', () => {
  beforeEach(() => {
    mockReroute.mockReset()
    mockError.mockClear()
    mockReroute.mockReturnValue({ unwrap: () => Promise.resolve() })
    mockArrival.mockImplementation(() => arrival('s-submitted'))
  })

  it('offers only other desks that are open to new requests', async () => {
    // Arrange
    await renderForm()

    // Act
    await userEvent.click(screen.getByRole('combobox'))

    // Assert
    expect(await screen.findByTitle('Product delivery')).toBeInTheDocument()
    expect(screen.queryByTitle('Retired desk')).not.toBeInTheDocument()
    expect(screen.queryByTitle('Security')).not.toBeInTheDocument()
  })

  it('moves to an equally private desk without asking for confirmation', async () => {
    // Arrange
    await renderForm()
    await chooseDesk('Legal')

    // Act
    await submit()

    // Assert
    expect(screen.queryByText(/is less private than/)).not.toBeInTheDocument()
    expect(mockReroute).toHaveBeenCalledWith({
      requestId: 'r-42',
      deskId: 'd-other-private',
      statusId: 's-submitted',
      confirmWiderVisibility: false,
    })
  })

  it('refuses a move to a less private desk until it is confirmed', async () => {
    // Arrange
    await renderForm()
    await chooseDesk('Product delivery')

    // Act
    await submit()

    // Assert
    expect(
      screen.getByText('Product delivery is less private than Security'),
    ).toBeInTheDocument()
    // jsdom never runs the error message's entry animation, so the field's invalid state stands for it.
    expect(mockReroute).not.toHaveBeenCalled()
    expect(
      screen.getByRole('checkbox', {
        name: 'I understand this makes the request visible to more people',
      }),
    ).toHaveAttribute('aria-invalid', 'true')
  })

  it('sends the confirmation once the mover gives it', async () => {
    // Arrange
    await renderForm()
    await chooseDesk('Product delivery')
    await userEvent.click(
      screen.getByRole('checkbox', {
        name: 'I understand this makes the request visible to more people',
      }),
    )

    // Act
    await submit()

    // Assert
    expect(mockReroute).toHaveBeenCalledWith({
      requestId: 'r-42',
      deskId: 'd-open',
      statusId: 's-submitted',
      confirmWiderVisibility: true,
    })
  })

  it('asks again when the mover changes to another less private desk after confirming', async () => {
    // Arrange — the confirmation covered what Finance exposes; Product delivery exposes more
    await renderForm()
    await chooseDesk('Finance')
    await userEvent.click(
      screen.getByRole('checkbox', {
        name: 'I understand this makes the request visible to more people',
      }),
    )
    await chooseDesk('Product delivery')

    // Act
    await submit()

    // Assert
    expect(mockReroute).not.toHaveBeenCalled()
    expect(
      screen.getByRole('checkbox', {
        name: 'I understand this makes the request visible to more people',
      }),
    ).not.toBeChecked()
  })

  it('warns that an assignee who does not work the new desk will be unassigned', async () => {
    // Arrange
    await renderForm(request({ id: 'e-1', name: 'Avery Owner' }))

    // Act
    await chooseDesk('Legal')

    // Assert
    expect(
      screen.getByText(
        'Avery Owner does not work Legal, so the request will be unassigned.',
      ),
    ).toBeInTheDocument()
  })

  it('sends the status the mover chose for the request to arrive in', async () => {
    // Arrange
    await renderForm()
    await chooseDesk('Legal')
    await userEvent.click(screen.getAllByRole('combobox')[1])
    await userEvent.click(await screen.findByTitle('In Review'))

    // Act
    await submit()

    // Assert
    expect(mockReroute).toHaveBeenCalledWith(
      expect.objectContaining({
        deskId: 'd-other-private',
        statusId: 's-review',
      }),
    )
  })

  it('asks for the arrival status when nothing on the new desk matches the one it holds', async () => {
    // Arrange
    mockArrival.mockImplementation(() => arrival(undefined))
    await renderForm()
    await chooseDesk('Legal')

    // Act
    await submit()

    // Assert
    expect(mockReroute).not.toHaveBeenCalled()
    expect(screen.getAllByRole('combobox')[1]).toHaveAttribute(
      'aria-invalid',
      'true',
    )
  })

  it('starts the arrival status again from the new desk when the desk changes', async () => {
    // Arrange — each desk's workflow matches the request to a different status
    mockArrival.mockImplementation((args) =>
      arrival(args?.deskId === 'd-open' ? 's-review' : 's-submitted'),
    )
    await renderForm()
    await chooseDesk('Legal')

    // Act
    await chooseDesk('Product delivery')
    await userEvent.click(
      screen.getByRole('checkbox', {
        name: 'I understand this makes the request visible to more people',
      }),
    )
    await submit()

    // Assert
    expect(mockReroute).toHaveBeenCalledWith(
      expect.objectContaining({ deskId: 'd-open', statusId: 's-review' }),
    )
  })

  it('says so when the statuses of the new desk cannot be loaded', async () => {
    // Arrange
    mockArrival.mockImplementation(() => ({
      data: undefined,
      isFetching: false,
      isError: true,
    }))
    await renderForm()

    // Act
    await chooseDesk('Legal')

    // Assert
    expect(
      screen.getByText(
        'The statuses this request can arrive in on that desk could not be loaded.',
      ),
    ).toBeInTheDocument()
  })

  it('marks the field a 422 names', async () => {
    // Arrange
    mockReroute.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { DeskId: ['That desk is closed to new requests.'] },
          }),
        ),
    })
    await renderForm()
    await chooseDesk('Legal')

    // Act
    await act(async () => {
      await userEvent.click(screen.getByRole('button', { name: 'Move' }))
    })

    // Assert
    expect(
      await screen.findByText('That desk is closed to new requests.'),
    ).toBeInTheDocument()
  })

  it.each(failedSubmits('Failed to move the request.'))(
    'stays open when the save fails: %s',
    async (_, error, shown) => {
      // Arrange
      mockReroute.mockReturnValue({ unwrap: () => Promise.reject(error) })
      await renderForm()
      await chooseDesk('Legal')

      // Act
      await act(async () => {
        await userEvent.click(screen.getByRole('button', { name: 'Move' }))
      })

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockError).toHaveBeenCalledTimes(1)
    },
  )
})
