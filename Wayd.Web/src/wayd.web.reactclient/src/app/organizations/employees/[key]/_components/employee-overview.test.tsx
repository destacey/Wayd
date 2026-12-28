import type { Mock } from 'vitest'
import React from 'react'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import EmployeeOverview from './employee-overview'
import {
  useGetDirectReportsQuery,
  useGetEmployeeWorkSummaryQuery,
} from '@/src/store/features/organizations/employee-api'
import { useGetEmployeeTeamMembershipsQuery } from '@/src/store/features/organization/team-members-api'

vi.mock('@/src/store/features/organizations/employee-api', () => ({
  useGetDirectReportsQuery: vi.fn(),
  useGetEmployeeWorkSummaryQuery: vi.fn(),
}))

vi.mock('@/src/store/features/organization/team-members-api', () => ({
  useGetEmployeeTeamMembershipsQuery: vi.fn(),
}))

const mockReports = useGetDirectReportsQuery as unknown as Mock
const mockSummary = useGetEmployeeWorkSummaryQuery as unknown as Mock
const mockTeams = useGetEmployeeTeamMembershipsQuery as unknown as Mock

const employee = { id: 'e1', displayName: 'Ada Lovelace' } as any

const navigate = vi.fn()
const renderOverview = () =>
  render(
    <EmployeeOverview employee={employee} onNavigateToSection={navigate} />,
  )

const setSummary = ({
  open = 0,
  averageCycleTimeDays = null as number | null,
} = {}) => {
  mockSummary.mockReturnValue({
    data: { openWorkItemsCount: open, cycleTime: { averageCycleTimeDays } },
    isLoading: false,
  })
}

