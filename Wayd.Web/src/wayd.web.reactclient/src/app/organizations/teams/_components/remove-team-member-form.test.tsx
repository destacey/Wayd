import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-response-error'
import {
  passMidnight,
  startJustBeforeMidnight,
} from '@/src/hooks/use-today-test-utils'
import RemoveTeamMemberForm from './remove-team-member-form'
import { asCalendarDate } from '@/src/utils/calendar-date'

// Mock window.getComputedStyle for Ant Design Modal
Object.defineProperty(window, 'getComputedStyle', {
  value: () => ({
    getPropertyValue: () => '',
  }),
})

const mockMessageSuccess = vi.fn()
const mockMessageError = vi.fn()
// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: mockMessageSuccess,
    error: mockMessageError,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

let mockCapacityEnabled = true
vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  useFeatureFlag: () => ({ isEnabled: mockCapacityEnabled, isLoading: false }),
}))

const mockRemoveTeamMember = vi.fn()
vi.mock(
  import('@/src/store/features/organization/team-members-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useRemoveTeamMemberMutation: (() => [
      mockRemoveTeamMember,
    ]) as unknown as typeof import('@/src/store/features/organization/team-members-api').useRemoveTeamMemberMutation,
    useRemoveTeamOfTeamsMemberMutation: (() => [
      vi.fn(),
    ]) as unknown as typeof import('@/src/store/features/organization/team-members-api').useRemoveTeamOfTeamsMemberMutation,
  }),
)

const mockChangeAllocations = vi.fn()
let mockAllocations: unknown[] = []
vi.mock(
  import('@/src/store/features/organization/employee-allocations-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    // The allocations as data only; the rest of the query result is unused.
    useGetEmployeeAllocationsQuery: ((
      _arg: unknown,
      options: { skip?: boolean },
    ) => ({
      data: options?.skip ? undefined : mockAllocations,
    })) as unknown as typeof import('@/src/store/features/organization/employee-allocations-api').useGetEmployeeAllocationsQuery,
    useChangeEmployeeAllocationsMutation: (() => [
      mockChangeAllocations,
    ]) as unknown as typeof import('@/src/store/features/organization/employee-allocations-api').useChangeEmployeeAllocationsMutation,
  }),
)

const refused = (status: number, detail: string): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/organization/teams/team-1/members/employee-1',
  headers: {},
  detail,
})

const member = {
  employee: { id: 'employee-1', key: 1, name: 'Ada Lovelace' },
  team: { id: 'team-1', key: 1, name: 'Cards', code: 'CARDS', type: 'Team' },
  roles: [],
}

const allocation = (overrides: Record<string, unknown> = {}) => ({
  id: 'allocation-1',
  team: { id: 'team-1', key: 1, name: 'Cards', code: 'CARDS', type: 'Team' },
  role: { id: 'role-1', key: 1, name: 'Engineer' },
  start: asCalendarDate('2020-01-01'),
  end: undefined,
  percent: 50,
  canManage: true,
  ...overrides,
})

const renderForm = (onFormComplete = vi.fn()) =>
  render(
    <RemoveTeamMemberForm
      teamId="team-1"
      teamType="Team"
      member={member as never}
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )

const endAllocationLabel = 'Also end their allocation to this team from today'

