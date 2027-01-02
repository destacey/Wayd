import React, { Suspense } from 'react'
import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import EmployeeDetailsPage from './page'

const employee = {
  id: 'employee-1',
  key: 42,
  displayName: 'Ada Lovelace',
  isActive: true,
  email: 'ada.lovelace@acme.example',
  employeeNumber: 'E-0042',
  jobTitle: 'Principal Engineer',
  ownership: 'Owned',
}

const mockHasPermissionClaim = vi.hoisted(() =>
  vi.fn((_claim: string) => false),
)
const mockUseGetEmployeeQuery = vi.hoisted(() => vi.fn())

vi.mock('next/dynamic', () => {
  return {
    default: () => {
      const DynamicComponent = ({ employeeId }: { employeeId: string }) => (
        <div data-testid="employee-cycle-time-report">{employeeId}</div>
      )
      return DynamicComponent
    },
  }
})

const mockUseGetEmployeeActivitiesQuery = vi.hoisted(() =>
  vi.fn((_arg: unknown, _options: { skip: boolean }) => ({
    currentData: undefined,
    isLoading: false,
  })),
)

// The page renders RecordLayout, which reads the section from the URL and
// navigates with router.replace — so the route is the thing to assert on.
let mockSearchParams = new URLSearchParams()
const mockReplace = vi.fn((url: string) => {
  const query = url.split('?')[1] ?? ''
  mockSearchParams = new URLSearchParams(query)
})

// jsdom has no matchMedia, so useBreakpoint reports no md and RecordLayout
// renders its compact Select. Pin a wide viewport so both the section rail and
// the record facts rail are asserted — facts auto-collapse below xl.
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

vi.mock('next/navigation', () => ({
  notFound: vi.fn(),
  usePathname: () => '/organizations/employees/42',
  useRouter: () => ({ replace: mockReplace, push: vi.fn() }),
  useSearchParams: () => mockSearchParams,
}))

vi.mock('@/src/components/common/page-title', () => {
  const PageTitle = ({
    title,
    subtitle,
    actions,
  }: {
    title: React.ReactNode
    subtitle?: React.ReactNode
    actions?: React.ReactNode
  }) => (
    <div>
      <h1>{title}</h1>
      {subtitle && <div>{subtitle}</div>}
      {actions}
    </div>
  )
  return { default: PageTitle }
})

vi.mock('@/src/components/common', () => ({
  InactiveTag: ({ isActive }: { isActive: boolean }) => (
    <span>{isActive ? 'Active' : 'Inactive'}</span>
  ),
  PageActions: ({ actionItems }: { actionItems: any[] }) => {
    const buttons = actionItems.flatMap((item) => item.children ?? item)

    return (
      <div>
        {buttons.map((item) => (
          <button key={item.key} type="button" onClick={item.onClick}>
            {item.label}
          </button>
        ))}
      </div>
    )
  },
}))

vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({
    hasClaim: vi.fn(() => true),
    hasPermissionClaim: mockHasPermissionClaim,
  }),
}))

vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({
    error: vi.fn(),
  }),
}))

vi.mock('@/src/hooks/use-document-title', () => ({
  useDocumentTitle: vi.fn(),
}))

vi.mock(import('@/src/hooks'), async () => {
  const { useState } = await vi.importActual<typeof import('react')>('react')
  return {
    useAppDispatch: () => vi.fn(),
    useToday: (
      await vi.importActual<typeof import('@/src/hooks/use-today')>(
        '@/src/hooks/use-today',
      )
    ).useToday,
    useFeatureFlag: () => ({ isEnabled: false, isLoading: false }),
    // The facts rail remembers whether it is hidden. This mock replaces the
    // whole hooks barrel, so a plain state hook stands in for the real one.
    useLocalStorageState: <T,>(_key: string, initial: T) => useState(initial),
  }
})

vi.mock('@/src/store/features/organizations/employee-api', () => ({
  useGetEmployeeQuery: mockUseGetEmployeeQuery,
  useGetDirectReportsQuery: vi.fn(() => ({
    data: [],
    isLoading: false,
  })),
  useGetEmployeeWorkSummaryQuery: vi.fn(() => ({
    data: undefined,
    isLoading: false,
  })),
  useGetEmployeeActivitiesQuery: mockUseGetEmployeeActivitiesQuery,
  useLazyGetEmployeeActivitiesQuery: () => [vi.fn()],
}))

