import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-fetch'
import { StrategicThemeDetailsDto } from '@/src/services/api/wayd.schemas'
import DeleteStrategicThemeForm from './delete-strategic-theme-form'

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
  import('@/src/store/features/strategic-management/strategic-themes-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useDeleteStrategicThemeMutation: (() => [
      mockDelete,
    ]) as unknown as typeof import('@/src/store/features/strategic-management/strategic-themes-api').useDeleteStrategicThemeMutation,
  }),
)

const theme = {
  id: 'theme-1',
  key: 7,
  name: 'Grow the platform',
} as StrategicThemeDetailsDto

const refused = (status: number, detail: string): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/strategic-themes/theme-1',
  headers: {},
  detail,
})

const FALLBACK =
  'An unexpected error occurred while deleting the strategic theme.'

const renderForm = () => {
  const onFormComplete = vi.fn()
  render(
    <DeleteStrategicThemeForm
      strategicTheme={theme}
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )
  return { onFormComplete }
}

describe('DeleteStrategicThemeForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('deletes the theme and completes', async () => {
    // Arrange
    mockDelete.mockResolvedValue({ data: null })
    const { onFormComplete } = renderForm()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Delete' }))

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalledTimes(1))
    expect(mockDelete).toHaveBeenCalledWith({
      strategicThemeId: 'theme-1',
      cacheKey: 7,
    })
    expect(mockSuccess).toHaveBeenCalledWith(
      'Successfully deleted Strategic Theme.',
    )
    expect(mockError).not.toHaveBeenCalled()
  })

  it("shows a 400's detail, the rule the delete broke", async () => {
    // Arrange
    mockDelete.mockResolvedValue({
      error: refused(400, 'A theme linked to a project cannot be deleted.'),
    })
    const { onFormComplete } = renderForm()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Delete' }))

    // Assert
    await waitFor(() =>
      expect(mockError).toHaveBeenCalledWith(
        'A theme linked to a project cannot be deleted.',
      ),
    )
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it("shows the form's message, not the detail, for a server error", async () => {
    // Arrange
    mockDelete.mockResolvedValue({
      error: refused(500, 'NullReferenceException at line 42'),
    })
    const { onFormComplete } = renderForm()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Delete' }))

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(FALLBACK))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
