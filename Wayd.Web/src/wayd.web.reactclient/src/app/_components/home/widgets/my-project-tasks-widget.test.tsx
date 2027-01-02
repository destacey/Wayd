import type { Mock } from 'vitest'
import { render, screen, within } from '@testing-library/react'
import MyProjectTasksWidget, {
  countTasksDue,
  DueThisWeekTile,
  endOfWeek,
  MY_PROJECT_TASKS_LIMIT,
  OverdueTasksTile,
  taskDue,
  tasksDueSoon,
} from './my-project-tasks-widget'
import {
  HomeContextResponse,
  MyProjectTaskDto,
  ProjectStatus,
} from '@/src/services/api/wayd.schemas'
import { tileValueStyle } from '../attention-tile-test-utils'
import { homeContext } from '../home-context-test-utils'
import { renderReportingWidget } from '../widget-display-test-utils'
import {
  passMidnight,
  startJustBeforeMidnight,
} from '@/src/hooks/use-today-test-utils'

const mockHome: { context?: HomeContextResponse } = {}

vi.mock('../use-home-context', () => ({
  useHomeContext: () => ({ context: mockHome.context, isLoading: false }),
}))

vi.mock('next/navigation', () => ({
  useRouter: () => ({ push: vi.fn() }),
}))

vi.mock('@/src/store/features/ppm/projects-api', () => ({
  useGetMyProjectTasksQuery: vi.fn(),
}))

import { useGetMyProjectTasksQuery } from '@/src/store/features/ppm/projects-api'
import { asCalendarDate, type CalendarDate } from '@/src/utils/calendar-date'

// A Wednesday: the week ends on Saturday 2026-11-14.
const TODAY = asCalendarDate('2026-11-11')

const mockTasks = useGetMyProjectTasksQuery as Mock

const task = (
  number: number,
  name: string,
  dueDate?: CalendarDate,
  projectKey = 'APOLLO',
): MyProjectTaskDto => ({
  id: `task-${projectKey}-${number}`,
  key: `${projectKey}-${number}`,
  name,
  type: { id: 1, name: 'Task' },
  status: { id: 2, name: 'In Progress' },
  priority: { id: 2, name: 'Medium' },
  dueDate,
  project: { id: `project-${projectKey}`, key: projectKey, name: 'Apollo' },
})

const loaded = (tasks: MyProjectTaskDto[], isError = false) => ({
  data: tasks,
  isLoading: false,
  isError,
})

beforeEach(() => {
  vi.clearAllMocks()
  mockHome.context = undefined
  vi.useFakeTimers({
    now: new Date(2026, 10, 11, 12), // TODAY
    toFake: ['Date'],
  })
})

afterEach(() => {
  vi.useRealTimers()
})

describe('endOfWeek', () => {
  it.each([
    ['a Wednesday', asCalendarDate('2026-11-11'), asCalendarDate('2026-11-14')],
    ['a Saturday', asCalendarDate('2026-11-14'), asCalendarDate('2026-11-14')],
    ['a Sunday', asCalendarDate('2026-11-15'), asCalendarDate('2026-11-21')],
  ])('ends the week of %s on its Saturday', (_, today, saturday) => {
    // Arrange / Act
    const end = endOfWeek(today)

    // Assert
    expect(end).toBe(saturday)
  })
})

describe('taskDue', () => {
  it.each([
    [asCalendarDate('2026-11-10'), 'overdue'],
    [asCalendarDate('2026-11-11'), 'this-week'],
    [asCalendarDate('2026-11-14'), 'this-week'],
    [asCalendarDate('2026-11-15'), 'later'],
    [undefined, 'none'],
  ])('places a task due %s as %s', (dueDate, expected) => {
    // Arrange
    const t = task(1, 'Design', dueDate)

    // Act
    const due = taskDue(t, TODAY)

    // Assert
    expect(due).toBe(expected)
  })
})

