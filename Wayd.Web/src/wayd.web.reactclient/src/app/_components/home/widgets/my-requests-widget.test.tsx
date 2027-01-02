import type { Mock } from 'vitest'
import { render, screen, within } from '@testing-library/react'
import MyRequestsWidget, {
  deliverableProgress,
  recentlyClosedSince,
  sortMyRequests,
} from './my-requests-widget'
import {
  DeliverySignal,
  IntakeRequestOutcomeDto,
  IntakeRequestOutcomeKind,
  IntakeRequestOutcomesDto,
  IntakeRequestSummaryDto,
  ProjectDeliverableStatusAlias,
  StatusCategory,
} from '@/src/services/api/wayd.schemas'
import {
  passMidnight,
  startJustBeforeMidnight,
} from '@/src/hooks/use-today-test-utils'
import { renderReportingWidget } from '../widget-display-test-utils'

vi.mock('@/src/store/features/demand-management/demand-management-api', () => ({
  useGetIntakeRequestsQuery: vi.fn(),
  useGetIntakeRequestOutcomesQuery: vi.fn(),
}))

import {
  useGetIntakeRequestOutcomesQuery,
  useGetIntakeRequestsQuery,
} from '@/src/store/features/demand-management/demand-management-api'
import { toInstant } from '@/src/utils/instant'
import { asCalendarDate } from '@/src/utils/calendar-date'

const mockRequests = useGetIntakeRequestsQuery as Mock
const mockOutcomes = useGetIntakeRequestOutcomesQuery as Mock

const request = (
  key: number,
  title: string,
  category: StatusCategory,
  statusChangedOn: string,
): IntakeRequestSummaryDto =>
  ({
    id: `request-${key}`,
    key,
    title,
    status: {
      id: 's',
      name: category === StatusCategory.Done ? 'Fulfilled' : 'In Review',
      category,
    },
    desk: { id: 'desk-1', key: 1, name: 'Finance' },
    statusChangedOn: toInstant(new Date(statusChangedOn)),
  }) as IntakeRequestSummaryDto

let deliverableCount = 0

const deliverable = (
  alias: ProjectDeliverableStatusAlias,
  isOnProject = true,
) => ({
  id: `d-${++deliverableCount}`,
  name: 'Deliverable',
  statusAlias: alias,
  statusCategory: StatusCategory.Active,
  isOnProject,
})

const projectOutcome = (
  overrides: Partial<IntakeRequestOutcomeDto> = {},
): IntakeRequestOutcomeDto =>
  ({
    kind: IntakeRequestOutcomeKind.ExistingProjectScope,
    targetId: 'project-1',
    project: { id: 'project-1', key: 'ATLAS', name: 'Atlas' },
    deliverables: [],
    ...overrides,
  }) as IntakeRequestOutcomeDto

const loaded = <T,>(data: T) => ({ data, isLoading: false, isError: false })

describe('recentlyClosedSince', () => {
  it('starts at the beginning of the day thirty days back', () => {
    // Arrange
    const now = new Date(2026, 10, 10, 15, 30)

    // Act
    const since = new Date(recentlyClosedSince(30, now))

    // Assert
    expect(since).toEqual(new Date(2026, 9, 11, 0, 0, 0, 0))
  })

  it('starts at the beginning of the day the given days back', () => {
    // Arrange
    const now = new Date(2026, 10, 10, 15, 30)

    // Act
    const since = new Date(recentlyClosedSince(7, now))

    // Assert
    expect(since).toEqual(new Date(2026, 10, 3, 0, 0, 0, 0))
  })
})

describe('sortMyRequests', () => {
  it('puts open requests first, each group most recently moved first', () => {
    // Arrange
    const requests = [
      request(
        1,
        'Closed lately',
        StatusCategory.Done,
        asCalendarDate('2026-11-09'),
      ),
      request(
        2,
        'Open, older',
        StatusCategory.Proposed,
        asCalendarDate('2026-10-01'),
      ),
      request(
        3,
        'Open, newer',
        StatusCategory.Active,
        asCalendarDate('2026-11-01'),
      ),
    ]

    // Act
    const sorted = sortMyRequests(requests)

    // Assert
    expect(sorted.map((r) => r.title)).toEqual([
      'Open, newer',
      'Open, older',
      'Closed lately',
    ])
  })
})

describe('deliverableProgress', () => {
  it('counts the accepted deliverables among those still on the project', () => {
    // Arrange
    const outcome = projectOutcome({
      deliverables: [
        deliverable(ProjectDeliverableStatusAlias.Accepted),
        deliverable(ProjectDeliverableStatusAlias.InProgress),
        deliverable(ProjectDeliverableStatusAlias.Accepted, false),
      ],
    })

    // Act
    const progress = deliverableProgress(outcome)

    // Assert
    expect(progress).toBe('1 of 2 deliverables accepted')
  })

  it('says nothing for an outcome that maps no deliverable', () => {
    // Arrange / Act / Assert
    expect(deliverableProgress(projectOutcome())).toBeUndefined()
  })
})