describe('RemoveTeamMemberForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    vi.useFakeTimers({ now: new Date(2026, 2, 10, 12), toFake: ['Date'] })
    mockCapacityEnabled = true
    mockAllocations = []
    mockRemoveTeamMember.mockResolvedValue({ data: undefined })
    mockChangeAllocations.mockResolvedValue({ data: undefined })
  })

  it('removes the member without touching allocations when they have none on the team', async () => {
    const onFormComplete = vi.fn()
    renderForm(onFormComplete)

    expect(screen.queryByText(endAllocationLabel)).not.toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Remove' }))

    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(mockRemoveTeamMember).toHaveBeenCalledWith({
      teamId: 'team-1',
      employeeId: 'employee-1',
    })
    expect(mockChangeAllocations).not.toHaveBeenCalled()
  })

  it('ends the allocation in each role from today when the option is left on', async () => {
    mockAllocations = [
      allocation(),
      allocation({ id: 'allocation-2', role: undefined }),
      allocation({ id: 'allocation-3', team: { id: 'team-2' } }),
    ]
    const onFormComplete = vi.fn()
    renderForm(onFormComplete)

    expect(screen.getByText(endAllocationLabel)).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Remove' }))

    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    const { employeeId, request } = mockChangeAllocations.mock.calls[0][0]
    expect(employeeId).toBe('employee-1')
    expect(request.changes).toEqual([
      expect.objectContaining({
        teamId: 'team-1',
        roleId: 'role-1',
        percent: 0,
      }),
      expect.objectContaining({
        teamId: 'team-1',
        roleId: undefined,
        percent: 0,
      }),
    ])
    expect(request.changes[0].start).toMatch(/^\d{4}-\d{2}-\d{2}$/)
    expect(request.changes[0].end).toBeUndefined()
  })

  it('ends the allocation from the new day when confirmed after midnight', async () => {
    // Arrange
    startJustBeforeMidnight(2026, 3, 10)
    mockAllocations = [allocation()]
    renderForm()

    // Act
    passMidnight()
    await userEvent.click(screen.getByRole('button', { name: 'Remove' }))

    // Assert
    expect(mockChangeAllocations.mock.calls[0][0].request.changes).toEqual([
      expect.objectContaining({ start: '2026-03-11' }),
    ])
  })

  it('ends the allocation from the new day when confirmed before the page has moved to it', async () => {
    // Arrange
    startJustBeforeMidnight(2026, 3, 10)
    mockAllocations = [allocation()]
    renderForm()

    // Act
    vi.setSystemTime(new Date(2026, 2, 11, 0, 0, 10))
    await userEvent.click(screen.getByRole('button', { name: 'Remove' }))

    // Assert
    expect(mockChangeAllocations.mock.calls[0][0].request.changes).toEqual([
      expect.objectContaining({ start: '2026-03-11' }),
    ])
  })

  it('still names the day the allocation ended when the removal is retried after midnight', async () => {
    // Arrange
    startJustBeforeMidnight(2026, 3, 10)
    mockAllocations = [allocation()]
    mockRemoveTeamMember.mockResolvedValue({
      error: refused(500, 'NullReferenceException'),
    })
    const shown =
      'Failed to remove team member. Their allocation to this team was ended from Mar 10, 2026.'
    renderForm()
    await userEvent.click(screen.getByRole('button', { name: 'Remove' }))
    await waitFor(() => expect(mockMessageError).toHaveBeenCalledWith(shown))

    // Act
    passMidnight()
    await userEvent.click(screen.getByRole('button', { name: 'Remove' }))

    // Assert
    await waitFor(() => expect(mockMessageError).toHaveBeenCalledTimes(2))
    expect(mockMessageError).toHaveBeenLastCalledWith(shown)
    expect(mockChangeAllocations).toHaveBeenCalledTimes(1)
    expect(
      screen.getByText(
        'Their allocation to this team was ended from Mar 10, 2026.',
      ),
    ).toBeInTheDocument()
  })

  it('ends the allocation before removing the member, while the caller is still one', async () => {
    mockAllocations = [allocation()]
    const calls: string[] = []
    mockChangeAllocations.mockImplementation(async () => {
      calls.push('end allocation')
      return { data: undefined }
    })
    mockRemoveTeamMember.mockImplementation(async () => {
      calls.push('remove member')
      return { data: undefined }
    })
    const onFormComplete = vi.fn()
    renderForm(onFormComplete)

    await userEvent.click(screen.getByRole('button', { name: 'Remove' }))

    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(calls).toEqual(['end allocation', 'remove member'])
  })

  it('leaves the member in place when their allocation cannot be ended', async () => {
    // Arrange
    mockAllocations = [allocation()]
    mockChangeAllocations.mockResolvedValue({
      error: refused(400, 'Only members of a team can change its allocations.'),
    })
    const onFormComplete = vi.fn()
    renderForm(onFormComplete)

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Remove' }))

    // Assert
    await waitFor(() =>
      expect(mockMessageError).toHaveBeenCalledWith(
        'Only members of a team can change its allocations.',
      ),
    )
    expect(mockRemoveTeamMember).not.toHaveBeenCalled()
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each([
    ['a 422', refused(422, 'The allocation change is invalid.')],
    ['a 500', refused(500, 'NullReferenceException')],
  ])(
    'says the allocation could not be ended, not that the removal failed: %s',
    async (_, error) => {
      // Arrange
      mockAllocations = [allocation()]
      mockChangeAllocations.mockResolvedValue({ error })
      const onFormComplete = vi.fn()
      renderForm(onFormComplete)

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Remove' }))

      // Assert
      await waitFor(() =>
        expect(mockMessageError).toHaveBeenCalledWith(
          'Could not end the allocation, so the member was not removed.',
        ),
      )
      expect(mockRemoveTeamMember).not.toHaveBeenCalled()
      expect(onFormComplete).not.toHaveBeenCalled()
    },
  )

  it.each([
    [
      "a 500 shows the form's message",
      refused(500, 'NullReferenceException'),
      'Failed to remove team member. Their allocation to this team was ended from Mar 10, 2026.',
    ],
    [
      'a 409 shows its detail',
      refused(409, 'The member was already removed.'),
      'The member was already removed. Their allocation to this team was ended from Mar 10, 2026.',
    ],
    [
      'a detail without a full stop gets one',
      refused(409, 'The member was already removed'),
      'The member was already removed. Their allocation to this team was ended from Mar 10, 2026.',
    ],
  ])(
    'says the allocation was ended when the removal then fails: %s',
    async (_, error, shown) => {
      // Arrange
      mockAllocations = [allocation()]
      mockRemoveTeamMember.mockResolvedValue({ error })
      const onFormComplete = vi.fn()
      renderForm(onFormComplete)

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Remove' }))

      // Assert
      await waitFor(() => expect(mockMessageError).toHaveBeenCalledWith(shown))
      expect(mockChangeAllocations).toHaveBeenCalledTimes(1)
      expect(mockMessageSuccess).not.toHaveBeenCalled()
      expect(onFormComplete).not.toHaveBeenCalled()
      expect(
        screen.getByText(
          'Their allocation to this team was ended from Mar 10, 2026.',
        ),
      ).toBeInTheDocument()
      expect(screen.queryByText(endAllocationLabel)).not.toBeInTheDocument()
    },
  )

  it('retries only the removal once the allocation has ended', async () => {
    // Arrange
    mockAllocations = [allocation()]
    mockRemoveTeamMember
      .mockResolvedValueOnce({ error: refused(500, 'NullReferenceException') })
      .mockResolvedValueOnce({ data: undefined })
    const onFormComplete = vi.fn()
    renderForm(onFormComplete)
    await userEvent.click(screen.getByRole('button', { name: 'Remove' }))
    await waitFor(() => expect(mockMessageError).toHaveBeenCalled())

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Remove' }))

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(mockChangeAllocations).toHaveBeenCalledTimes(1)
    expect(mockRemoveTeamMember).toHaveBeenCalledTimes(2)
    expect(mockMessageSuccess).toHaveBeenCalledWith(
      'Ada Lovelace removed from team.',
    )
  })

  it.each([
    [
      'a 409 shows its detail',
      refused(409, 'The member was already removed.'),
      'The member was already removed.',
    ],
    [
      "a 500 shows the form's message",
      refused(500, 'NullReferenceException'),
      'Failed to remove team member.',
    ],
  ])(
    'stays open instead of claiming success when the removal fails: %s',
    async (_, error, shown) => {
      // Arrange
      mockRemoveTeamMember.mockResolvedValue({ error })
      const onFormComplete = vi.fn()
      renderForm(onFormComplete)

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Remove' }))

      // Assert
      await waitFor(() => expect(mockMessageError).toHaveBeenCalledWith(shown))
      expect(mockMessageSuccess).not.toHaveBeenCalled()
      expect(onFormComplete).not.toHaveBeenCalled()
    },
  )

  it('leaves the allocation in place when the option is turned off', async () => {
    mockAllocations = [allocation()]
    const onFormComplete = vi.fn()
    renderForm(onFormComplete)

    await userEvent.click(screen.getByText(endAllocationLabel))
    await userEvent.click(screen.getByRole('button', { name: 'Remove' }))

    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(mockChangeAllocations).not.toHaveBeenCalled()
  })

  it('does not offer to end an allocation that has already ended or cannot be managed', () => {
    mockAllocations = [
      allocation({ end: asCalendarDate('2020-12-31') }),
      allocation({ id: 'allocation-2', canManage: false }),
    ]
    renderForm()

    expect(screen.queryByText(endAllocationLabel)).not.toBeInTheDocument()
  })

  it('does not read allocations when capacity management is off', () => {
    mockCapacityEnabled = false
    mockAllocations = [allocation()]
    renderForm()

    expect(screen.queryByText(endAllocationLabel)).not.toBeInTheDocument()
  })
})
