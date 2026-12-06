import { act, render, screen } from '@testing-library/react'
import type { ApiResponseError } from '@/src/services/api-response-error'
import type {
  WorkTypeLevelDto,
  WorkTypeTierDto,
} from '@/src/services/api/wayd.schemas'
import { WorkTypeTier } from '@/src/components/types'
import WorkTypeTierCard from './work-type-tier-card'

const mockSuccess = vi.fn()
const mockError = vi.fn()
// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: mockSuccess,
    error: mockError,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

const mockUpdateOrder = vi.fn()
vi.mock(
  import('@/src/store/features/work-management/work-type-level-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useUpdateWorkTypeLevelsOrderMutation: (() => [
      mockUpdateOrder,
    ]) as unknown as typeof import('@/src/store/features/work-management/work-type-level-api').useUpdateWorkTypeLevelsOrderMutation,
  }),
)

// jsdom has no layout, so no sensor can drive a drag. The real DndContext
// renders; its handlers are captured so a test can fire the drag end.
const mockDndRendered = vi.fn()
vi.mock(import('@dnd-kit/core'), async (importOriginal) => {
  const actual = await importOriginal()
  const CapturingDndContext = (props: any) => {
    mockDndRendered(props)
    return <actual.DndContext {...props} />
  }
  // A plain function stands in for the memoized component; nothing reads its memo fields.
  return {
    ...actual,
    DndContext: CapturingDndContext as unknown as typeof actual.DndContext,
  }
})

const dragEnd = async (activeId: number, overId: number) => {
  await act(async () => {
    // The latest render's handler, which closes over the current order.
    await mockDndRendered.mock.lastCall![0].onDragEnd({
      active: { id: activeId },
      over: { id: overId },
    })
  })
}

const problem = (status: number, detail?: string): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/work/work-type-levels/order',
  headers: {},
  detail,
})

const tier = {
  id: WorkTypeTier.Portfolio,
  name: 'Portfolio',
  description: 'Portfolio levels.',
} as WorkTypeTierDto

const level = (id: number, name: string, order: number) =>
  ({
    id,
    name,
    order,
    tier: { id: WorkTypeTier.Portfolio, name: 'Portfolio' },
  }) as WorkTypeLevelDto

const levels = [
  level(1, 'Epic', 1),
  level(2, 'Feature', 2),
  level(3, 'Theme', 3),
]

const shownOrder = () =>
  screen
    .getAllByText(/^(Epic|Feature|Theme)$/)
    .map((element) => element.textContent)

const renderCard = () =>
  render(
    <WorkTypeTierCard
      tier={tier}
      levels={levels}
      refreshLevels={vi.fn()}
      canCreateWorkTypeLevels={false}
      canUpdateWorkTypeLevels={false}
    />,
  )

describe('WorkTypeTierCard', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('saves the order a drag leaves and keeps it', async () => {
    // Arrange
    mockUpdateOrder.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    renderCard()

    // Act
    await dragEnd(1, 2)

    // Assert
    expect(mockUpdateOrder).toHaveBeenCalledWith({ levels: { 2: 1, 1: 2 } })
    expect(shownOrder()).toEqual(['Feature', 'Epic', 'Theme'])
    expect(mockError).not.toHaveBeenCalled()
  })

  it.each([
    [
      'a 400 shows its detail',
      problem(400, 'Only portfolio levels can be ordered.'),
      'Only portfolio levels can be ordered.',
    ],
    [
      "a 500 shows the card's message",
      problem(500, 'DbUpdateException'),
      'Failed to reorder the work type levels.',
    ],
    [
      "a network failure shows the card's message",
      new TypeError('Failed to fetch'),
      'Failed to reorder the work type levels.',
    ],
  ])(
    'puts back the order shown before a failed reorder: %s',
    async (_, error, shown) => {
      // Arrange
      mockUpdateOrder.mockReturnValue({ unwrap: () => Promise.reject(error) })
      renderCard()

      // Act
      await dragEnd(1, 2)

      // Assert
      expect(mockError).toHaveBeenCalledWith(shown)
      expect(shownOrder()).toEqual(['Epic', 'Feature', 'Theme'])
    },
  )

  it('keeps a later drag when an earlier reorder fails', async () => {
    // Arrange
    let rejectFirst!: (error: unknown) => void
    mockUpdateOrder
      .mockReturnValueOnce({
        unwrap: () =>
          new Promise((_, reject) => {
            rejectFirst = reject
          }),
      })
      .mockReturnValueOnce({ unwrap: () => Promise.resolve(null) })
    renderCard()
    // The first save stays pending while the second drag ends.
    await act(async () => {
      void mockDndRendered.mock.lastCall![0].onDragEnd({
        active: { id: 1 },
        over: { id: 2 },
      })
    })
    await dragEnd(3, 2)

    // Act
    await act(async () => rejectFirst(problem(500)))

    // Assert
    expect(shownOrder()).toEqual(['Theme', 'Feature', 'Epic'])
  })
})