describe('tasksDueSoon', () => {
  it('keeps overdue tasks and those due by the end of next week, counting the rest', () => {
    // Arrange
    const tasks = [
      task(1, 'Late', asCalendarDate('2026-10-01')),
      task(2, 'Saturday next week', asCalendarDate('2026-11-21')),
      task(3, 'Sunday after', asCalendarDate('2026-11-22')),
      task(4, 'Undated'),
    ]

    // Act
    const { soon, laterCount } = tasksDueSoon(tasks, TODAY)

    // Assert
    expect(soon.map((t) => t.name)).toEqual(['Late', 'Saturday next week'])
    expect(laterCount).toBe(2)
  })

  it.each([
    ['overdue', ['Late']],
    ['this-week', ['Late', 'Saturday']],
    ['upcoming', ['Late', 'Saturday', 'Saturday next week']],
  ] as const)(
    'with the %s window, lists overdue tasks and those up to it',
    (dueWindow, listed) => {
      // Arrange
      const tasks = [
        task(1, 'Late', asCalendarDate('2026-11-10')),
        task(2, 'Saturday', asCalendarDate('2026-11-14')),
        task(3, 'Saturday next week', asCalendarDate('2026-11-21')),
        task(4, 'Sunday after', asCalendarDate('2026-11-22')),
      ]

      // Act
      const { soon, laterCount } = tasksDueSoon(tasks, TODAY, dueWindow)

      // Assert
      expect(soon.map((t) => t.name)).toEqual(listed)
      expect(laterCount).toBe(tasks.length - listed.length)
    },
  )
})

describe('countTasksDue', () => {
  it('counts overdue and due-this-week tasks apart, leaving later and undated ones out', () => {
    // Arrange
    const tasks = [
      task(1, 'Late', asCalendarDate('2026-11-01')),
      task(2, 'Late too', asCalendarDate('2026-11-10')),
      task(3, 'Today', asCalendarDate('2026-11-11')),
      task(4, 'Next week', asCalendarDate('2026-11-16')),
      task(5, 'Undated'),
    ]

    // Act
    const counts = countTasksDue(tasks, TODAY)

    // Assert
    expect(counts).toEqual({ overdue: 2, dueThisWeek: 1 })
  })
})

