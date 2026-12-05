import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-fetch'
import type { RoadmapDetailsDto } from '@/src/services/api/wayd.schemas'
import DeleteRoadmapForm from './delete-roadmap-form'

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
    useDeleteRoadmapMutation: (() => [
      mockDelete,
    ]) as unknown as typeof import('@/src/store/features/planning/roadmaps-api').useDeleteRoadmapMutation,
  }),
)

// Only the fields the form shows and sends.
const roadmap = {
  id: 'roadmap-1',
  key: 12,
  name: 'Platform 2027',
} as unknown as RoadmapDetailsDto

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
  url: '/api/planning/roadmaps/roadmap-1',
  headers: {},
  detail,
})

const renderForm = () => {
  const onFormComplete = vi.fn()
  render(
    <DeleteRoadmapForm
      roadmap={roadmap}
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )
  return { onFormComplete }
}

const confirm = () =>
  userEvent.click(screen.getByRole('button', { name: 'Delete' }))

describe('DeleteRoadmapForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('deletes the roadmap and completes', async () => {
    // Arrange
    mockDelete.mockReturnValue(settled({ data: null }))
    const { onFormComplete } = renderForm()

    // Act
    await confirm()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalledTimes(1))
    expect(mockDelete).toHaveBeenCalledWith('roadmap-1')
    expect(mockSuccess).toHaveBeenCalledWith('Successfully deleted Roadmap.')
  })

  it.each([
    [
      'a 409 shows its detail',
      refused(409, 'The roadmap has child roadmaps.'),
      'The roadmap has child roadmaps.',
    ],
    [
      "a 500 shows the form's message",
      refused(500, 'DbUpdateException'),
      'An unexpected error occurred while deleting the roadmap.',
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
