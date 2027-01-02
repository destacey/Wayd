import { render, screen, within } from '@testing-library/react'
import type { ReactNode } from 'react'
import {
  ProjectDeliverableDto,
  ProjectDetailsDto,
  StatusCategory,
} from '@/src/services/api/wayd.schemas'
import {
  passMidnight,
  startJustBeforeMidnight,
} from '@/src/hooks/use-today-test-utils'
import type { GridColumnContext } from '@/src/components/common/wayd-grid'
import { asCalendarDate } from '@/src/utils/calendar-date'
import ProjectDeliverables from './project-deliverables'

let mockQuery = ''
vi.mock(
  import('next/navigation'),
  () =>
    ({
      usePathname: () => '/ppm/projects/CPM',
      useRouter: () => ({ push: vi.fn(), replace: vi.fn() }),
      useSearchParams: () => new URLSearchParams(mockQuery),
    }) as unknown as typeof import('next/navigation'),
)

vi.mock(
  import('@/src/components/contexts/messaging'),
  () =>
    ({
      useMessage: () => ({ success: vi.fn(), error: vi.fn() }),
    }) as unknown as typeof import('@/src/components/contexts/messaging'),
)

// The grid has its own suites; what belongs here is the rows it is given and how their dates show.
interface MockGridProps {
  data: { id: string }[]
  columns: (context: GridColumnContext) => {
    id: string
    cell?: (context: { row: { original: unknown } }) => ReactNode
  }[]
}
vi.mock(
  import('@/src/components/common/wayd-grid'),
  async (importOriginal) =>
    ({
      ...(await importOriginal()),
      WaydGrid: ({ data, columns }: MockGridProps) => (
        <ul>
          {data.map((row) => (
            <li key={row.id}>
              {columns({} as GridColumnContext).find(
                (c) => c.id === 'targetDate',
              )!.cell!({
                row: { original: row },
              })}
            </li>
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

const renderDeliverables = () => {
  mockDeliverables.mockReturnValue({ data: [deliverable] })
  return render(
    <ProjectDeliverables
      project={project}
      canManage={false}
      canLinkTasks={false}
      projectRefreshing={false}
      addRequested={false}
      onAddClosed={vi.fn()}
    />,
  )
}

describe('ProjectDeliverables', () => {
  beforeEach(() => {
    mockQuery = ''
  })

  it('counts and marks a deliverable overdue once its target day is over', () => {
    // Arrange
    startJustBeforeMidnight(2026, 11, 6)
    renderDeliverables()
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
    expect(before.row).toBe('Nov 6, 2026')
    expect(within(overdueCard).getByText('1')).toBeInTheDocument()
    expect(screen.getByRole('listitem')).toHaveTextContent('Overdue')
  })

  it('marks the selected deliverable overdue once its target day is over', () => {
    // Arrange
    mockQuery = 'selected=d-1'
    startJustBeforeMidnight(2026, 11, 6)
    renderDeliverables()
    const overdueTags = () =>
      screen
        .getAllByText('Overdue')
        .filter((e) => e.closest('.ant-tag') && !e.closest('li'))
    const before = overdueTags().length

    // Act
    passMidnight()

    // Assert
    expect(before).toBe(0)
    expect(overdueTags()).toHaveLength(1)
  })
})
