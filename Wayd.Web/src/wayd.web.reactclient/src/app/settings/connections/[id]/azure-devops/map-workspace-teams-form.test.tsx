import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import MapAzdoWorkspaceTeamsForm from './map-workspace-teams-form'

const mockMap = vi.fn()
const mockError = vi.fn()
const mockSuccess = vi.fn()
// One object, as the real context gives: the form's effects depend on it.
const mockMessage = { error: mockError, success: mockSuccess }
const mockHasPermissionClaim = vi.fn((_: string) => true)

interface QueryState {
  data?: unknown[]
  error?: unknown
  isFetching: boolean
}
let mockTeamsQuery: QueryState
let mockTeamOptionsQuery: QueryState

// Only the permission check the hook makes.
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
      useMessage: () => mockMessage,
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

// The project's teams and the save, so their results can be chosen.
vi.mock(
  import('@/src/store/features/app-integration/azdo-integration-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetAzdoConnectionTeamsQuery: () => mockTeamsQuery,
      useMapAzdoConnectionTeamsMutation: () => [mockMap],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/app-integration/azdo-integration-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/app-integration/azdo-integration-api')
    >),
  }),
)

// The Wayd teams a project's team can map to.
vi.mock(
  import('@/src/store/features/organizations/team-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetTeamOptionsQuery: () => mockTeamOptionsQuery,
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/organizations/team-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/organizations/team-api')
    >),
  }),
)

const azdoTeams = [
  { workspaceId: 'project-1', teamId: 'azdo-b', teamName: 'Beta Team' },
  {
    workspaceId: 'project-1',
    teamId: 'azdo-a',
    teamName: 'Alpha Team',
    internalTeamId: 'team-7',
  },
]

const onFormSave = vi.fn()
const onFormCancel = vi.fn()

const renderForm = async () =>
  await act(async () =>
    render(
      <MapAzdoWorkspaceTeamsForm
        connectionId="connection-1"
        workspaceId="project-1"
        workspaceName="Mobile"
        onFormSave={onFormSave}
        onFormCancel={onFormCancel}
      />,
    ),
  )

const saveButton = () => screen.getByRole('button', { name: 'Save' })

describe('MapAzdoWorkspaceTeamsForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockReturnValue(true)
    mockTeamsQuery = { data: azdoTeams, isFetching: false }
    mockTeamOptionsQuery = {
      data: [{ value: 'team-7', label: 'Platform' }],
      isFetching: false,
    }
    mockMap.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it('saves every team of the project, in name order, and closes', async () => {
    // Arrange
    await renderForm()

    // Act
    await userEvent.click(saveButton())

    // Assert
    expect(mockMap).toHaveBeenCalledWith({
      connectionId: 'connection-1',
      teamMappings: [
        {
          workspaceId: 'project-1',
          teamId: 'azdo-a',
          internalTeamId: 'team-7',
        },
        {
          workspaceId: 'project-1',
          teamId: 'azdo-b',
          internalTeamId: undefined,
        },
      ],
    })
    expect(onFormSave).toHaveBeenCalledTimes(1)
  })

  it('marks the mapping a 422 names by its place in the list', async () => {
    // Arrange
    mockMap.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: {
              'TeamMappings[1].InternalTeamId': ['The team is not valid.'],
            },
          }),
        ),
    })
    await renderForm()

    // Act
    await userEvent.click(saveButton())

    // Assert
    expect(
      await screen.findByText('The team is not valid.'),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
    expect(onFormSave).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits('An error occurred while updating workspace team mappings.'),
  )('%s once and stays open', async (_, error, toast) => {
    // Arrange
    mockMap.mockReturnValue({ unwrap: () => Promise.reject(error) })
    await renderForm()

    // Act
    await userEvent.click(saveButton())

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onFormSave).not.toHaveBeenCalled()
  })

  it.each([
    ['the project teams', () => (mockTeamsQuery.isFetching = true)],
    ['the Wayd teams', () => (mockTeamOptionsQuery.isFetching = true)],
  ])('holds Save while %s reload', async (_, reload) => {
    // Arrange
    reload()

    // Act
    await renderForm()

    // Assert
    expect(saveButton()).toBeDisabled()
  })

  it.each([
    [
      'the project teams',
      () => (mockTeamsQuery.error = refused({ status: 500 })),
      'Failed to load the Azure DevOps teams.',
    ],
    [
      'the Wayd teams',
      () => (mockTeamOptionsQuery.error = refused({ status: 500 })),
      'Failed to load the Wayd teams.',
    ],
  ])('closes with a toast when %s fail to load', async (_, fail, toast) => {
    // Arrange
    fail()

    // Act
    await renderForm()

    // Assert
    expect(mockError).toHaveBeenCalledWith(toast)
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onFormCancel).toHaveBeenCalledTimes(1)
    expect(mockMap).not.toHaveBeenCalled()
  })
})
