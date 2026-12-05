import type { Mock } from 'vitest'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-fetch'
import {
  PokerSessionDetailsDto,
  PokerSessionMemberDto,
} from '@/src/services/api/wayd.schemas'
import SessionMembershipBar from './session-membership-bar'
import {
  useJoinPokerSessionMutation,
  useSetPokerSessionVotingMutation,
} from '@/src/store/features/planning/poker-sessions-api'
import { asInstant } from '@/src/utils/instant'

vi.mock('@/src/store/features/planning/poker-sessions-api', () => ({
  useJoinPokerSessionMutation: vi.fn(),
  useSetPokerSessionVotingMutation: vi.fn(),
}))

vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ success: vi.fn(), error: vi.fn() }),
}))

const session = { id: 'session-1', key: 7 } as PokerSessionDetailsDto

const member = (isVoting: boolean): PokerSessionMemberDto => ({
  employee: { id: 'employee-1', key: 1, name: 'Avery Chen' },
  isVoting,
  joinedOn: asInstant('2026-01-15T10:00:00Z'),
})

describe('SessionMembershipBar', () => {
  const mockJoin = vi.fn().mockResolvedValue({})
  const mockSetVoting = vi.fn().mockResolvedValue({})

  beforeEach(() => {
    vi.clearAllMocks()
    ;(useJoinPokerSessionMutation as Mock).mockReturnValue([
      mockJoin,
      { isLoading: false },
    ])
    ;(useSetPokerSessionVotingMutation as Mock).mockReturnValue([
      mockSetVoting,
      { isLoading: false },
    ])
  })

  it('joins on opening', async () => {
    render(
      <SessionMembershipBar session={session} member={undefined} canJoin />,
    )

    await waitFor(() =>
      expect(mockJoin).toHaveBeenCalledWith({ id: 'session-1', key: 7 }),
    )
  })

  it('does not join a member again', () => {
    render(
      <SessionMembershipBar session={session} member={member(false)} canJoin />,
    )

    expect(mockJoin).not.toHaveBeenCalled()
  })

  it('offers to join after a failed join, without retrying on its own', async () => {
    mockJoin.mockResolvedValueOnce({
      error: {
        kind: 'api-response',
        status: 500,
        url: '/api/planning/poker-sessions/session-1/members',
        headers: {},
      } satisfies ApiResponseError,
    })
    const { rerender } = render(
      <SessionMembershipBar session={session} member={undefined} canJoin />,
    )
    await waitFor(() => expect(mockJoin).toHaveBeenCalledTimes(1))

    rerender(
      <SessionMembershipBar session={session} member={undefined} canJoin />,
    )

    expect(mockJoin).toHaveBeenCalledTimes(1)
    await userEvent.click(screen.getByRole('button', { name: 'Join Session' }))
    expect(mockJoin).toHaveBeenCalledTimes(2)
  })

  it('shows whether the member is voting', () => {
    render(
      <SessionMembershipBar session={session} member={member(true)} canJoin />,
    )

    expect(screen.getByRole('switch', { name: 'Voting' })).toBeChecked()
  })

  it('turns voting off', async () => {
    render(
      <SessionMembershipBar session={session} member={member(true)} canJoin />,
    )

    await userEvent.click(screen.getByRole('switch', { name: 'Voting' }))

    expect(mockSetVoting).toHaveBeenCalledWith({
      id: 'session-1',
      key: 7,
      isVoting: false,
    })
  })

  it('explains why an account without an employee cannot join', () => {
    render(
      <SessionMembershipBar
        session={session}
        member={undefined}
        canJoin={false}
      />,
    )

    expect(screen.getByText(/not linked to an employee/)).toBeInTheDocument()
    expect(mockJoin).not.toHaveBeenCalled()
  })
})
