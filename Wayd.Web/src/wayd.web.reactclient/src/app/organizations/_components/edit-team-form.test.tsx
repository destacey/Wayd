import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type {
  TeamDetailsDto,
  TeamOfTeamsDetailsDto,
} from '@/src/services/api/wayd.schemas'
import EditTeamForm from './edit-team-form'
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

const mockUpdateTeam = vi.fn()
const mockGetTeam = vi.fn()
vi.mock(import('@/src/services/api/teams'), async (importOriginal) => ({
  ...(await importOriginal()),
  teamsUpdate: (...args: unknown[]) => mockUpdateTeam(...args),
  teamsGetById: (...args: unknown[]) => mockGetTeam(...args),
}))

const mockUpdateTeamOfTeams = vi.fn()
const mockGetTeamOfTeams = vi.fn()
vi.mock(
  import('@/src/services/api/teams-of-teams'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    teamsOfTeamsUpdate: (...args: unknown[]) => mockUpdateTeamOfTeams(...args),
    teamsOfTeamsGetById: (...args: unknown[]) => mockGetTeamOfTeams(...args),
  }),
)

const teamOf = (type: 'Team' | 'Team of Teams') =>
  ({
    id: 'team-2',
    key: 2,
    name: 'Atlas',
    code: 'ATL',
    description: '',
    type,
  }) as TeamDetailsDto | TeamOfTeamsDetailsDto

const renderForm = (type: 'Team' | 'Team of Teams' = 'Team') => {
  const onClose = vi.fn()
  renderWithStore(
    <EditTeamForm team={teamOf(type)} open={true} onClose={onClose} />,
  )
  return onClose
}

const rename = async () => {
  const name = await screen.findByLabelText('Name')
  await userEvent.clear(name)
  await userEvent.type(name, 'Atlas Prime')
}

const submit = () =>
  userEvent.click(screen.getByRole('button', { name: 'Save' }))

describe('EditTeamForm', () => {
  // Not vi.resetAllMocks: that also clears the setup file's matchMedia stub.
  beforeEach(() => {
    for (const mock of [
      mockSuccess,
      mockError,
      mockUpdateTeam,
      mockGetTeam,
      mockUpdateTeamOfTeams,
      mockGetTeamOfTeams,
    ])
      mock.mockReset()
  })

  it.each([
    ['Team', mockUpdateTeam, mockGetTeam],
    ['Team of Teams', mockUpdateTeamOfTeams, mockGetTeamOfTeams],
  ] as const)(
    'closes and reports success when a %s is saved, even if reading it back would fail',
    async (type, update, getById) => {
      // Arrange
      update.mockResolvedValue(undefined)
      getById.mockRejectedValue(refused({ status: 403 }))
      const onClose = renderForm(type)
      await rename()

      // Act
      await submit()

      // Assert
      await waitFor(() => expect(onClose).toHaveBeenCalledWith(true))
      expect(update).toHaveBeenCalledWith(
        'team-2',
        expect.objectContaining({ name: 'Atlas Prime' }),
      )
      expect(getById).not.toHaveBeenCalled()
      expect(mockSuccess).toHaveBeenCalledWith('Team saved.')
      expect(mockError).not.toHaveBeenCalled()
    },
  )

  it('stays open and reports a failed save', async () => {
    // Arrange
    mockUpdateTeam.mockRejectedValue(refused({ status: 500 }))
    const onClose = renderForm()
    await rename()

    // Act
    await submit()

    // Assert
    await waitFor(() =>
      expect(mockError).toHaveBeenCalledWith(
        'An unexpected error occurred while saving.',
      ),
    )
    expect(onClose).not.toHaveBeenCalled()
    expect(mockSuccess).not.toHaveBeenCalled()
  })
})