describe('EmployeeOverview', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockTeams.mockReturnValue({ data: [], isLoading: false })
    mockReports.mockReturnValue({ data: [], isLoading: false })
    setSummary()
  })

  it('omits the direct reports block and tile when there are none', () => {
    // Arrange / Act — most people manage nobody
    renderOverview()

    // Assert
    expect(screen.queryByText('Direct Reports')).toBeNull()
  })

  it('shows direct reports when the employee has them', () => {
    // Arrange
    mockReports.mockReturnValue({
      data: [
        { id: 'r1', key: 7, displayName: 'Wei Chen', jobTitle: 'Engineer' },
      ],
      isLoading: false,
    })

    // Act
    renderOverview()

    // Assert
    expect(screen.getAllByText('Direct Reports').length).toBeGreaterThan(0)
    expect(screen.getByRole('link', { name: 'Wei Chen' })).toHaveAttribute(
      'href',
      '/organizations/employees/7',
    )
  })

  it('omits the teams block when the employee is on no teams', () => {
    // Arrange / Act — the tile still reports 0; a large empty card below it
    // would only take up space.
    renderOverview()

    // Assert — the tile keeps its title, so count how many 'Teams' appear:
    // one (the tile) means the block is absent.
    expect(screen.getAllByText('Teams')).toHaveLength(1)
  })

  it('shows the teams block once the employee is on a team', () => {
    // Arrange
    mockTeams.mockReturnValue({
      data: [
        {
          team: { id: 't1', key: 14, name: 'Platform Core', type: 'Team' },
          roles: [],
        },
      ],
      isLoading: false,
    })

    // Act
    renderOverview()

    // Assert
    // Two: the metric tile and the block heading below it.
    expect(screen.getAllByText('Teams')).toHaveLength(2)
  })

  it('links each team to the route for its type', () => {
    // Arrange
    mockTeams.mockReturnValue({
      data: [
        {
          team: { id: 't1', key: 14, name: 'Platform Core', type: 'Team' },
          roles: [],
        },
        {
          team: { id: 't2', key: 3, name: 'Platform', type: 'Team of Teams' },
          roles: [],
        },
      ],
      isLoading: false,
    })

    // Act
    renderOverview()

    // Assert
    expect(screen.getByRole('link', { name: 'Platform Core' })).toHaveAttribute(
      'href',
      '/organizations/teams/14',
    )
    expect(screen.getByRole('link', { name: 'Platform' })).toHaveAttribute(
      'href',
      '/organizations/team-of-teams/3',
    )
  })

  it('omits the assigned work items tile when there is no open work', () => {
    // Arrange / Act
    renderOverview()

    // Assert
    expect(screen.queryByText('Assigned Work Items')).toBeNull()
  })

  it('shows the assigned work items tile when work is assigned', () => {
    // Arrange
    setSummary({ open: 2 })

    // Act
    renderOverview()

    // Assert
    expect(screen.getByText('Assigned Work Items')).toBeInTheDocument()
    expect(screen.getByText('2')).toBeInTheDocument()
  })

  it('omits the cycle time tile when nothing completed in the window', () => {
    // Arrange / Act
    renderOverview()

    // Assert
    expect(screen.queryByText('Avg Cycle Time')).toBeNull()
  })

  it('shows the average cycle time of recently completed work', () => {
    // Arrange
    setSummary({ averageCycleTimeDays: 5 })

    // Act
    renderOverview()

    // Assert — antd's Statistic splits the value across integer and decimal
    // spans, so match the rendered card rather than a single text node.
    // CycleTimeMetric renders at precision 2, as elsewhere in the app.
    expect(screen.getByText('Avg Cycle Time')).toBeInTheDocument()
    expect(screen.getByText('Last 90 days')).toBeInTheDocument()
    expect(
      screen.getByText('Avg Cycle Time').closest('.ant-card')?.textContent,
    ).toContain('5.00')
  })

  it('navigates to the section a tile summarises', async () => {
    // Arrange
    const user = userEvent.setup()
    setSummary({ open: 1 })
    renderOverview()

    // Act
    await user.click(
      screen.getByRole('button', { name: 'Assigned Work Items' }),
    )

    // Assert
    expect(navigate).toHaveBeenCalledWith('work-items')
  })

  it('reaches a tile by keyboard, not only by mouse', async () => {
    // Arrange
    const user = userEvent.setup()
    renderOverview()

    // Act
    screen.getByRole('button', { name: 'Teams' }).focus()
    await user.keyboard('{Enter}')

    // Assert
    expect(navigate).toHaveBeenCalledWith('teams')
  })

  it('leaves direct reports unlinked — it has no section of its own', () => {
    // Arrange
    mockReports.mockReturnValue({
      data: [{ id: 'r1', key: 7, displayName: 'Wei Chen' }],
      isLoading: false,
    })

    // Act
    renderOverview()

    // Assert
    expect(screen.queryByRole('button', { name: 'Direct Reports' })).toBeNull()
  })

  it('asks for the work summary of this employee', () => {
    // Arrange / Act
    renderOverview()

    // Assert
    expect(mockSummary).toHaveBeenCalledWith('e1', { skip: false })
  })

  it('draws both work tiles without figures while the summary loads', () => {
    // Arrange
    mockSummary.mockReturnValue({ data: undefined, isLoading: true })

    // Act
    renderOverview()

    // Assert
    for (const name of ['Assigned Work Items', 'Avg Cycle Time'])
      expect(
        screen.getByRole('button', { name }).querySelector('.ant-skeleton'),
      ).toBeInTheDocument()
  })

  it('offers a retry when the summary fails to load', async () => {
    // Arrange
    const refetch = vi.fn()
    mockSummary.mockReturnValue({
      data: undefined,
      isLoading: false,
      isFetching: false,
      error: { kind: 'api-response', status: 500, url: '', headers: {} },
      refetch,
    })

    // Act
    renderOverview()
    await userEvent.click(screen.getByRole('button', { name: /Retry/ }))

    // Assert
    expect(
      screen.getByText('Failed to load the assigned work figures.'),
    ).toBeInTheDocument()
    expect(refetch).toHaveBeenCalledTimes(1)
  })

  it('keeps the error up, without loading tiles, while a retry runs', () => {
    // Arrange
    mockSummary.mockReturnValue({
      data: undefined,
      isLoading: true,
      isFetching: true,
      error: { kind: 'api-response', status: 500, url: '', headers: {} },
    })

    // Act
    renderOverview()

    // Assert
    expect(
      screen.getByText('Failed to load the assigned work figures.'),
    ).toBeInTheDocument()
    expect(screen.queryByText('Assigned Work Items')).toBeNull()
    expect(screen.queryByText('Avg Cycle Time')).toBeNull()
  })

  it('shows neither tiles nor error to someone who may not see work items', () => {
    // Arrange
    mockSummary.mockReturnValue({
      data: undefined,
      isLoading: false,
      error: { kind: 'api-response', status: 403, url: '', headers: {} },
    })

    // Act
    renderOverview()

    // Assert
    expect(screen.queryByText('Assigned Work Items')).toBeNull()
    expect(screen.queryByText('Avg Cycle Time')).toBeNull()
    expect(screen.queryByText(/Failed to load/)).toBeNull()
  })
})
