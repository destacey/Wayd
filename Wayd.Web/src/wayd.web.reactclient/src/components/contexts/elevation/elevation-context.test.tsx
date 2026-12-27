import { act, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { configureStore } from '@reduxjs/toolkit'
import { Provider } from 'react-redux'
import type {
  AccessElevationDto,
  ElevationArea,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '@/src/store/features/apiSlice'
import { asInstant, toInstant } from '@/src/utils/instant'

const mockGet = vi.fn()
const mockStart = vi.fn()
const mockAddAreas = vi.fn()
const mockEnd = vi.fn()
vi.mock('@/src/services/api/elevation', () => ({
  elevationGet: () => mockGet(),
  elevationStart: (request: unknown) => mockStart(request),
  elevationAddAreas: (request: unknown) => mockAddAreas(request),
  elevationEnd: () => mockEnd(),
}))

const mockRefreshOnce = vi.fn()
vi.mock('@/src/services/api-fetch', () => ({
  refreshOnce: () => mockRefreshOnce(),
}))

const mockRefreshUser = vi.fn()
let mockClaims = new Set<string>()
vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({
    hasPermissionClaim: (claim: string) => mockClaims.has(claim),
    // A new function each render, so only the guard stops a second refresh.
    refreshUser: () => mockRefreshUser(),
  }),
}))

const mockMessage = { success: vi.fn(), error: vi.fn() }
vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => mockMessage,
}))

vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

vi.mock(import('@/src/services/api/messaging'), async (importOriginal) => ({
  ...(await importOriginal()),
  messagingGetDeadLetterById: () => mockDeadLetter(),
}))

vi.mock('@/src/services/api/search', () => ({
  searchSearch: () => mockSearch(),
}))

let mockPathname = '/'
vi.mock('next/navigation', () => ({ usePathname: () => mockPathname }))

import { useState } from 'react'
import {
  type DiscussionTarget,
  discussionTag,
} from '@/src/store/features/common/discussion-tags'
import { useGetDeadLetterByIdQuery } from '@/src/store/features/admin/messaging-api'
import { QueryTags } from '@/src/store/features/query-tags'
import { useGlobalSearchQuery } from '@/src/store/features/search/search-api'
import {
  ElevationPollingInterval,
  useEndElevationMutation,
} from '@/src/store/features/user-management/elevation-api'
import useElevation, {
  ElevationPage,
  ElevationProvider,
  useReloadOnElevation,
} from '.'

const elevation = (
  active: ElevationArea[] = [],
  available: ElevationArea[] = ['Roadmaps', 'StoryMaps'],
  endsAt = toInstant(new Date(Date.now() + 3_600_000)),
): AccessElevationDto => ({
  availableAreas: available.map((code) => ({
    code,
    name: code === 'StoryMaps' ? 'Story Maps' : code,
    permission: `Permissions.${code}.Administer`,
  })),
  durations: [
    { code: 'OneHour', name: '1 hour' },
    { code: 'FourHours', name: '4 hours' },
  ],
  active: active.length
    ? {
        areas: active,
        reason: 'Clean up',
        startedAt: asInstant('2026-12-26T09:00:00Z'),
        endsAt,
      }
    : null,
})

const mockRoadmaps = vi.fn()
const mockProject = vi.fn()
const mockSlowReport = vi.fn()
const mockNotes = vi.fn()
const mockSearch = vi.fn()
const mockDeadLetter = vi.fn()
const probeApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    probeRoadmaps: builder.query<string, void>({
      queryFn: async () => {
        const data = mockRoadmaps()
        return data === undefined ? { error: 'Not found' } : { data }
      },
      providesTags: [QueryTags.Roadmap],
    }),
    probeProject: builder.query<string, void>({
      queryFn: async () => ({ data: await mockProject() }),
      providesTags: [QueryTags.Project],
    }),
    probeSlowReport: builder.query<string, void>({
      queryFn: async () => ({ data: await mockSlowReport() }),
      providesTags: [QueryTags.Forecast],
    }),
    probeNotes: builder.query<string, DiscussionTarget>({
      queryFn: async (target) => mockNotes(target),
      providesTags: (_result, _error, target) => [discussionTag(target)],
    }),
  }),
})

