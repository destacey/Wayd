import { act, render, waitFor } from '@testing-library/react'
import { refused } from '@/src/services/api-response-error-test-utils'
import type { RowReorderEvent } from '@/src/components/common/wayd-grid'
import type { IntakeChannelDto } from '@/src/services/api/wayd.schemas'
import IntakeChannelsPage from './page'

let mockChannels: {
  data?: IntakeChannelDto[]
  error?: unknown
  isFetching?: boolean
}
const mockError = vi.fn()
const mockReorder = vi.fn()
let mockOnRowReorder:
  ((event: RowReorderEvent<IntakeChannelDto>) => Promise<void>) | undefined

vi.mock(
  import('@/src/store/features/demand-management/demand-management-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetIntakeChannelsQuery: (() => ({
      isLoading: false,
      refetch: vi.fn(),
      ...mockChannels,
    })) as unknown as typeof import('@/src/store/features/demand-management/demand-management-api').useGetIntakeChannelsQuery,
    useReorderIntakeChannelsMutation: (() => [
      mockReorder,
    ]) as unknown as typeof import('@/src/store/features/demand-management/demand-management-api').useReorderIntakeChannelsMutation,
  }),
)

// Only the toast the page shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    error: mockError,
    success: vi.fn(),
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// The grid has its own suite; this keeps the reorder handler the page gives it.
vi.mock(
  import('@/src/components/common/wayd-grid'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    WaydGrid: ((props: { onRowReorder?: typeof mockOnRowReorder }) => {
      mockOnRowReorder = props.onRowReorder
      return null
    }) as unknown as typeof import('@/src/components/common/wayd-grid').WaydGrid,
  }),
)

// The actions and their dialogs have their own suites.
vi.mock(import('./_components'), async (importOriginal) => ({
  ...(await importOriginal()),
  useIntakeChannelActions: (() => ({
    getActionItems: () => [],
    dialogs: null,
  })) as unknown as typeof import('./_components').useIntakeChannelActions,
}))

vi.mock(import('@/src/components/hoc'), async (importOriginal) => ({
  ...(await importOriginal()),
  authorizePage: ((Component: unknown) =>
    Component) as unknown as typeof import('@/src/components/hoc').authorizePage,
  requireFeatureFlag: ((Component: unknown) =>
    Component) as unknown as typeof import('@/src/components/hoc').requireFeatureFlag,
}))

vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  useDocumentTitle: vi.fn(),
}))

const channel = (id: string) =>
  ({ id, name: id, order: 1, isActive: true }) as IntakeChannelDto

beforeEach(() => {
  vi.clearAllMocks()
  mockChannels = { data: [] }
  mockOnRowReorder = undefined
})

describe('IntakeChannelsPage', () => {
  it('says nothing when the channels load', () => {
    // Arrange / Act
    render(<IntakeChannelsPage />)

    // Assert
    expect(mockError).not.toHaveBeenCalled()
  })

  it.each([
    [
      'a 500 shows the fallback, not its detail',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'An error occurred while loading the channels',
    ],
    [
      'a network failure shows the fallback',
      new TypeError('Failed to fetch'),
      'An error occurred while loading the channels',
    ],
    [
      'a 400 shows its detail',
      refused({ status: 400, detail: 'The filter is not valid.' }),
      'The filter is not valid.',
    ],
  ])('%s', async (_case, error, toast) => {
    // Arrange
    mockChannels = { error }

    // Act
    render(<IntakeChannelsPage />)

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
    expect(mockError).toHaveBeenCalledTimes(1)
  })

  it.each([
    [
      'a 400 shows its detail',
      refused({
        status: 400,
        detail: 'The order must list every channel exactly once.',
      }),
      'The order must list every channel exactly once.',
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'An error occurred while reordering the channels',
    ],
  ])('says why a reorder failed: %s', async (_case, error, toast) => {
    // Arrange
    mockReorder.mockReturnValue({ unwrap: () => Promise.reject(error) })
    render(<IntakeChannelsPage />)

    // Act
    await act(() =>
      mockOnRowReorder!({
        orderedData: [channel('c-2'), channel('c-1')],
      } as RowReorderEvent<IntakeChannelDto>),
    )

    // Assert
    expect(mockReorder).toHaveBeenCalledWith({
      orderedChannelIds: ['c-2', 'c-1'],
    })
    expect(mockError).toHaveBeenCalledWith(toast)
    expect(mockError).toHaveBeenCalledTimes(1)
  })

  it('offers reordering on a list that has loaded', () => {
    // Arrange
    mockChannels = { data: [channel('c-1'), channel('c-2')] }

    // Act
    render(<IntakeChannelsPage />)

    // Assert
    expect(mockOnRowReorder).toBeDefined()
  })

  it.each([
    ['while the list reloads', { data: [channel('c-1')], isFetching: true }],
    [
      'after a reload failed',
      { data: [channel('c-1')], error: refused({ status: 500 }) },
    ],
  ])('offers no reordering %s', (_case, state) => {
    // Arrange
    mockChannels = state

    // Act
    render(<IntakeChannelsPage />)

    // Assert
    expect(mockOnRowReorder).toBeUndefined()
  })
})
