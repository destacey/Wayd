import React from 'react'
import { render, screen } from '@testing-library/react'
import { refused } from '@/src/services/api-response-error-test-utils'
import MyIntakeRequestsPage from './page'

vi.mock('@/src/components/common', () => ({
  PageTitle: ({ title }: { title: string }) => <h1>{title}</h1>,
}))

vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({ hasPermissionClaim: () => true }),
}))

const mockError = vi.fn()

// Only the toasts the page shows; the rest of the message API is unused.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useMessage: (() => ({
      error: mockError,
      success: vi.fn(),
    })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
  }),
)

let mockEmployeeId: string | null = 'e-1'
vi.mock('@/src/hooks', () => ({
  useDocumentTitle: vi.fn(),
  useLinkedEmployee: () => ({
    employeeId: mockEmployeeId,
    hasLinkedEmployee: mockEmployeeId !== null,
  }),
}))

vi.mock('@/src/components/hoc', () => ({
  authorizePage: (Component: React.ComponentType<any>) => Component,
  requireFeatureFlag: (Component: React.ComponentType<any>) => Component,
}))

// The grid has its own suite; here only what the page asks it to show matters.
vi.mock('../_components/intake-requests-grid', () => ({
  default: ({ requests }: { requests?: { title: string }[] }) => (
    <ul>
      {requests?.map((r) => (
        <li key={r.title}>{r.title}</li>
      ))}
    </ul>
  ),
}))

const mockUseGetIntakeRequestsQuery = vi.fn()
vi.mock('@/src/store/features/demand-management/demand-management-api', () => ({
  useGetIntakeRequestsQuery: (...args: unknown[]) =>
    mockUseGetIntakeRequestsQuery(...args),
  useGetNeedByBasesQuery: () => ({ data: [] }),
}))

describe('MyIntakeRequestsPage', () => {
  beforeEach(() => {
    mockEmployeeId = 'e-1'
    mockUseGetIntakeRequestsQuery.mockReset()
    mockError.mockClear()
    mockUseGetIntakeRequestsQuery.mockReturnValue({
      data: [{ title: 'New laptop' }],
      isLoading: false,
      refetch: vi.fn(),
    })
  })

  it("asks the server for the caller's own requests", () => {
    // Arrange / Act
    render(<MyIntakeRequestsPage />)

    // Assert
    expect(mockUseGetIntakeRequestsQuery).toHaveBeenCalledWith(
      { mine: true },
      { skip: false },
    )
    expect(screen.getByText('New laptop')).toBeInTheDocument()
  })

  it('explains why there is nothing to show for an account with no linked employee', () => {
    // Arrange
    mockEmployeeId = null

    // Act
    render(<MyIntakeRequestsPage />)

    // Assert
    expect(mockUseGetIntakeRequestsQuery).toHaveBeenCalledWith(
      { mine: true },
      { skip: true },
    )
    expect(
      screen.getByText('Your account is not linked to an employee record.'),
    ).toBeInTheDocument()
  })

  it.each([
    [
      'a 400 shows its detail',
      refused({ status: 400, detail: 'The filter is not valid.' }),
      'The filter is not valid.',
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'Failed to load your requests.',
    ],
  ])('says why the list failed to load: %s', (_, error, shown) => {
    // Arrange
    mockUseGetIntakeRequestsQuery.mockReturnValue({
      isLoading: false,
      refetch: vi.fn(),
      error,
    })

    // Act
    render(<MyIntakeRequestsPage />)

    // Assert
    expect(mockError).toHaveBeenCalledWith(shown)
    expect(mockError).toHaveBeenCalledTimes(1)
  })
})
