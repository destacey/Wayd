import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import MoveIntakeRequestButton from './move-intake-request-button'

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

const mockChangeStatus = vi.fn()
vi.mock(
  import('@/src/store/features/demand-management/demand-management-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetIntakeRequestStatusOptionsQuery: () => ({
        data: [
          {
            id: 's-review',
            name: 'In Review',
            category: 'Proposed',
            alias: 0,
            needsReason: false,
            needsSurvivingRequest: false,
          },
          {
            id: 's-waiting',
            name: 'Waiting on Requester',
            category: 'Proposed',
            alias: 2,
            needsReason: false,
            needsSurvivingRequest: false,
          },
          {
            id: 's-fulfilled',
            name: 'Fulfilled',
            category: 'Done',
            alias: 4,
            needsReason: false,
            needsSurvivingRequest: false,
          },
          {
            id: 's-declined',
            name: 'Declined',
            category: 'Removed',
            alias: 6,
            needsReason: true,
            needsSurvivingRequest: false,
          },
        ],
        isFetching: false,
      }),
      useChangeIntakeRequestStatusMutation: () => [
        mockChangeStatus,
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

const request = {
  summary: { id: 'r-42', status: { category: 'Active' } },
} as any

const pick = async (name: string) => {
  await userEvent.click(screen.getByRole('button', { name: /Move to/ }))
  await userEvent.click(await screen.findByText(name))
}

describe('MoveIntakeRequestButton', () => {
  beforeEach(() => {
    mockChangeStatus.mockReset()
    mockError.mockClear()
    mockChangeStatus.mockReturnValue({ unwrap: () => Promise.resolve() })
  })

  it('moves the request at once to a status that needs nothing more', async () => {
    // Arrange
    const onNeedsDetail = vi.fn()
    render(
      <MoveIntakeRequestButton
        request={request}
        onNeedsDetail={onNeedsDetail}
      />,
    )

    // Act
    await pick('In Review')

    // Assert
    expect(mockChangeStatus).toHaveBeenCalledWith({
      requestId: 'r-42',
      statusId: 's-review',
    })
    expect(onNeedsDetail).not.toHaveBeenCalled()
  })

  it('opens the status form on a status that needs a reason', async () => {
    // Arrange
    const onNeedsDetail = vi.fn()
    render(
      <MoveIntakeRequestButton
        request={request}
        onNeedsDetail={onNeedsDetail}
      />,
    )

    // Act
    await pick('Declined')

    // Assert
    expect(onNeedsDetail).toHaveBeenCalledWith('s-declined')
    expect(mockChangeStatus).not.toHaveBeenCalled()
  })

  it('opens the status form to warn before finishing a request whose deliverables are not met', async () => {
    // Arrange
    const onNeedsDetail = vi.fn()
    render(
      <MoveIntakeRequestButton
        request={{ ...request, deliverablesMet: false }}
        onNeedsDetail={onNeedsDetail}
      />,
    )

    // Act
    await pick('Fulfilled')

    // Assert
    expect(onNeedsDetail).toHaveBeenCalledWith('s-fulfilled')
    expect(mockChangeStatus).not.toHaveBeenCalled()
  })

  it('finishes a request at once when its deliverables are met', async () => {
    // Arrange
    const onNeedsDetail = vi.fn()
    render(
      <MoveIntakeRequestButton
        request={{ ...request, deliverablesMet: true }}
        onNeedsDetail={onNeedsDetail}
      />,
    )

    // Act
    await pick('Fulfilled')

    // Assert
    expect(mockChangeStatus).toHaveBeenCalledWith({
      requestId: 'r-42',
      statusId: 's-fulfilled',
    })
    expect(onNeedsDetail).not.toHaveBeenCalled()
  })

  it('opens the status form for Waiting on Requester, to ask the question', async () => {
    // Arrange
    const onNeedsDetail = vi.fn()
    render(
      <MoveIntakeRequestButton
        request={request}
        onNeedsDetail={onNeedsDetail}
      />,
    )

    // Act
    await pick('Waiting on Requester')

    // Assert
    expect(onNeedsDetail).toHaveBeenCalledWith('s-waiting')
    expect(mockChangeStatus).not.toHaveBeenCalled()
  })

  it.each([
    ...failedSubmits('Failed to change the status.'),
    [
      'a 422 shows its messages',
      refused({
        status: 422,
        errors: { StatusId: ['That status is retired.'] },
      }),
      'That status is retired.',
    ] as const,
  ])('says why a move failed: %s', async (_, error, shown) => {
    // Arrange
    mockChangeStatus.mockReturnValue({ unwrap: () => Promise.reject(error) })
    render(
      <MoveIntakeRequestButton request={request} onNeedsDetail={vi.fn()} />,
    )

    // Act
    await pick('In Review')

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(mockError).toHaveBeenCalledTimes(1)
  })
})
