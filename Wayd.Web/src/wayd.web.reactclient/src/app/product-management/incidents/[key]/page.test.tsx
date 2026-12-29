import { ComponentType, Suspense, act } from 'react'
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { App, Modal } from 'antd'
import { notFound } from 'next/navigation'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import {
  IncidentWorkflowAction,
  ProductStatusAlias,
  StatusCategory,
} from '@/src/services/api/wayd.schemas'
import IncidentDetailsPage from './page'

const incident = {
  id: '01a1d091-2de1-75d3-97d9-34eae573d1fc',
  key: 1,
  title: 'Checkout latency',
  commander: { id: 'emp-1', key: 4, name: 'Addison Waldow' },
  submittedBy: { id: 'emp-2', key: 5, name: 'Casey Submitter' },
  reportedBy: { id: 'emp-3', key: 6, name: 'Riley Reporter' },
  severityLevel: {
    id: 'sev-1',
    name: 'High',
    sortOrder: 1,
    color: '#E07A4C',
  },
  noticedAt: new Date('2026-11-12T16:00:00Z'),
  products: [],
  releases: [],
  status: {
    id: 'status-1',
    name: 'Open',
    category: StatusCategory.Active,
    categoryLabel: 'Active',
    alias: 0,
  },
  statusAlias: ProductStatusAlias.Open,
  durations: {},
}

vi.mock(import('antd'), async (importOriginal) => {
  const actual = await importOriginal()
  return {
    ...actual,
    Grid: {
      ...actual.Grid,
      useBreakpoint: () => ({ md: true, lg: true, xl: true }),
    },
  }
})

let mockSearch = ''

vi.mock(import('next/navigation'), () => ({
  notFound: vi.fn() as unknown as typeof import('next/navigation').notFound,
  usePathname: () => '/product-management/incidents/1',
  useRouter: (() => ({
    replace: vi.fn(),
    push: vi.fn(),
  })) as unknown as typeof import('next/navigation').useRouter,
  useSearchParams: (() =>
    new URLSearchParams(
      mockSearch,
    )) as unknown as typeof import('next/navigation').useSearchParams,
}))

vi.mock(import('@/src/components/common'), async (importOriginal) => {
  const actual = await importOriginal()
  return {
    ...actual,
    PageActions: (({
      actionItems = [],
    }: {
      actionItems?: {
        type?: string
        key?: string
        label?: string
        onClick?: () => void
      }[]
    }) => (
      <div>
        {actionItems.map((item, index) =>
          item.type === 'divider' ? (
            <hr key={item.key ?? index} />
          ) : (
            <button key={item.key} type="button" onClick={item.onClick}>
              {item.label}
            </button>
          ),
        )}
      </div>
    )) as (typeof actual)['PageActions'],
  }
})

vi.mock(import('@/src/components/common/follow-button'), () => ({
  default: () => null,
}))

vi.mock(
  import('@/src/app/product-management/incidents/_components/incident-facts'),
  () => ({
    default: (() =>
      null) as unknown as typeof import('@/src/app/product-management/incidents/_components/incident-facts').default,
  }),
)

// Only what the page reads; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
    user: undefined,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

const mockError = vi.fn()
const mockSuccess = vi.fn()

vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    error: mockError,
    success: mockSuccess,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// Stands in for the skeleton, so a test can tell it from rendering nothing.
vi.mock(import('@/src/components/common/record'), async (importOriginal) => ({
  ...(await importOriginal()),
  RecordLoading: (() => (
    <div>Loading the incident</div>
  )) as unknown as typeof import('@/src/components/common/record').RecordLoading,
}))

// The editor needs a browser layout jsdom lacks.
vi.mock(import('@/src/components/common/markdown'), async (importOriginal) => ({
  ...(await importOriginal()),
  MarkdownEditor: (() => (
    <textarea />
  )) as unknown as typeof import('@/src/components/common/markdown').MarkdownEditor,
}))

vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  useDocumentTitle: vi.fn(),
}))

vi.mock(import('@/src/components/hoc'), () => ({
  authorizePage: ((Component: ComponentType) =>
    Component) as unknown as typeof import('@/src/components/hoc').authorizePage,
  requireFeatureFlag: ((Component: ComponentType) =>
    Component) as unknown as typeof import('@/src/components/hoc').requireFeatureFlag,
}))

vi.mock(
  import('@/src/components/common/activities'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ActivityLogTimeline: (({
      activities,
    }: {
      activities: { id: number; summary: string }[]
    }) => (
      <div>
        Activity timeline
        {activities.map((activity) => (
          <p key={activity.id}>{activity.summary}</p>
        ))}
      </div>
    )) as unknown as typeof import('@/src/components/common/activities').ActivityLogTimeline,
  }),
)

