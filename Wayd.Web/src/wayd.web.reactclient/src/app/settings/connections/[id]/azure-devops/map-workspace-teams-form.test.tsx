import {
  act,
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react'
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
const mockTeamsQueryArgs = vi.fn()
const mockTeamOptionsQueryArgs = vi.fn()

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
      useGetAzdoConnectionTeamsQuery: (...args: unknown[]) => {
        mockTeamsQueryArgs(...args)
        return mockTeamsQuery
      },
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
      useGetTeamOptionsQuery: (...args: unknown[]) => {
        mockTeamOptionsQueryArgs(...args)
        return mockTeamOptionsQuery
      },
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

const form = () => (
  <MapAzdoWorkspaceTeamsForm
    connectionId="connection-1"
    workspaceId="project-1"
    workspaceName="Mobile"
    onFormSave={onFormSave}
    onFormCancel={onFormCancel}
  />
)

const renderForm = async () => await act(async () => render(form()))

/** Renders the open dialog again, as a change in its queries would. */
const rerenderForm = async (rendered: ReturnType<typeof render>) =>
  await act(async () => rendered.rerender(form()))

/** The row of one Azure DevOps team, holding its name and its Wayd team. */
const rowOf = (teamName: string) =>
  screen.getByDisplayValue(teamName).closest<HTMLElement>('.ant-flex')!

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

    // Assert — the list is in name order, so the second is Beta Team.
    expect(
      await within(rowOf('Beta Team')).findByText('The team is not valid.'),
    ).toBeInTheDocument()
    expect(
      within(rowOf('Alpha Team')).queryByText('The team is not valid.'),
    ).not.toBeInTheDocument()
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
    const rendered = await renderForm()
    fail()

    // Act
    await rerenderForm(rendered)

    // Assert
    expect(mockError).toHaveBeenCalledWith(toast)
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onFormCancel).toHaveBeenCalledTimes(1)
    expect(mockMap).not.toHaveBeenCalled()
  })

  it.each([
    [
      'the project teams',
      () =>
        (mockTeamsQuery = {
          error: refused({ status: 500 }),
          isFetching: false,
        }),
    ],
    [
      'the Wayd teams',
      () =>
        (mockTeamOptionsQuery = {
          error: refused({ status: 500 }),
          isFetching: false,
        }),
    ],
  ])(
    'reloads, rather than closes over, a failure of %s from an earlier opening',
    async (_, failedBefore) => {
      // Arrange
      failedBefore()

      // Act
      await renderForm()

      // Assert
      expect(onFormCancel).not.toHaveBeenCalled()
      expect(mockError).not.toHaveBeenCalled()
      expect(saveButton()).toBeDisabled()
      expect(mockTeamsQueryArgs).toHaveBeenCalledWith(expect.anything(), {
        refetchOnMountOrArgChange: true,
      })
      expect(mockTeamOptionsQueryArgs).toHaveBeenCalledWith(true, {
        refetchOnMountOrArgChange: true,
      })
    },
  )

  it('keeps a picked team when the teams reload, and takes the rest afresh', async () => {
    // Arrange
    const rendered = await renderForm()
    fireEvent.mouseDown(within(rowOf('Beta Team')).getByRole('combobox'))
    // The option in the open list, not the label of Alpha Team's choice.
    const [option] = (await screen.findAllByTitle('Platform')).filter(
      (element) => element.classList.contains('ant-select-item-option'),
    )
    await userEvent.click(option)
    mockTeamsQuery = {
      data: [azdoTeams[0], { ...azdoTeams[1], internalTeamId: 'team-9' }],
      isFetching: false,
    }

    // Act
    await rerenderForm(rendered)
    await userEvent.click(saveButton())

    // Assert
    expect(mockMap).toHaveBeenCalledWith({
      connectionId: 'connection-1',
      teamMappings: [
        {
          workspaceId: 'project-1',
          teamId: 'azdo-a',
          internalTeamId: 'team-9',
        },
        {
          workspaceId: 'project-1',
          teamId: 'azdo-b',
          internalTeamId: 'team-7',
        },
      ],
    })
  })
})