const Page = () => {
  const { data } = probeApi.useProbeRoadmapsQuery()
  const { active, openElevation, openElevationFor } = useElevation()
  return (
    <>
      <div data-testid="roadmaps">{data}</div>
      <div data-testid="active">{active?.areas.join() ?? 'none'}</div>
      <button onClick={openElevation}>Open</button>
      <button onClick={() => openElevationFor('StoryMaps')}>
        Open Story Maps
      </button>
    </>
  )
}

/** Shows a skeleton without data, as record pages do. */
const ProjectPage = () => {
  const { data, isLoading } = probeApi.useProbeProjectQuery()
  if (isLoading) return <div>Loading</div>
  return (
    <>
      <div data-testid="project">{data}</div>
      <input aria-label="Health check" />
    </>
  )
}

const EndButton = () => {
  const [end] = useEndElevationMutation()
  return <button onClick={() => end()}>End Now</button>
}

const SlowReport = () => <>{probeApi.useProbeSlowReportQuery().data}</>

const Notes = (target: DiscussionTarget) => (
  <div data-testid={target.channelType}>
    {probeApi.useProbeNotesQuery(target).data}
  </div>
)

const Search = () => {
  const { data } = useGlobalSearchQuery({ query: 'plan' })
  return <div data-testid="search">{JSON.stringify(data)}</div>
}

const FailedMessage = () => {
  const { data } = useGetDeadLetterByIdQuery('m-1')
  return <div data-testid="message">{data?.body}</div>
}

const NotFound = () => {
  useReloadOnElevation()
  return <div>Resource not found</div>
}

/** Stays on not found once it has got there, as Next.js does. */
const PrivateRecord = () => {
  const { data, isLoading } = probeApi.useProbeRoadmapsQuery()
  const [gone, setGone] = useState(false)
  if (!gone && !isLoading && !data) setGone(true)
  return gone ? <NotFound /> : <div>{data}</div>
}

const renderPage = (page = <Page />) => {
  const store = configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })
  render(
    <Provider store={store}>
      <ElevationProvider>
        <ElevationPage>{page}</ElevationPage>
      </ElevationProvider>
    </Provider>,
  )
  return store
}

const refetchElevation = (store: ReturnType<typeof renderPage>) =>
  act(async () => {
    store.dispatch(
      apiSlice.util.invalidateTags(['UserManagement.AccessElevation' as never]),
    )
  })