interface IncidentQueryState {
  data?: typeof incident
  error?: unknown
  isLoading?: boolean
  isFetching?: boolean
}

let mockIncidentQuery: IncidentQueryState = { data: incident }
const mockRefetch = vi.fn()
const mockUpdateDetails = vi.fn()
const mockGetActivities = vi.fn()
let mockActivitiesQuery: Record<string, unknown> = {}

vi.mock(
  import('@/src/store/features/product-management/incidents-api'),
  () =>
    ({
      useGetIncidentQuery: (() => ({
        isLoading: false,
        isFetching: false,
        ...mockIncidentQuery,
        refetch: mockRefetch,
      })) as unknown as typeof import('@/src/store/features/product-management/incidents-api').useGetIncidentQuery,
      useUpdateIncidentDetailsMutation: (() => [
        mockUpdateDetails,
        { isLoading: false },
      ]) as unknown as typeof import('@/src/store/features/product-management/incidents-api').useUpdateIncidentDetailsMutation,
      useApplyIncidentWorkflowActionMutation: () => [
        vi.fn(),
        { isLoading: false },
      ],
      useGetIncidentWorkflowActionsQuery: () => ({
        data: [{ action: IncidentWorkflowAction.BeginResponding }],
        isError: false,
        isLoading: false,
      }),
      useGetIncidentStatusWorkflowQuery: () => ({ data: undefined }),
      useGetIncidentActivitiesQuery: (...args: unknown[]) => {
        mockGetActivities(...args)
        return { isLoading: false, isFetching: false, ...mockActivitiesQuery }
      },
      useLazyGetIncidentActivitiesQuery: () => [vi.fn()],
    }) as unknown as typeof import('@/src/store/features/product-management/incidents-api'),
)

vi.mock(
  import('@/src/store/features/product-management/products-api'),
  () =>
    ({
      useGetProductsQuery: () => ({ data: [] }),
    }) as unknown as typeof import('@/src/store/features/product-management/products-api'),
)

vi.mock(
  import('@/src/store/features/product-management/releases-api'),
  () =>
    ({
      useGetReleasesQuery: () => ({ data: [] }),
    }) as unknown as typeof import('@/src/store/features/product-management/releases-api'),
)

vi.mock(
  import('@/src/store/features/product-management/incident-severity-sets-api'),
  () =>
    ({
      useGetIncidentSeveritySetsQuery: () => ({ data: [] }),
    }) as unknown as typeof import('@/src/store/features/product-management/incident-severity-sets-api'),
)

vi.mock(
  import('@/src/store/features/organizations/employee-api'),
  () =>
    ({
      useGetEmployeesQuery: () => ({ data: [] }),
    }) as unknown as typeof import('@/src/store/features/organizations/employee-api'),
)

const renderPage = () =>
  act(async () => {
    render(
      <App>
        <Suspense>
          <IncidentDetailsPage params={Promise.resolve({ key: '1' })} />
        </Suspense>
      </App>,
    )
  })

beforeEach(() => {
  vi.clearAllMocks()
  mockSearch = ''
  mockIncidentQuery = { data: incident }
  mockActivitiesQuery = {}
  mockUpdateDetails.mockReturnValue({ unwrap: () => Promise.resolve(null) })
})

describe('IncidentDetailsPage loading', () => {
  it.each([
    ['a 500', refused({ status: 500, detail: 'NullReferenceException' })],
    ['a network failure', new TypeError('Failed to fetch')],
  ])('offers a retry for %s, without the server text', async (_case, error) => {
    // Arrange
    mockIncidentQuery = { error }
    await renderPage()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(screen.getByText('Failed to load the incident')).toBeInTheDocument()
    expect(screen.queryByText('NullReferenceException')).not.toBeInTheDocument()
    expect(mockRefetch).toHaveBeenCalled()
    expect(mockError).not.toHaveBeenCalled()
    expect(notFound).not.toHaveBeenCalled()
  })

  it('shows the loading skeleton, not the error, while a retry runs', async () => {
    // Arrange — RTK Query reports loading again while retrying a load that
    // never returned data, and keeps the error until it settles.
    mockIncidentQuery = {
      error: refused({ status: 500 }),
      isLoading: true,
      isFetching: true,
    }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Loading the incident')).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Retry' }),
    ).not.toBeInTheDocument()
  })

  it('shows not found for a 404', async () => {
    // Arrange
    mockIncidentQuery = { error: refused({ status: 404 }) }

    // Act
    await renderPage()

    // Assert
    expect(notFound).toHaveBeenCalled()
  })

  it('offers a retry rather than the earlier copy when a refetch fails', async () => {
    // Arrange — the inline edit saves the whole incident, so editing a copy
    // from before the failure would undo whatever changed it.
    mockIncidentQuery = { data: incident, error: refused({ status: 500 }) }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument()
    expect(screen.queryByText('Checkout latency')).not.toBeInTheDocument()
  })

  it('shows the loading skeleton while retrying a failed refetch', async () => {
    // Arrange
    mockIncidentQuery = {
      data: incident,
      error: refused({ status: 500 }),
      isFetching: true,
    }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Loading the incident')).toBeInTheDocument()
  })
})

