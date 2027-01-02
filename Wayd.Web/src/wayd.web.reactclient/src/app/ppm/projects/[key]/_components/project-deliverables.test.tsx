import { render, screen, within } from '@testing-library/react'
import {
  ProjectDeliverableDto,
  ProjectDetailsDto,
  StatusCategory,
} from '@/src/services/api/wayd.schemas'
import {
  passMidnight,
  startJustBeforeMidnight,
} from '@/src/hooks/use-today-test-utils'
import { asCalendarDate } from '@/src/utils/calendar-date'
import ProjectDeliverables from './project-deliverables'

vi.mock('next/navigation', () => ({
  usePathname: () => '/ppm/projects/CPM',
  useRouter: () => ({ push: vi.fn(), replace: vi.fn() }),
  useSearchParams: () => new URLSearchParams(),
}))

vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ success: vi.fn(), error: vi.fn() }),
}))

// The grid has its own suites; what belongs here is the rows it is given.
vi.mock(
  import('@/src/components/common/wayd-grid'),
  async (importOriginal) =>
    ({
      ...(await importOriginal()),
      WaydGrid: ({ data }: { data: { id: string; overdue: boolean }[] }) => (
        <ul>
          {data.map((row) => (
            <li key={row.id}>{row.overdue ? 'overdue' : 'on time'}</li>
          ))}
        </ul>
      ),
    }) as unknown as typeof import('@/src/components/common/wayd-grid'),
)

const mockDeliverables = vi.hoisted(() => vi.fn())
vi.mock(
  import('@/src/store/features/ppm/project-deliverables-api'),
  async (importOriginal) =>
    ({
      ...(await importOriginal()),
      useGetProjectDeliverablesQuery: mockDeliverables,
      useGetProjectDeliverableStatusHistoryQuery: () => ({}),
      useReorderProjectDeliverablesMutation: () => [vi.fn(), {}],
    }) as unknown as typeof import('@/src/store/features/ppm/project-deliverables-api'),
)
vi.mock(
  import('@/src/store/features/ppm/projects-api'),
  async (importOriginal) =>
    ({
      ...(await importOriginal()),
      useGetProjectPlanTreeQuery: () => ({}),
    }) as unknown as typeof import('@/src/store/features/ppm/projects-api'),
)
vi.mock(
  import('@/src/store/features/demand-management/demand-management-api'),
  async (importOriginal) =>
    ({
      ...(await importOriginal()),
      useGetProjectIntakeRequestsQuery: () => ({}),
    }) as unknown as typeof import('@/src/store/features/demand-management/demand-management-api'),
)

const deliverable = {
  id: 'd-1',
  name: 'Data migration',
  order: 1,
  targetDate: asCalendarDate('2026-11-06'),
  status: { id: 's-1', name: 'Active', category: StatusCategory.Active },
  isOpen: true,
} as ProjectDeliverableDto

const project = {
  id: 'p-1',
  key: 'CPM',
  status: { id: 1, name: 'Active' },
} as unknown as ProjectDetailsDto

describe('ProjectDeliverables', () => {
  afterEach(() => {
    vi.useRealTimers()
  })

  it('counts and marks a deliverable overdue once its target day is over', () => {
    // Arrange
    startJustBeforeMidnight(2026, 11, 6)
    mockDeliverables.mockReturnValue({ data: [deliverable] })
    render(
      <ProjectDeliverables
        project={project}
        canManage={false}
        canLinkTasks={false}
        projectRefreshing={false}
        addRequested={false}
        onAddClosed={vi.fn()}
      />,
    )
    const overdueCard = screen
      .getByText('Overdue')
      .closest('.ant-card') as HTMLElement
    const before = {
      count: within(overdueCard).queryByText('0'),
      row: screen.getByRole('listitem').textContent,
    }

    // Act
    passMidnight()

    // Assert
    expect(before.count).not.toBeNull()
    expect(before.row).toBe('on time')
    expect(within(overdueCard).getByText('1')).toBeInTheDocument()
    expect(screen.getByRole('listitem')).toHaveTextContent('overdue')
  })
})