describe('MyProjectTasksWidget', () => {
  it('asks for tasks on approved and active projects', () => {
    // Arrange
    mockTasks.mockReturnValue(loaded([]))

    // Act
    render(<MyProjectTasksWidget title="My project tasks" />)

    // Assert
    expect(mockTasks).toHaveBeenCalledWith(
      { status: [ProjectStatus.Approved, ProjectStatus.Active] },
      { skip: false },
    )
  })

  it('skips the request when the home context says there are no projects', () => {
    // Arrange
    mockHome.context = homeContext()
    mockTasks.mockReturnValue({
      data: undefined,
      isLoading: false,
      isError: false,
    })

    // Act
    render(<MyProjectTasksWidget title="My project tasks" />)

    // Assert
    expect(mockTasks).toHaveBeenCalledWith(expect.anything(), { skip: true })
    expect(
      screen.getByText(/You have no open project tasks/),
    ).toBeInTheDocument()
  })

  it('lists each task due soon with its due date and project, linking to the plan', () => {
    // Arrange
    mockTasks.mockReturnValue(
      loaded([
        task(3, 'Design', asCalendarDate('2026-11-09')),
        task(7, 'Build', asCalendarDate('2026-11-13')),
        task(8, 'Rollout', asCalendarDate('2026-12-01')),
        task(9, 'Release'),
      ]),
    )

    // Act
    render(<MyProjectTasksWidget title="My project tasks" />)

    // Assert
    const items = screen.getAllByRole('listitem')
    expect(items).toHaveLength(2)
    expect(
      within(items[0]).getByRole('link', { name: 'APOLLO-3 · Design' }),
    ).toHaveAttribute('href', '/ppm/projects/APOLLO?section=plan')
    expect(within(items[0]).getByText(/\(overdue\)/)).toBeInTheDocument()
    expect(
      within(items[0]).getByRole('link', { name: 'Apollo' }),
    ).toHaveAttribute('href', '/ppm/projects/APOLLO')
    expect(within(items[1]).queryByText(/overdue/)).not.toBeInTheDocument()
    expect(
      screen.getByText('You have 2 more open tasks due later.'),
    ).toBeInTheDocument()
  })

  it('says nothing is due soon, and how many are due later, when every task is later', () => {
    // Arrange
    mockTasks.mockReturnValue(
      loaded([task(1, 'Rollout', asCalendarDate('2026-12-01'))]),
    )

    // Act
    render(<MyProjectTasksWidget title="My project tasks" />)

    // Assert
    expect(screen.queryAllByRole('listitem')).toHaveLength(0)
    expect(
      screen.getByText(
        'Nothing is due by the end of next week. You have 1 open task due later.',
      ),
    ).toBeInTheDocument()
  })

  it('lists only overdue tasks, saying so, when set to Overdue', () => {
    // Arrange
    mockTasks.mockReturnValue(
      loaded([
        task(3, 'Design', asCalendarDate('2026-11-09')),
        task(4, 'Review', asCalendarDate('2026-11-10')),
        task(7, 'Build', asCalendarDate('2026-11-13')),
      ]),
    )

    // Act
    render(
      <MyProjectTasksWidget
        title="My project tasks"
        settings={{ 'due-window': 'overdue', rows: '1' }}
      />,
    )

    // Assert
    expect(screen.getAllByRole('listitem')).toHaveLength(1)
    expect(screen.getByText('And 1 more overdue.')).toBeInTheDocument()
    expect(
      screen.getByText('You have 1 more open task due later.'),
    ).toBeInTheDocument()
  })

  it('says nothing is due this week when set to Due this week and only later work remains', () => {
    // Arrange
    mockTasks.mockReturnValue(
      loaded([task(1, 'Rollout', asCalendarDate('2026-11-20'))]),
    )

    // Act
    render(
      <MyProjectTasksWidget
        title="My project tasks"
        settings={{ 'due-window': 'this-week' }}
      />,
    )

    // Assert
    expect(
      screen.getByText(
        'Nothing is due by the end of this week. You have 1 open task due later.',
      ),
    ).toBeInTheDocument()
  })

  it('leaves milestones out of the list and its counts when set to', () => {
    // Arrange
    mockTasks.mockReturnValue(
      loaded([
        task(3, 'Design', asCalendarDate('2026-11-12')),
        {
          ...task(4, 'Go live', asCalendarDate('2026-11-12')),
          type: { id: 2, name: 'Milestone' },
        },
        {
          ...task(5, 'Launch', asCalendarDate('2026-12-12')),
          type: { id: 2, name: 'Milestone' },
        },
      ]),
    )

    // Act
    render(
      <MyProjectTasksWidget
        title="My project tasks"
        settings={{ 'include-milestones': 'false' }}
      />,
    )

    // Assert
    expect(screen.getAllByRole('listitem')).toHaveLength(1)
    expect(screen.getByText('APOLLO-3 · Design')).toBeInTheDocument()
    expect(screen.queryByText(/due later/)).not.toBeInTheDocument()
  })

  it('says milestones are left out, rather than that there are no tasks, when only milestones are open', () => {
    // Arrange
    mockTasks.mockReturnValue(
      loaded([
        {
          ...task(4, 'Go live', asCalendarDate('2026-11-12')),
          type: { id: 2, name: 'Milestone' },
        },
      ]),
    )

    // Act
    render(
      <MyProjectTasksWidget
        title="My project tasks"
        settings={{ 'include-milestones': 'false' }}
      />,
    )

    // Assert
    expect(
      screen.getByText(/this widget is set to leave milestones out/),
    ).toBeInTheDocument()
    expect(
      screen.queryByText(/You have no open project tasks/),
    ).not.toBeInTheDocument()
  })

  it('lists the first tasks and counts the rest', () => {
    // Arrange
    const tasks = Array.from({ length: MY_PROJECT_TASKS_LIMIT + 3 }, (_, i) =>
      task(i + 1, `Task ${i + 1}`, asCalendarDate('2026-11-20')),
    )
    mockTasks.mockReturnValue(loaded(tasks))

    // Act
    render(<MyProjectTasksWidget title="My project tasks" />)

    // Assert
    expect(screen.getAllByRole('listitem')).toHaveLength(MY_PROJECT_TASKS_LIMIT)
    expect(
      screen.getByText('And 3 more due by the end of next week.'),
    ).toBeInTheDocument()
    expect(screen.queryByText(/due later/)).not.toBeInTheDocument()
  })

  it('lists as many tasks as its rows setting says', () => {
    // Arrange
    const tasks = Array.from({ length: 5 }, (_, i) =>
      task(i + 1, `Task ${i + 1}`, asCalendarDate('2026-11-20')),
    )
    mockTasks.mockReturnValue(loaded(tasks))

    // Act
    render(
      <MyProjectTasksWidget
        title="My project tasks"
        settings={{ rows: '3' }}
      />,
    )

    // Assert
    expect(screen.getAllByRole('listitem')).toHaveLength(3)
    expect(
      screen.getByText('And 2 more due by the end of next week.'),
    ).toBeInTheDocument()
  })

  it('says the tasks failed to load rather than that there are none', () => {
    // Arrange
    mockTasks.mockReturnValue({
      data: undefined,
      isLoading: false,
      isError: true,
    })

    // Act
    render(<MyProjectTasksWidget title="My project tasks" />)

    // Assert
    expect(screen.getByText('Could not load your tasks.')).toBeInTheDocument()
    expect(
      screen.queryByText(/You have no open project tasks/),
    ).not.toBeInTheDocument()
  })

  describe('reported state', () => {
    it('reports loading while the tasks load', () => {
      // Arrange
      mockTasks.mockReturnValue({
        data: undefined,
        isLoading: true,
        isError: false,
      })

      // Act
      const { reportedState } = renderReportingWidget(
        <MyProjectTasksWidget title="My project tasks" />,
      )

      // Assert
      expect(reportedState()).toBe('loading')
    })

    it('reports failed, though there is no data, when the query errors', () => {
      // Arrange
      mockTasks.mockReturnValue({
        data: undefined,
        isLoading: false,
        isError: true,
      })

      // Act
      const { reportedState } = renderReportingWidget(
        <MyProjectTasksWidget title="My project tasks" />,
      )

      // Assert
      expect(reportedState()).toBe('failed')
    })

    it('reports empty when there are no tasks at all', () => {
      // Arrange
      mockTasks.mockReturnValue(loaded([]))

      // Act
      const { reportedState } = renderReportingWidget(
        <MyProjectTasksWidget title="My project tasks" />,
      )

      // Assert
      expect(reportedState()).toBe('empty')
    })

    it('reports empty when the home context says no task is assigned and the query is skipped', () => {
      // Arrange
      mockHome.context = homeContext()
      mockTasks.mockReturnValue({
        data: undefined,
        isLoading: false,
        isError: false,
      })

      // Act
      const { reportedState } = renderReportingWidget(
        <MyProjectTasksWidget title="My project tasks" />,
      )

      // Assert
      expect(mockTasks).toHaveBeenCalledWith(expect.anything(), { skip: true })
      expect(reportedState()).toBe('empty')
    })

    it('reports rows when a task is due soon', () => {
      // Arrange
      mockTasks.mockReturnValue(
        loaded([task(1, 'Build', asCalendarDate('2026-11-13'))]),
      )

      // Act
      const { reportedState } = renderReportingWidget(
        <MyProjectTasksWidget title="My project tasks" />,
      )

      // Assert
      expect(reportedState()).toBe('rows')
    })

    it('reports rows, not empty, when every task is due later than next week', () => {
      // Arrange
      mockTasks.mockReturnValue(
        loaded([task(1, 'Rollout', asCalendarDate('2026-12-01'))]),
      )

      // Act
      const { reportedState } = renderReportingWidget(
        <MyProjectTasksWidget title="My project tasks" />,
      )

      // Assert
      expect(reportedState()).toBe('rows')
    })
  })
})