describe('IncidentDetailsPage activity', () => {
  it("reads and shows the incident's activity when its section is open", async () => {
    // Arrange
    mockSearch = 'section=activities'
    const page = {
      items: [{ id: 1, summary: 'Incident Created' }],
      totalCount: 1,
      page: 1,
      hasNextPage: false,
    }
    mockActivitiesQuery = { data: page, currentData: page }

    // Act
    await renderPage()

    // Assert
    expect(screen.getByText('Incident Created')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /export/i })).toBeInTheDocument()
    expect(mockGetActivities).toHaveBeenLastCalledWith(
      expect.objectContaining({ idOrKey: incident.id }),
      { skip: false },
    )
  })

  it('offers a retry when the activity fails to load, not an empty timeline', async () => {
    // Arrange
    mockSearch = 'section=activities'
    const refetch = vi.fn()
    mockActivitiesQuery = { error: refused({ status: 500 }), refetch }

    // Act
    await renderPage()
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(screen.queryByText('Activity timeline')).not.toBeInTheDocument()
    expect(refetch).toHaveBeenCalled()
  })

  it('does not read the activity until its section is open', async () => {
    // Act
    await renderPage()

    // Assert
    expect(screen.queryByText('Activity timeline')).not.toBeInTheDocument()
    expect(mockGetActivities).toHaveBeenLastCalledWith(expect.anything(), {
      skip: true,
    })
  })
})

describe('IncidentDetailsPage editing', () => {
  const saveEdit = async () => {
    await renderPage()
    await userEvent.click(screen.getAllByRole('button', { name: 'Edit' })[0])
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))
  }

  it('names what the incident holds before the lists that offer it arrive', async () => {
    // Arrange — every list is empty here, as on a first render.
    await renderPage()

    // Act
    await userEvent.click(screen.getAllByRole('button', { name: 'Edit' })[0])

    // Assert
    const form = document.querySelector('form') as HTMLElement
    for (const name of ['Riley Reporter', 'Addison Waldow', 'High']) {
      expect(within(form).getByTitle(name)).toBeInTheDocument()
    }
    expect(within(form).queryByText(incident.reportedBy.id)).toBeNull()
  })

  it('leaves the reload to the save it made', async () => {
    // Arrange / Act
    await saveEdit()

    // Assert — the save's tags already refetch the incident; a refetch here
    // would load it twice.
    await waitFor(() =>
      expect(mockSuccess).toHaveBeenCalledWith('Incident updated.'),
    )
    expect(mockRefetch).not.toHaveBeenCalled()
  })

  it('marks the fields a 422 names', async () => {
    // Arrange
    mockUpdateDetails.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { Title: ['Title must be 128 characters or fewer.'] },
          }),
        ),
    })

    // Act
    await saveEdit()

    // Assert
    expect(
      await screen.findByText('Title must be 128 characters or fewer.'),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
  })

  it('shows the messages of a 422 that names none of its fields', async () => {
    // Arrange
    mockUpdateDetails.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { Id: ['The incident id is required.'] },
          }),
        ),
    })

    // Act
    await saveEdit()

    // Assert
    await waitFor(() =>
      expect(mockError).toHaveBeenCalledWith('The incident id is required.'),
    )
  })

  it.each(failedSubmits('Failed to update incident.'))(
    '%s',
    async (_case, error, toast) => {
      // Arrange
      mockUpdateDetails.mockReturnValue({
        unwrap: () => Promise.reject(error),
      })

      // Act
      await saveEdit()

      // Assert — one toast, and the form stays open to try again.
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(mockUpdateDetails).toHaveBeenCalled()
      expect(screen.getByRole('button', { name: 'Save' })).toBeInTheDocument()
      expect(mockSuccess).not.toHaveBeenCalled()
    },
  )
})

describe('IncidentDetailsPage status confirmation', () => {
  it('confirms a status transition with the themed app modal', async () => {
    // Arrange
    const staticConfirm = vi.spyOn(Modal, 'confirm')
    const user = userEvent.setup()
    await renderPage()

    // Act
    await user.click(screen.getByRole('button', { name: 'Begin responding' }))

    // Assert
    expect(
      await screen.findByText('Mark this incident as actively being worked.'),
    ).toBeInTheDocument()
    expect(screen.getByText('Response started at')).toBeInTheDocument()
    expect(staticConfirm).not.toHaveBeenCalled()
    staticConfirm.mockRestore()
  })
})
