import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-fetch'
import { StrategicThemeDetailsDto } from '@/src/services/api/wayd.schemas'
import ChangeStrategicThemeStateForm, {
  StrategicThemeStateAction,
} from './change-strategic-theme-state-form'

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

type Api =
  typeof import('@/src/store/features/strategic-management/strategic-themes-api')

const mockActivate = vi.fn()
const mockArchive = vi.fn()
vi.mock(
  import('@/src/store/features/strategic-management/strategic-themes-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useActivateStrategicThemeMutation: (() => [
      mockActivate,
    ]) as unknown as Api['useActivateStrategicThemeMutation'],
    useArchiveStrategicThemeMutation: (() => [
      mockArchive,
    ]) as unknown as Api['useArchiveStrategicThemeMutation'],
  }),
)

const theme = {
  id: 'theme-1',
  key: 7,
  name: 'Grow the platform',
} as StrategicThemeDetailsDto

const renderForm = (stateAction: StrategicThemeStateAction) => {
  const onFormComplete = vi.fn()
  render(
    <ChangeStrategicThemeStateForm
      strategicTheme={theme}
      stateAction={stateAction}
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )
  return { onFormComplete }
}

describe('ChangeStrategicThemeStateForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it.each([
    [StrategicThemeStateAction.Activate, mockActivate, mockArchive],
    [StrategicThemeStateAction.Archive, mockArchive, mockActivate],
  ])(
    '%s calls only its own mutation and completes',
    async (action, called, notCalled) => {
      // Arrange
      called.mockResolvedValue({ data: null })
      const { onFormComplete } = renderForm(action)

      // Act
      await userEvent.click(screen.getByRole('button', { name: action }))

      // Assert
      await waitFor(() => expect(onFormComplete).toHaveBeenCalledTimes(1))
      expect(called).toHaveBeenCalledWith({ id: 'theme-1', cacheKey: 7 })
      expect(notCalled).not.toHaveBeenCalled()
      expect(mockSuccess).toHaveBeenCalledWith(
        `Successfully ${action}d Strategic Theme.`,
      )
    },
  )

  it("shows a 409's detail when the theme is already in that state", async () => {
    // Arrange
    const conflict: ApiResponseError = {
      kind: 'api-response',
      status: 409,
      url: '/api/strategic-themes/theme-1/archive',
      headers: {},
      detail: 'The strategic theme is already archived.',
    }
    mockArchive.mockResolvedValue({ error: conflict })
    const { onFormComplete } = renderForm(StrategicThemeStateAction.Archive)

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Archive' }))

    // Assert
    await waitFor(() =>
      expect(mockError).toHaveBeenCalledWith(
        'The strategic theme is already archived.',
      ),
    )
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