describe('MyRequestsWidget', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('asks for the caller’s requests, open or closed since thirty days ago, with their outcomes', () => {
    // Arrange
    mockRequests.mockReturnValue(loaded([]))
    mockOutcomes.mockReturnValue(loaded([]))

    // Act
    render(<MyRequestsWidget title="My requests" />)

    // Assert
    const args = { mine: true, closedSince: recentlyClosedSince() }
    expect(mockRequests).toHaveBeenCalledWith(args)
    expect(mockOutcomes).toHaveBeenCalledWith(args)
  })

  it('keeps closed requests for the window it is set to', () => {
    // Arrange
    mockRequests.mockReturnValue(loaded([]))
    mockOutcomes.mockReturnValue(loaded([]))

    // Act
    render(
      <MyRequestsWidget
        title="My requests"
        settings={{ 'closed-window': '90' }}
      />,
    )

    // Assert
    const args = { mine: true, closedSince: recentlyClosedSince(90) }
    expect(mockRequests).toHaveBeenCalledWith(args)
    expect(mockOutcomes).toHaveBeenCalledWith(args)
  })

  it('asks for open requests only, and says when there are none, when set to', () => {
    // Arrange
    mockRequests.mockReturnValue(loaded([]))
    mockOutcomes.mockReturnValue(loaded([]))

    // Act
    render(
      <MyRequestsWidget
        title="My requests"
        settings={{ 'open-only': 'true' }}
      />,
    )

    // Assert
    const args = { mine: true, openOnly: true }
    expect(mockRequests).toHaveBeenCalledWith(args)
    expect(mockOutcomes).toHaveBeenCalledWith(args)
    expect(screen.getByText(/You have no open requests\./)).toBeInTheDocument()
  })

  it('says how it fills when the caller has no recent request', () => {
    // Arrange
    mockRequests.mockReturnValue(loaded([]))
    mockOutcomes.mockReturnValue(loaded([]))

    // Act
    render(<MyRequestsWidget title="My requests" />)

    // Assert
    expect(
      screen.getByText(/no open or recently closed requests/),
    ).toBeInTheDocument()
    expect(
      screen.getByRole('link', { name: 'Submit a request' }),
    ).toHaveAttribute('href', '/demand-management/submit')
  })

  it('shows each request with its status and what it became', () => {
    // Arrange
    mockRequests.mockReturnValue(
      loaded([
        request(
          42,
          'Export invoices',
          StatusCategory.Active,
          asCalendarDate('2026-11-01'),
        ),
      ]),
    )
    const outcomes: IntakeRequestOutcomesDto[] = [
      {
        requestId: 'request-42',
        outcomes: [
          projectOutcome({
            isMet: false,
            deliverables: [
              deliverable(ProjectDeliverableStatusAlias.Accepted),
              deliverable(ProjectDeliverableStatusAlias.NotStarted),
            ],
          }),
          {
            kind: IntakeRequestOutcomeKind.WorkItem,
            targetId: 'wi-1',
            workItem: {
              id: 'wi-1',
              key: 'FIN-12',
              title: 'Add CSV export',
              workspaceKey: 'FIN',
              status: 'Doing',
              statusCategory: StatusCategory.Active,
            },
            deliverables: [],
          } as unknown as IntakeRequestOutcomeDto,
        ],
      },
    ]
    mockOutcomes.mockReturnValue(loaded(outcomes))

    // Act
    render(<MyRequestsWidget title="My requests" />)

    // Assert
    const row = screen.getByRole('listitem')
    expect(
      within(row).getByRole('link', { name: '42 · Export invoices' }),
    ).toHaveAttribute('href', '/demand-management/requests/42')
    expect(within(row).getByText('In Review')).toBeInTheDocument()
    expect(
      within(row).getByRole('link', { name: 'ATLAS · Atlas' }),
    ).toHaveAttribute('href', '/ppm/projects/ATLAS')
    expect(
      within(row).getByText('1 of 2 deliverables accepted'),
    ).toBeInTheDocument()
    expect(
      within(row).getByRole('link', { name: 'FIN-12 · Add CSV export' }),
    ).toHaveAttribute('href', '/work/workspaces/FIN/work-items/FIN-12')
    expect(within(row).getByText('Doing')).toBeInTheDocument()
  })

  it('marks an outcome whose deliverables are all accepted as met', () => {
    // Arrange
    mockRequests.mockReturnValue(
      loaded([
        request(
          42,
          'Export invoices',
          StatusCategory.Done,
          asCalendarDate('2026-11-01'),
        ),
      ]),
    )
    mockOutcomes.mockReturnValue(
      loaded([
        {
          requestId: 'request-42',
          outcomes: [
            projectOutcome({
              isMet: true,
              deliverables: [
                deliverable(ProjectDeliverableStatusAlias.Accepted),
              ],
            }),
          ],
          deliverablesMet: true,
        },
      ]),
    )

    // Act
    render(<MyRequestsWidget title="My requests" />)

    // Assert
    expect(screen.getByText('Met')).toBeInTheDocument()
    expect(screen.queryByText(/deliverables accepted/)).not.toBeInTheDocument()
  })

  it('shows each request’s delivery state, and none for a request without one', () => {
    // Arrange
    mockRequests.mockReturnValue(
      loaded([
        request(
          42,
          'Export invoices',
          StatusCategory.Active,
          asCalendarDate('2026-11-02'),
        ),
        request(
          43,
          'Import ledgers',
          StatusCategory.Active,
          asCalendarDate('2026-11-01'),
        ),
      ]),
    )
    mockOutcomes.mockReturnValue(
      loaded([
        {
          requestId: 'request-42',
          outcomes: [projectOutcome({ deliverySignal: DeliverySignal.Done })],
          deliveryState: DeliverySignal.InProgress,
        },
      ]),
    )

    // Act
    render(<MyRequestsWidget title="My requests" />)

    // Assert
    const [withState, without] = screen.getAllByRole('listitem')
    expect(within(withState).getByText('In Progress')).toBeInTheDocument()
    expect(within(without).queryByText('In Progress')).not.toBeInTheDocument()
  })

  it('leaves the delivery state off a request that was declined or withdrawn', () => {
    // Arrange
    mockRequests.mockReturnValue(
      loaded([
        request(
          42,
          'Export invoices',
          StatusCategory.Removed,
          asCalendarDate('2026-11-02'),
        ),
      ]),
    )
    mockOutcomes.mockReturnValue(
      loaded([
        {
          requestId: 'request-42',
          outcomes: [projectOutcome()],
          deliveryState: DeliverySignal.InProgress,
        },
      ]),
    )

    // Act
    render(<MyRequestsWidget title="My requests" />)

    // Assert
    expect(screen.getByRole('listitem')).toBeInTheDocument()
    expect(screen.queryByText('In Progress')).not.toBeInTheDocument()
  })

  it.each([
    [
      'loading',
      { data: undefined, isLoading: true, isError: false },
      'loading',
    ],
    ['failed', { data: undefined, isLoading: false, isError: true }, 'failed'],
    ['empty when there are no requests', loaded([]), 'empty'],
    [
      'rows when there are requests',
      loaded([
        request(
          42,
          'Export invoices',
          StatusCategory.Active,
          asCalendarDate('2026-11-01'),
        ),
      ]),
      'rows',
    ],
  ])('reports %s to the page', (_name, query, expected) => {
    // Arrange
    mockRequests.mockReturnValue(query)
    mockOutcomes.mockReturnValue(loaded([]))

    // Act
    const { reportedState } = renderReportingWidget(
      <MyRequestsWidget title="My requests" />,
    )

    // Assert
    expect(reportedState()).toBe(expected)
  })

  it('reports rows even when the outcomes failed to load', () => {
    // Arrange
    mockRequests.mockReturnValue(
      loaded([
        request(
          42,
          'Export invoices',
          StatusCategory.Active,
          asCalendarDate('2026-11-01'),
        ),
      ]),
    )
    mockOutcomes.mockReturnValue({
      data: undefined,
      isLoading: false,
      isError: true,
    })

    // Act
    const { reportedState } = renderReportingWidget(
      <MyRequestsWidget title="My requests" />,
    )

    // Assert
    expect(reportedState()).toBe('rows')
  })

  it('reports empty, not failed, when the outcomes failed and there are no requests', () => {
    // Arrange
    mockRequests.mockReturnValue(loaded([]))
    mockOutcomes.mockReturnValue({
      data: undefined,
      isLoading: false,
      isError: true,
    })

    // Act
    const { reportedState } = renderReportingWidget(
      <MyRequestsWidget title="My requests" />,
    )

    // Assert
    expect(reportedState()).toBe('empty')
  })
})

describe('MyRequestsWidget past midnight', () => {
  it('moves the window for closed requests to the new day', () => {
    // Arrange
    startJustBeforeMidnight(2026, 11, 11)
    mockRequests.mockReturnValue(loaded([]))
    mockOutcomes.mockReturnValue(loaded([]))
    render(<MyRequestsWidget title="My requests" />)
    const before = mockRequests.mock.calls.at(-1)![0]

    // Act
    passMidnight()

    // Assert
    const args = {
      mine: true,
      closedSince: new Date(2026, 9, 13).toISOString(),
    }
    expect(before.closedSince).toBe(new Date(2026, 9, 12).toISOString())
    expect(mockRequests).toHaveBeenLastCalledWith(args)
    expect(mockOutcomes).toHaveBeenLastCalledWith(args)
  })
})