describe('OverdueTasksTile', () => {
  it('counts overdue tasks in the error colour, linking to the widget', () => {
    // Arrange
    mockTasks.mockReturnValue(
      loaded([
        task(1, 'Late', asCalendarDate('2026-11-01')),
        task(2, 'Today', asCalendarDate('2026-11-11')),
      ]),
    )

    // Act
    const { container } = render(<OverdueTasksTile title="Overdue tasks" />)

    // Assert
    const tile = screen.getByRole('button', {
      name: 'Overdue tasks assigned to you: 1',
    })
    expect(tile).toBeInTheDocument()
    expect(tileValueStyle(container)).toContain('var(--ant-color-error)')
  })

  it('counts zero without asking when the home context says there are no projects', () => {
    // Arrange
    mockHome.context = homeContext()
    mockTasks.mockReturnValue({
      data: undefined,
      isLoading: false,
      isError: false,
    })

    // Act
    render(<OverdueTasksTile title="Overdue tasks" />)

    // Assert
    expect(mockTasks).toHaveBeenCalledWith(expect.anything(), { skip: true })
    expect(
      screen.getByRole('button', { name: 'Overdue tasks assigned to you: 0' }),
    ).toBeInTheDocument()
  })

  it('shows a dash, not the last good count, after a failed refetch', () => {
    // Arrange
    mockTasks.mockReturnValue(
      loaded([task(1, 'Late', asCalendarDate('2026-11-01'))], true),
    )

    // Act
    render(<OverdueTasksTile title="Overdue tasks" />)

    // Assert
    expect(
      screen.getByRole('button', {
        name: 'Overdue tasks assigned to you: unavailable',
      }),
    ).toBeInTheDocument()
  })
})

