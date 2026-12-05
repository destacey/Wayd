import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { VALIDATION_FAILED_MESSAGE } from '@/src/utils/problem-details'
import { ModalCreateTeamForm } from './create-team-form'
import { refused, renderWithStore } from './team-form-test-utils'

const mockSuccess = vi.fn()
const mockError = vi.fn()
// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: mockSuccess,
    error: mockError,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// The editor needs a browser layout jsdom lacks.
vi.mock(import('@/src/components/common/markdown'), async (importOriginal) => ({
  ...(await importOriginal()),
  MarkdownEditor: (() =>
    null) as unknown as typeof import('@/src/components/common/markdown').MarkdownEditor,
}))

vi.mock(import('antd'), async (importOriginal) => ({
  ...(await importOriginal()),
  Modal: (await import('./team-form-test-utils'))
    .ModalStandIn as unknown as typeof import('antd').Modal,
}))

const mockCreateTeam = vi.fn()
const mockGetTeam = vi.fn()
vi.mock(import('@/src/services/api/teams'), async (importOriginal) => ({
  ...(await importOriginal()),
  teamsCreate: (...args: unknown[]) => mockCreateTeam(...args),
  teamsGetById: (...args: unknown[]) => mockGetTeam(...args),
}))

const mockCreateTeamOfTeams = vi.fn()
const mockGetTeamOfTeams = vi.fn()
vi.mock(
  import('@/src/services/api/teams-of-teams'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    teamsOfTeamsCreate: (...args: unknown[]) => mockCreateTeamOfTeams(...args),
    teamsOfTeamsGetById: (...args: unknown[]) => mockGetTeamOfTeams(...args),
  }),
)

const renderForm = (onClose = vi.fn()) => {
  renderWithStore(<ModalCreateTeamForm open={true} onClose={onClose} />)
  return onClose
}

const fillRequired = async (type: 'Team' | 'Team of Teams' = 'Team') => {
  await userEvent.click(screen.getByLabelText(type))
  await userEvent.type(screen.getByLabelText('Name'), 'Atlas')
  await userEvent.type(screen.getByLabelText('Code'), 'ATL')
  await userEvent.type(
    screen.getByLabelText('Active Date'),
    '2026-12-01{enter}',
  )
}

const submit = () =>
  userEvent.click(screen.getByRole('button', { name: 'Create' }))

describe('ModalCreateTeamForm', () => {
  // Not vi.resetAllMocks: that also clears the setup file's matchMedia stub.
  beforeEach(() => {
    for (const mock of [
      mockSuccess,
      mockError,
      mockCreateTeam,
      mockGetTeam,
      mockCreateTeamOfTeams,
      mockGetTeamOfTeams,
    ])
      mock.mockReset()
  })

  it.each([
    ['Team', mockCreateTeam, mockGetTeam],
    ['Team of Teams', mockCreateTeamOfTeams, mockGetTeamOfTeams],
  ] as const)(
    'closes and reports success when a %s is created, even if reading it back would fail',
    async (type, create, getById) => {
      // Arrange
      create.mockResolvedValue({ id: 'team-2', key: 2 })
      getById.mockRejectedValue(refused({ status: 403 }))
      const onClose = renderForm()
      await fillRequired(type)

      // Act
      await submit()

      // Assert
      await waitFor(() => expect(onClose).toHaveBeenCalledWith(true))
      expect(create).toHaveBeenCalledWith(
        expect.objectContaining({ name: 'Atlas', code: 'ATL' }),
      )
      expect(getById).not.toHaveBeenCalled()
      expect(mockSuccess).toHaveBeenCalledWith('Team created.')
      expect(mockError).not.toHaveBeenCalled()
    },
  )

  it('marks the field a 422 names', async () => {
    // Arrange
    mockCreateTeam.mockRejectedValue(
      refused({
        status: 422,
        errors: { Code: ['The code is already taken.'] },
      }),
    )
    const onClose = renderForm()
    await fillRequired()

    // Act
    await submit()

    // Assert
    expect(
      await screen.findByText('The code is already taken.'),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(VALIDATION_FAILED_MESSAGE)
    expect(onClose).not.toHaveBeenCalled()
  })

  it.each([
    [
      'a 409 shows its detail',
      refused({ status: 409, detail: 'A team with this code exists.' }),
      'A team with this code exists.',
    ],
    [
      "a 500 shows the form's message",
      refused({ status: 500, detail: 'SqlException' }),
      'An unexpected error occurred while saving.',
    ],
  ])('stays open and toasts a failure: %s', async (_, error, shown) => {
    // Arrange
    mockCreateTeam.mockRejectedValue(error)
    const onClose = renderForm()
    await fillRequired()

    // Act
    await submit()

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(onClose).not.toHaveBeenCalled()
    expect(mockSuccess).not.toHaveBeenCalled()
  })
})
