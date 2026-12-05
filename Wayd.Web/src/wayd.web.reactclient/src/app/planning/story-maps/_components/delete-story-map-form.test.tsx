import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-fetch'
import DeleteStoryMapForm from './delete-story-map-form'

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
  import('@/src/store/features/planning/story-maps-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useDeleteStoryMapMutation: (() => [
      mockDelete,
    ]) as unknown as typeof import('@/src/store/features/planning/story-maps-api').useDeleteStoryMapMutation,
  }),
)

const storyMap = { id: 'map-1', key: 7, name: 'Checkout journey' }

const refused = (status: number, detail: string): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/planning/story-maps/map-1',
  headers: {},
  detail,
})

const renderForm = () => {
  const onFormComplete = vi.fn()
  render(
    <DeleteStoryMapForm
      storyMap={storyMap}
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )
  return { onFormComplete }
}

const confirm = () =>
  userEvent.click(screen.getByRole('button', { name: 'Delete' }))

describe('DeleteStoryMapForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('deletes the story map and completes', async () => {
    // Arrange
    mockDelete.mockResolvedValue({ data: null })
    const { onFormComplete } = renderForm()

    // Act
    await confirm()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalledTimes(1))
    expect(mockDelete).toHaveBeenCalledWith({ id: 'map-1' })
    expect(mockSuccess).toHaveBeenCalledWith('Successfully deleted story map.')
  })

  it.each([
    [
      'a 400 shows its detail',
      refused(400, 'Only an archived story map can be deleted.'),
      'Only an archived story map can be deleted.',
    ],
    [
      "a 500 shows the form's message",
      refused(500, 'DbUpdateException'),
      'An unexpected error occurred while deleting the story map.',
    ],
  ])('stays open when the delete fails: %s', async (_, error, shown) => {
    // Arrange
    mockDelete.mockResolvedValue({ error })
    const { onFormComplete } = renderForm()

    // Act
    await confirm()

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockSuccess).not.toHaveBeenCalled()
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
