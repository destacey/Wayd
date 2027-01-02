import { render, screen, within } from '@testing-library/react'
import {
  passMidnight,
  startJustBeforeMidnight,
} from '@/src/hooks/use-today-test-utils'
import { asCalendarDate } from '@/src/utils/calendar-date'
import EmployeeFacts from './employee-facts'

const mockDirectReports = vi.fn()

vi.mock('@/src/store/features/organizations/employee-api', () => ({
  useGetDirectReportsQuery: (...args: unknown[]) => mockDirectReports(...args),
}))

const employee = {
  id: 'employee-1',
  key: 1042,
  displayName: 'Priya Raghunathan',
  email: 'priya.raghunathan@acme.example',
  employeeNumber: 'E-10428',
  isActive: true,
  emails: [],
} as any

const report = (id: string, key: number, displayName: string) => ({
  id,
  key,
  displayName,
})

describe('EmployeeFacts', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockDirectReports.mockReturnValue({ data: [], isLoading: false })
  })

  it('always shows the manager, including when there is none', () => {
    // Arrange / Act
    render(<EmployeeFacts employee={employee} />)

    // Assert
    expect(screen.getByText('Manager')).toBeInTheDocument()
    expect(screen.getByText('No manager assigned')).toBeInTheDocument()
  })

  it('adds a month of tenure once midnight passes into it', () => {
    // Arrange
    startJustBeforeMidnight(2026, 3, 10)
    render(
      <EmployeeFacts
        employee={{ ...employee, hireDate: asCalendarDate('2025-03-11') }}
      />,
    )
    const before = screen.queryByText(/11m/)

    // Act
    passMidnight()

    // Assert
    expect(before).not.toBeNull()
    expect(screen.getByText(/1y 0m/)).toBeInTheDocument()
  })

  it('links to the manager when there is one', () => {
    // Arrange / Act
    render(
      <EmployeeFacts
        employee={{
          ...employee,
          manager: { id: 'm1', key: 77, name: 'Daniel Okonkwo' },
        }}
      />,
    )

    // Assert
    expect(
      screen.getByRole('link', { name: /Daniel Okonkwo/ }),
    ).toHaveAttribute('href', '/organizations/employees/77')
  })

  it('omits direct reports entirely when there are none', () => {
    // Arrange / Act — most people have none, so an empty row would be noise.
    render(<EmployeeFacts employee={employee} />)

    // Assert
    expect(screen.queryByText('Direct Reports')).toBeNull()
  })

  it('lists direct reports in name order', () => {
    // Arrange
    mockDirectReports.mockReturnValue({
      data: [report('r1', 11, 'wei chen'), report('r2', 12, 'Amara Sithole')],
      isLoading: false,
    })

    // Act
    render(<EmployeeFacts employee={employee} />)

    // Assert — case-insensitive, so a lowercase name does not sort to the end
    expect(screen.getByText('Direct Reports')).toBeInTheDocument()
    const names = screen.getAllByRole('link').map((l) => l.textContent)
    expect(names.indexOf('Amara Sithole')).toBeLessThan(
      names.indexOf('wei chen'),
    )
  })

  it('does not repeat the job title the header already carries', () => {
    // Arrange / Act
    render(
      <EmployeeFacts
        employee={{ ...employee, jobTitle: 'Principal Engineer' }}
      />,
    )

    // Assert
    expect(screen.queryByText('Job Title')).toBeNull()
  })

  it('names the people system that manages a synced employee, with no access end date', () => {
    // Arrange / Act
    render(
      <EmployeeFacts
        employee={{ ...employee, ownership: 'Managed', connector: 'Workday' }}
      />,
    )

    // Assert
    expect(screen.getByText('Ownership')).toBeInTheDocument()
    expect(screen.getByText('Managed')).toBeInTheDocument()
    expect(screen.getByText('· Workday')).toBeInTheDocument()
    expect(screen.queryByText('Access End Date')).toBeNull()
  })

  it('shows the access end date of an employee Wayd owns', () => {
    // Arrange / Act
    render(
      <EmployeeFacts
        employee={{
          ...employee,
          ownership: 'Owned',
          connector: 'Workday',
          accessEndDate: '2026-12-31',
        }}
      />,
    )

    // Assert — a released employee keeps its connector, but no sync manages it
    expect(screen.getByText('Owned')).toBeInTheDocument()
    expect(screen.queryByText('· Workday')).toBeNull()
    expect(screen.getByText('Access End Date')).toBeInTheDocument()
    expect(screen.getByText('Dec 31, 2026')).toBeInTheDocument()
  })

  it('says when an employee Wayd owns has no access end date', () => {
    // Arrange / Act — owned employees from before the rule may have none
    render(
      <EmployeeFacts
        employee={{ ...employee, ownership: 'Owned', accessEndDate: null }}
      />,
    )

    // Assert
    const row = screen.getByText('Access End Date').parentElement!
    expect(within(row).getByText('Not provided')).toBeInTheDocument()
  })
})
