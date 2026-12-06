import React from 'react'
import { render, screen, within, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import {
  IntakeRequestDetailsDto,
  IntakeRequestSubstanceDto,
} from '@/src/services/api/wayd.schemas'
import IntakeRequestParticipants from './intake-request-participants'

const mockError = vi.fn()

vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({ error: mockError, success: vi.fn() }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/components/contexts/messaging'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/components/contexts/messaging')
    >),
  }),
)

const mockRemove = vi.fn()
vi.mock(
  import('@/src/store/features/demand-management/demand-management-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useRemoveIntakeRequestParticipantMutation: () => [
        mockRemove,
        { isLoading: false },
      ],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/demand-management/demand-management-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/demand-management/demand-management-api')
    >),
  }),
)

const substance = {
  submittedBy: { id: 'e-2', key: 2, name: 'Blake Submitter' },
  participants: [
    {
      employee: { id: 'e-3', key: 3, name: 'Casey Participant' },
      addedBy: { id: 'e-1', key: 1, name: 'Avery Requester' },
      addedOn: new Date('2026-10-01T09:00:00Z'),
    },
  ],
} as unknown as IntakeRequestSubstanceDto

const request = (canRemoveParticipants: boolean) =>
  ({
    summary: {
      id: 'r-42',
      key: 42,
      requester: { id: 'e-1', key: 1, name: 'Avery Requester' },
    },
    substance,
    canRemoveParticipants,
  }) as unknown as IntakeRequestDetailsDto

describe('IntakeRequestParticipants', () => {
  beforeEach(() => {
    mockRemove.mockReset()
    mockError.mockClear()
  })

  it('lists the requester, a different submitter and the participants', () => {
    // Arrange / Act
    render(
      <IntakeRequestParticipants
        request={request(false)}
        substance={substance}
      />,
    )

    // Assert
    expect(screen.getByText('Requester')).toBeInTheDocument()
    expect(screen.getByText('Submitter')).toBeInTheDocument()
    expect(screen.getByText('Casey Participant')).toBeInTheDocument()
    expect(
      screen.getByText(/can read this request and reply to it/),
    ).toBeInTheDocument()
  })

  it('removes a participant after the reviewer confirms', async () => {
    // Arrange
    mockRemove.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    render(
      <IntakeRequestParticipants
        request={request(true)}
        substance={substance}
      />,
    )
    await userEvent.click(screen.getByRole('button', { name: 'Remove' }))

    // Act
    await userEvent.click(
      within(
        document.querySelector('.ant-popconfirm') as HTMLElement,
      ).getByRole('button', { name: 'Remove' }),
    )

    // Assert
    expect(mockRemove).toHaveBeenCalledWith({
      requestId: 'r-42',
      employeeId: 'e-3',
    })
  })

  it.each(failedSubmits('Failed to remove the participant.'))(
    'says why a remove failed: %s',
    async (_, error, shown) => {
      // Arrange
      mockRemove.mockReturnValue({ unwrap: () => Promise.reject(error) })
      render(
        <IntakeRequestParticipants
          request={request(true)}
          substance={substance}
        />,
      )

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Remove' }))
      await userEvent.click(
        within(
          document.querySelector('.ant-popconfirm') as HTMLElement,
        ).getByRole('button', { name: 'Remove' }),
      )

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockError).toHaveBeenCalledTimes(1)
    },
  )
})
