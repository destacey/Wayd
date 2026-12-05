import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-fetch'
import DeleteRoadmapItemForm from './delete-roadmap-item-form'

const mockSuccess = vi.fn()
const mockError = vi.fn()
// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: mockSuccess,
    error: mockError,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

const mockDelete = vi.fn()
vi.mock(
  import('@/src/store/features/planning/roadmaps-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetRoadmapItemQuery: (() => ({
      data: { id: 'item-1', roadmapId: 'roadmap-1', name: 'Beta launch' },
      isLoading: false,
      error: undefined,
    })) as unknown as typeof import('@/src/store/features/planning/roadmaps-api').useGetRoadmapItemQuery,
    useDeleteRoadmapItemMutation: (() => [
      mockDelete,
    ]) as unknown as typeof import('@/src/store/features/planning/roadmaps-api').useDeleteRoadmapItemMutation,
  }),
)

/** A mutation call's result, as RTK Query returns it: awaitable or unwrappable. */
const settled = (outcome: { data: null } | { error: unknown }) => {
  const unwrap = () =>
    'error' in outcome
      ? Promise.reject(outcome.error)
      : Promise.resolve(outcome.data)
  return Object.assign(Promise.resolve(outcome), { unwrap })
}

const refused = (status: number, detail: string): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/planning/roadmaps/roadmap-1/items/item-1',
  headers: {},
  detail,
})

const renderForm = () => {
  const onFormComplete = vi.fn()
  render(
    <DeleteRoadmapItemForm
      roadmapId="roadmap-1"
      roadmapItemId="item-1"
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )
  return { onFormComplete }
}

const confirm = () =>
  userEvent.click(screen.getByRole('button', { name: 'Delete' }))

describe('DeleteRoadmapItemForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('deletes the item and completes', async () => {
    // Arrange
    mockDelete.mockReturnValue(settled({ data: null }))
    const { onFormComplete } = renderForm()

    // Act
    await confirm()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalledTimes(1))
    expect(mockDelete).toHaveBeenCalledWith({
      roadmapId: 'roadmap-1',
      itemId: 'item-1',
    })
    expect(mockSuccess).toHaveBeenCalledWith(
      'Successfully deleted Roadmap Item.',
    )
  })

  it.each([
    [
      'a 409 shows its detail',
      refused(409, 'The item was moved by someone else.'),
      'The item was moved by someone else.',
    ],
    [
      "a 500 shows the form's message",
      refused(500, 'DbUpdateException'),
      'An unexpected error occurred while deleting the roadmap item.',
    ],
  ])(
    'stays open instead of claiming success when the delete fails: %s',
    async (_, error, shown) => {
      // Arrange
      mockDelete.mockReturnValue(settled({ error }))
      const { onFormComplete } = renderForm()

      // Act
      await confirm()

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockSuccess).not.toHaveBeenCalled()
      expect(onFormComplete).not.toHaveBeenCalled()
    },
  )
})