vi.mock('@/src/components/common/activities', () => ({
  ACTIVITY_LOG_PAGE_SIZE: 50,
  ActivityLogExportButton: () => <button type="button">Export</button>,
  ActivityLogTimeline: () => <div data-testid="activity-log-timeline" />,
  useActivityLog: () => ({ timelineProps: {} }),
}))

vi.mock('@/src/store/features/organization/team-members-api', () => ({
  useGetEmployeeTeamMembershipsQuery: vi.fn(() => ({
    data: [],
    isLoading: false,
  })),
}))

vi.mock('./_components/employee-capacity', () => {
  const MockEmployeeCapacity = () => <div data-testid="employee-capacity" />
  MockEmployeeCapacity.displayName = 'MockEmployeeCapacity'
  return { default: MockEmployeeCapacity }
})

vi.mock('./_components/employee-teams-grid', () => {
  const EmployeeTeamsGrid = () => <div>Employee Teams Grid</div>
  return { default: EmployeeTeamsGrid }
})

vi.mock(
  '@/src/app/organizations/employees/_components/delete-employee-form',
  () => {
    const DeleteEmployeeForm = () => <div>Delete Employee Form</div>
    return { default: DeleteEmployeeForm }
  },
)

vi.mock('./_components/release-employee-form', () => {
  const ReleaseEmployeeForm = () => <div>Release Employee Form</div>
  return { default: ReleaseEmployeeForm }
})

vi.mock('./_components/activate-employee-form', () => {
  const ActivateEmployeeForm = () => <div>Activate Employee Form</div>
  return { default: ActivateEmployeeForm }
})

const renderPage = async () => {
  const params = Promise.resolve({ key: '42' }) as Promise<{
    key: string
  }> & { status: string; value: { key: string } }
  params.status = 'fulfilled'
  params.value = { key: '42' }

  await act(async () =>
    render(
      <Suspense fallback={<div>Loading employee page</div>}>
        <EmployeeDetailsPage params={params} />
      </Suspense>,
    ),
  )
}

const showEmployee = (overrides: Partial<typeof employee> = {}) =>
  mockUseGetEmployeeQuery.mockReturnValue({
    data: { ...employee, ...overrides },
    isLoading: false,
    error: undefined,
  })

