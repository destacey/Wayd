import type { Mock } from 'vitest'
import React from 'react'
import { render, screen } from '@testing-library/react'
import EmployeeWorkItems from './employee-work-items'
import { useGetEmployeeOpenWorkItemsQuery } from '@/src/store/features/organizations/employee-api'

vi.mock('@/src/store/features/organizations/employee-api', () => ({
  useGetEmployeeOpenWorkItemsQuery: vi.fn(),
}))

vi.mock('@/src/components/common/work', () => ({
  WorkItemsGrid: ({ workItems }: { workItems: { key: string }[] }) => (
    <div data-testid="work-items-grid">{workItems.length} items</div>
  ),
}))

const mockQuery = useGetEmployeeOpenWorkItemsQuery as unknown as Mock

describe('EmployeeWorkItems', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockQuery.mockReturnValue({
      data: [{ key: 'PLT-1' }, { key: 'PLT-2' }],
      isLoading: false,
      refetch: vi.fn(),
    })
  })

  it('renders the shared work items grid with the fetched items', () => {
    // Arrange / Act
    render(<EmployeeWorkItems employeeId="e1" />)

    // Assert
    expect(screen.getByTestId('work-items-grid')).toHaveTextContent('2 items')
  })

  it('requests open work for the employee', () => {
    // Arrange / Act
    render(<EmployeeWorkItems employeeId="e1" />)

    // Assert
    expect(mockQuery).toHaveBeenCalledWith('e1', { skip: false })
  })

  it('skips the query until an employee id is known', () => {
    // Arrange / Act
    render(<EmployeeWorkItems employeeId="" />)

    // Assert
    expect(mockQuery).toHaveBeenCalledWith('', { skip: true })
  })
})