describe('DueThisWeekTile', () => {
  it('counts tasks due by Saturday in the warning colour', () => {
    // Arrange
    mockTasks.mockReturnValue(
      loaded([
        task(1, 'Late', asCalendarDate('2026-11-01')),
        task(2, 'Today', asCalendarDate('2026-11-11')),
        task(3, 'Saturday', asCalendarDate('2026-11-14')),
        task(4, 'Sunday', asCalendarDate('2026-11-15')),
      ]),
    )

    // Act
    const { container } = render(<DueThisWeekTile title="Due this week" />)

    // Assert
    expect(
      screen.getByRole('button', { name: 'Due this week assigned to you: 2' }),
    ).toBeInTheDocument()
    expect(tileValueStyle(container)).toContain('var(--ant-color-warning)')
  })
})

describe('project tasks past midnight', () => {
  beforeEach(() => {
    startJustBeforeMidnight(2026, 11, 11)
    mockTasks.mockReturnValue(
      loaded([task(1, 'Due Wednesday', asCalendarDate('2026-11-11'))]),
    )
  })

  it('marks a listed task overdue once its due day is over', () => {
    // Arrange
    render(<MyProjectTasksWidget title="My project tasks" />)
    const before = screen.getByRole('listitem').textContent

    // Act
    passMidnight()

    // Assert
    expect(before).not.toContain('overdue')
    expect(screen.getByRole('listitem')).toHaveTextContent('overdue')
  })

  it('counts a task as overdue once its due day is over', () => {
    // Arrange
    render(<OverdueTasksTile title="Overdue tasks" />)
    const before = screen.getByRole('button').getAttribute('aria-label')

    // Act
    passMidnight()

    // Assert
    expect(before).toBe('Overdue tasks assigned to you: 0')
    expect(screen.getByRole('button')).toHaveAccessibleName(
      'Overdue tasks assigned to you: 1',
    )
  })
})