describe('EmployeeDetailsPage', () => {
  beforeEach(() => {
    mockHasPermissionClaim.mockReturnValue(false)
    showEmployee()
  })

  it('reaches the cycle time report from the section rail', async () => {
    // Arrange
    const user = userEvent.setup()
    const params = Promise.resolve({ key: '42' }) as Promise<{
      key: string
    }> & { status: string; value: { key: string } }
    params.status = 'fulfilled'
    params.value = { key: '42' }

    await act(async () =>
      render(
        <Suspense fallback={<div>Loading employee page</div>}>
          <EmployeeDetailsPage params={params} />
        </Suspense>,
      ),
    )

    expect(
      screen.queryByTestId('employee-cycle-time-report'),
    ).not.toBeInTheDocument()

    // Act — the rail is the only path; the Actions menu is for actions,
    // not a second route to a section that is permanently listed.
    await user.click(await screen.findByRole('tab', { name: /Cycle Time/ }))

    // Assert
    expect(mockReplace).toHaveBeenCalledWith(
      '/organizations/employees/42?section=cycle-time-report',
      { scroll: false },
    )
  })

  it('renders the cycle time report when the URL selects it', async () => {
    // Arrange — arriving by deep link, the case tab state could not express
    mockSearchParams = new URLSearchParams('section=cycle-time-report')
    const params = Promise.resolve({ key: '42' }) as Promise<{
      key: string
    }> & {
      status: string
      value: { key: string }
    }
    params.status = 'fulfilled'
    params.value = { key: '42' }

    // Act
    await act(async () =>
      render(
        <Suspense fallback={<div>Loading employee page</div>}>
          <EmployeeDetailsPage params={params} />
        </Suspense>,
      ),
    )

    // Assert
    expect(
      await screen.findByTestId('employee-cycle-time-report'),
    ).toHaveTextContent(employee.id)
  })

  it('carries the employee facts in the record panel, not a Details section', async () => {
    // Arrange — the facts belong to the record, not to a section, so start on
    // the default one rather than inheriting the previous test's deep link.
    mockSearchParams = new URLSearchParams()
    const user = userEvent.setup()
    const params = Promise.resolve({ key: '42' }) as Promise<{
      key: string
    }> & {
      status: string
      value: { key: string }
    }
    params.status = 'fulfilled'
    params.value = { key: '42' }

    await act(async () =>
      render(
        <Suspense fallback={<div>Loading employee page</div>}>
          <EmployeeDetailsPage params={params} />
        </Suspense>,
      ),
    )

    // Act — the panel is closed by default, so the content keeps the width.
    await user.click(
      await screen.findByRole('button', { name: 'Show Details' }),
    )

    // Assert — the facts are in the panel...
    expect(screen.getByText(employee.email)).toBeInTheDocument()
    expect(screen.getByText(employee.employeeNumber)).toBeInTheDocument()
    // ...and no Details section duplicates them in the rail beside it.
    expect(screen.queryByRole('tab', { name: /Details/ })).toBeNull()
  })

  it('loads the activity only once its section is open', async () => {
    // Arrange
    mockSearchParams = new URLSearchParams()
    mockUseGetEmployeeActivitiesQuery.mockClear()
    const params = Promise.resolve({ key: '42' }) as Promise<{
      key: string
    }> & {
      status: string
      value: { key: string }
    }
    params.status = 'fulfilled'
    params.value = { key: '42' }

    // Act
    await act(async () =>
      render(
        <Suspense fallback={<div>Loading employee page</div>}>
          <EmployeeDetailsPage params={params} />
        </Suspense>,
      ),
    )

    // Assert
    expect(
      await screen.findByRole('tab', { name: /Activity/ }),
    ).toBeInTheDocument()
    expect(screen.queryByTestId('activity-log-timeline')).toBeNull()
    expect(mockUseGetEmployeeActivitiesQuery).toHaveBeenLastCalledWith(
      expect.objectContaining({ idOrKey: employee.id }),
      { skip: true },
    )
  })

  it('renders the activity timeline and its export when the URL selects it', async () => {
    // Arrange
    mockSearchParams = new URLSearchParams('section=activities')
    mockUseGetEmployeeActivitiesQuery.mockClear()
    const params = Promise.resolve({ key: '42' }) as Promise<{
      key: string
    }> & {
      status: string
      value: { key: string }
    }
    params.status = 'fulfilled'
    params.value = { key: '42' }

    // Act
    await act(async () =>
      render(
        <Suspense fallback={<div>Loading employee page</div>}>
          <EmployeeDetailsPage params={params} />
        </Suspense>,
      ),
    )

    // Assert
    expect(
      await screen.findByTestId('activity-log-timeline'),
    ).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Export' })).toBeInTheDocument()
    expect(mockUseGetEmployeeActivitiesQuery).toHaveBeenLastCalledWith(
      expect.objectContaining({ idOrKey: employee.id }),
      { skip: false },
    )
  })

  describe('ownership actions', () => {
    beforeEach(() => {
      mockSearchParams = new URLSearchParams()
      mockHasPermissionClaim.mockImplementation(
        (claim: string) => claim === 'Permissions.Employees.Update',
      )
    })

    it('offers to release a synced employee and opens the release form', async () => {
      // Arrange
      const user = userEvent.setup()
      showEmployee({ ownership: 'Managed' })
      await renderPage()

      // Act
      await user.click(screen.getByRole('button', { name: 'Release to Wayd' }))

      // Assert
      expect(screen.getByText('Release Employee Form')).toBeInTheDocument()
      expect(screen.queryByRole('button', { name: 'Activate' })).toBeNull()
    })

    it('offers to activate an inactive employee Wayd owns and opens the activate form', async () => {
      // Arrange
      const user = userEvent.setup()
      showEmployee({ ownership: 'Owned', isActive: false })
      await renderPage()

      // Act
      await user.click(screen.getByRole('button', { name: 'Activate' }))

      // Assert
      expect(screen.getByText('Activate Employee Form')).toBeInTheDocument()
      expect(
        screen.queryByRole('button', { name: 'Release to Wayd' }),
      ).toBeNull()
    })

    it('offers neither to an active employee Wayd owns', async () => {
      // Arrange
      showEmployee({ ownership: 'Owned', isActive: true })

      // Act
      await renderPage()

      // Assert
      expect(
        screen.queryByRole('button', { name: 'Release to Wayd' }),
      ).toBeNull()
      expect(screen.queryByRole('button', { name: 'Activate' })).toBeNull()
    })

    it('offers neither without permission to update employees', async () => {
      // Arrange
      mockHasPermissionClaim.mockReturnValue(false)
      showEmployee({ ownership: 'Managed', isActive: false })

      // Act
      await renderPage()

      // Assert
      expect(
        screen.queryByRole('button', { name: 'Release to Wayd' }),
      ).toBeNull()
      expect(screen.queryByRole('button', { name: 'Activate' })).toBeNull()
    })
  })
})