describe('ElevationProvider', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockClaims = new Set()
    mockPathname = '/'
    mockRefreshOnce.mockResolvedValue({})
    mockRoadmaps.mockReturnValue('Public')
    mockProject.mockResolvedValue('Project')
    mockEnd.mockResolvedValue(undefined)
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('refreshes the token and reloads the page data when another browser turns access on', async () => {
    // Arrange
    mockGet.mockResolvedValue(elevation())
    const store = renderPage()
    await waitFor(() =>
      expect(screen.getByTestId('roadmaps')).toHaveTextContent('Public'),
    )

    // Act
    mockGet.mockResolvedValue(elevation(['Roadmaps']))
    mockRoadmaps.mockReturnValue('Public and private')
    await refetchElevation(store)

    // Assert
    await waitFor(() =>
      expect(screen.getByTestId('roadmaps')).toHaveTextContent(
        'Public and private',
      ),
    )
    expect(screen.getByTestId('active')).toHaveTextContent('Roadmaps')
    expect(mockRefreshUser).toHaveBeenCalled()
  })

  it('drops what elevation showed when the time runs out', async () => {
    // Arrange
    vi.useFakeTimers({ shouldAdvanceTime: true })
    mockClaims = new Set(['Permissions.Roadmaps.Administer'])
    mockRoadmaps.mockReturnValue('Public and private')
    mockGet.mockResolvedValue(
      elevation(
        ['Roadmaps'],
        undefined,
        toInstant(new Date(Date.now() + 30_000)),
      ),
    )
    renderPage()
    await waitFor(() =>
      expect(screen.getByTestId('active')).toHaveTextContent('Roadmaps'),
    )

    // Act
    mockGet.mockResolvedValue(elevation())
    mockRoadmaps.mockReturnValue('Public')
    await act(() => vi.advanceTimersByTimeAsync(32_000))

    // Assert
    await waitFor(() =>
      expect(screen.getByTestId('active')).toHaveTextContent('none'),
    )
    await waitFor(() =>
      expect(screen.getByTestId('roadmaps').textContent).toBe('Public'),
    )
    expect(mockRefreshOnce).toHaveBeenCalled()
  })

  it.each([
    ['turns on', [], ['Roadmaps']],
    ['grows', ['Roadmaps'], ['Roadmaps', 'StoryMaps']],
    ['ends', ['Roadmaps'], []],
  ] as [string, ElevationArea[], ElevationArea[]][])(
    'reloads another page without losing what is typed on it when access %s',
    async (_, before, after) => {
      // Arrange
      mockGet.mockResolvedValue(elevation(before))
      const store = renderPage(<ProjectPage />)
      fireEvent.change(await screen.findByLabelText('Health check'), {
        target: { value: 'On track' },
      })
      await waitFor(() => expect(mockGet).toHaveBeenCalled())

      // Act
      mockGet.mockResolvedValue(elevation(after))
      mockProject.mockResolvedValue('Project, reloaded')
      await refetchElevation(store)

      // Assert
      await waitFor(() =>
        expect(screen.getByTestId('project')).toHaveTextContent('reloaded'),
      )
      expect(screen.getByLabelText('Health check')).toHaveValue('On track')
    },
  )

  it('takes a private record off the screen even when reloading it is refused', async () => {
    // Arrange
    mockGet.mockResolvedValue(elevation(['Roadmaps']))
    mockRoadmaps.mockReturnValue('Public and private')
    const store = renderPage()
    await waitFor(() =>
      expect(screen.getByTestId('roadmaps')).toHaveTextContent('private'),
    )

    // Act
    mockGet.mockResolvedValue(elevation())
    mockRoadmaps.mockReturnValue(undefined)
    await refetchElevation(store)

    // Assert
    await waitFor(() =>
      expect(screen.getByTestId('roadmaps')).toBeEmptyDOMElement(),
    )
  })

  it('ends at once, without waiting for a slow request', async () => {
    // Arrange
    mockClaims = new Set(['Permissions.Roadmaps.Administer'])
    mockGet.mockResolvedValue(elevation(['Roadmaps']))
    mockSlowReport.mockReturnValue(new Promise(() => {}))
    renderPage(
      <>
        <Page />
        <EndButton />
        <SlowReport />
      </>,
    )
    await waitFor(() =>
      expect(screen.getByTestId('active')).toHaveTextContent('Roadmaps'),
    )
    mockRoadmaps.mockReturnValue('Without private')

    // Act
    fireEvent.click(screen.getByText('End Now'))

    // Assert
    await waitFor(() =>
      expect(screen.getByTestId('active')).toHaveTextContent('none'),
    )
    await waitFor(() =>
      expect(screen.getByTestId('roadmaps')).toHaveTextContent(
        'Without private',
      ),
    )
    expect(mockGet).toHaveBeenCalledTimes(1)
  })

  it('opens a record that read as not found once access is on', async () => {
    // Arrange
    mockGet.mockResolvedValue(elevation())
    mockRoadmaps.mockReturnValue(undefined)
    const store = renderPage(<PrivateRecord />)
    expect(await screen.findByText('Resource not found')).toBeInTheDocument()

    // Act
    mockGet.mockResolvedValue(elevation(['Roadmaps']))
    mockRoadmaps.mockReturnValue('Private roadmap')
    await refetchElevation(store)

    // Assert
    expect(await screen.findByText('Private roadmap')).toBeInTheDocument()
  })

  it.each([
    ['is refused', () => Promise.reject(new Error('Offline'))],
    ['never answers', () => new Promise(() => {})],
  ])(
    'ends access when time runs out even if the server %s',
    async (_, answer) => {
      // Arrange
      vi.useFakeTimers({ shouldAdvanceTime: true })
      mockRoadmaps.mockReturnValue('Public and private')
      mockGet.mockResolvedValue(
        elevation(
          ['Roadmaps'],
          undefined,
          toInstant(new Date(Date.now() + 30_000)),
        ),
      )
      renderPage()
      await waitFor(() =>
        expect(screen.getByTestId('active')).toHaveTextContent('Roadmaps'),
      )

      // Act
      mockGet.mockImplementation(answer)
      mockRoadmaps.mockReturnValue(undefined)
      await act(() => vi.advanceTimersByTimeAsync(40_000))

      // Assert
      expect(screen.getByTestId('active')).toHaveTextContent('none')
      expect(screen.getByTestId('roadmaps')).toBeEmptyDOMElement()
    },
  )

  it('clears the conversations on intake requests, and no others, when Demand Management ends', async () => {
    // Arrange
    mockGet.mockResolvedValue(elevation(['DemandManagement']))
    mockNotes.mockResolvedValue({ data: 'Agents only' })
    const store = renderPage(
      <>
        <Notes channelType="demand.intake-request" ownerId="r-1" />
        <Notes channelType="ppm.project" ownerId="p-1" />
      </>,
    )
    await waitFor(() =>
      expect(screen.getByTestId('ppm.project')).toHaveTextContent('Agents'),
    )
    await waitFor(() => expect(mockGet).toHaveBeenCalled())

    // Act
    mockGet.mockResolvedValue(elevation())
    mockNotes.mockResolvedValue({ error: 'Refused' })
    await refetchElevation(store)

    // Assert
    await waitFor(() =>
      expect(screen.getByTestId('demand.intake-request')).toBeEmptyDOMElement(),
    )
    expect(screen.getByTestId('ppm.project')).toHaveTextContent('Agents only')
  })

  it('searches again when access turns on, and drops the results when it ends', async () => {
    // Arrange
    mockGet.mockResolvedValue(elevation())
    mockSearch.mockResolvedValue({ found: 'Public' })
    const store = renderPage(<Search />)
    await waitFor(() =>
      expect(screen.getByTestId('search')).toHaveTextContent('Public'),
    )

    // Act
    mockGet.mockResolvedValue(elevation(['Roadmaps']))
    mockSearch.mockResolvedValue({ found: 'Private' })
    await refetchElevation(store)
    await waitFor(() =>
      expect(screen.getByTestId('search')).toHaveTextContent('Private'),
    )
    mockGet.mockResolvedValue(elevation())
    mockSearch.mockRejectedValue(new Error('Refused'))
    await refetchElevation(store)

    // Assert
    await waitFor(() =>
      expect(screen.getByTestId('search')).toBeEmptyDOMElement(),
    )
  })

  it.each(['DemandManagement', 'Roadmaps'] as const)(
    'drops the content of a failed message when %s ends',
    async (area) => {
      // Arrange
      mockGet.mockResolvedValue(elevation([area], [area]))
      mockDeadLetter.mockResolvedValue({ body: 'Private title' })
      const store = renderPage(<FailedMessage />)
      await waitFor(() =>
        expect(screen.getByTestId('message')).toHaveTextContent(
          'Private title',
        ),
      )

      // Act
      mockGet.mockResolvedValue(elevation([], [area]))
      mockDeadLetter.mockRejectedValue(new Error('Refused'))
      await refetchElevation(store)

      // Assert
      await waitFor(() =>
        expect(screen.getByTestId('message')).toBeEmptyDOMElement(),
      )
    },
  )

  it('asks again after a failed first request, and only then', async () => {
    // Arrange
    vi.useFakeTimers({ shouldAdvanceTime: true })
    mockGet.mockRejectedValueOnce(new Error('Unavailable'))
    mockGet.mockResolvedValue(elevation([], []))
    renderPage()
    await waitFor(() => expect(mockGet).toHaveBeenCalledTimes(1))

    // Act
    await act(() => vi.advanceTimersByTimeAsync(ElevationPollingInterval + 100))
    const afterFailure = mockGet.mock.calls.length
    await act(() => vi.advanceTimersByTimeAsync(3 * ElevationPollingInterval))

    // Assert: this user can elevate nothing, so one answer is enough
    expect(afterFailure).toBe(2)
    expect(mockGet).toHaveBeenCalledTimes(2)
  })

  it('refreshes a token that still disagrees only once per answer', async () => {
    // Arrange: the claims never catch up
    mockGet.mockResolvedValue(elevation(['Roadmaps']))

    // Act
    renderPage()
    await waitFor(() => expect(mockRefreshUser).toHaveBeenCalled())
    // Opening the form renders the provider again, with the same answer.
    fireEvent.click(screen.getByText('Open'))
    expect(await screen.findByRole('dialog')).toBeInTheDocument()

    // Assert
    expect(mockRefreshOnce).toHaveBeenCalledTimes(1)
  })

  it('leaves the token and the page alone when nothing changed', async () => {
    // Arrange
    mockGet.mockResolvedValue(elevation())
    const store = renderPage()
    await waitFor(() => expect(mockRoadmaps).toHaveBeenCalledTimes(1))

    // Act
    await refetchElevation(store)
    await waitFor(() => expect(mockGet).toHaveBeenCalledTimes(2))

    // Assert
    expect(mockRefreshOnce).not.toHaveBeenCalled()
    expect(mockRoadmaps).toHaveBeenCalledTimes(1)
  })

  it('starts the chosen areas with one reason, preselecting the area of the page', async () => {
    // Arrange
    mockPathname = '/planning/story-maps/12'
    mockGet.mockResolvedValue(elevation())
    mockStart.mockResolvedValue(elevation(['Roadmaps', 'StoryMaps']))
    renderPage()
    await waitFor(() => expect(mockGet).toHaveBeenCalled())
    await waitFor(() => {
      fireEvent.click(screen.getByText('Open'))
      expect(screen.getByRole('dialog')).toBeInTheDocument()
    })

    // Act
    expect(screen.getByRole('checkbox', { name: /Story Maps/ })).toBeChecked()
    expect(screen.getByRole('checkbox', { name: /Roadmaps/ })).not.toBeChecked()
    fireEvent.click(screen.getByRole('checkbox', { name: 'All areas' }))
    fireEvent.change(screen.getByRole('textbox'), {
      target: { value: 'Clean up' },
    })
    fireEvent.click(screen.getByRole('radio', { name: '4 hours' }))
    await waitFor(() =>
      expect(screen.getByRole('button', { name: 'Turn On' })).toBeEnabled(),
    )
    fireEvent.click(screen.getByRole('button', { name: 'Turn On' }))

    // Assert
    await waitFor(() =>
      expect(mockStart).toHaveBeenCalledWith({
        areas: ['Roadmaps', 'StoryMaps'],
        reason: 'Clean up',
        duration: 'FourHours',
      }),
    )
    await waitFor(() =>
      expect(mockMessage.success).toHaveBeenCalledWith('Admin access is on.'),
    )
  })

  it.each([
    ['nothing is on', [], 'Turn On Admin Access'],
    ['another area is on', ['Roadmaps'], 'Add Areas'],
  ] as const)(
    'opens for a given area, whatever the page, while %s',
    async (_, active, title) => {
      // Arrange
      mockPathname = '/planning/roadmaps/12'
      mockGet.mockResolvedValue(
        elevation([...active], ['Roadmaps', 'StoryMaps', 'PlanningPoker']),
      )
      renderPage()
      await waitFor(() => expect(mockGet).toHaveBeenCalled())

      // Act
      await waitFor(() => {
        fireEvent.click(screen.getByText('Open Story Maps'))
        expect(screen.getByRole('dialog')).toBeInTheDocument()
      })

      // Assert
      expect(screen.getByRole('dialog')).toHaveTextContent(title)
      expect(screen.getByRole('checkbox', { name: /Story Maps/ })).toBeChecked()
      expect(
        screen.getByRole('checkbox', { name: /PlanningPoker/ }),
      ).not.toBeChecked()
    },
  )

  it('offers only the areas not yet on, with no reason or duration, while access is on', async () => {
    // Arrange
    mockClaims = new Set(['Permissions.Roadmaps.Administer'])
    mockGet.mockResolvedValue(elevation(['Roadmaps']))
    mockAddAreas.mockResolvedValue(elevation(['Roadmaps', 'StoryMaps']))
    renderPage()
    await waitFor(() =>
      expect(screen.getByTestId('active')).toHaveTextContent('Roadmaps'),
    )

    // Act
    fireEvent.click(screen.getByText('Open'))
    fireEvent.click(await screen.findByRole('checkbox', { name: /Story Maps/ }))
    await waitFor(() =>
      expect(screen.getByRole('button', { name: 'Add' })).toBeEnabled(),
    )
    expect(screen.queryByRole('checkbox', { name: /Roadmaps/ })).toBeNull()
    expect(screen.queryByRole('textbox')).toBeNull()
    fireEvent.click(screen.getByRole('button', { name: 'Add' }))

    // Assert
    await waitFor(() =>
      expect(mockAddAreas).toHaveBeenCalledWith({ areas: ['StoryMaps'] }),
    )
  })
})
