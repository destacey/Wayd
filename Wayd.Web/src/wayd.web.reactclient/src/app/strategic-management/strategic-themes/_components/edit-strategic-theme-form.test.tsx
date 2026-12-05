import { render, waitFor } from '@testing-library/react'
import type { ApiResponseError } from '@/src/services/api-fetch'
import type { UseModalFormOptions } from '@/src/hooks'
import { StrategicThemeDetailsDto } from '@/src/services/api/wayd.schemas'
import EditStrategicThemeForm from './edit-strategic-theme-form'

const mockSuccess = vi.fn()
const mockError = vi.fn()
// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: mockSuccess,
    error: mockError,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// The editor renders nothing; these tests submit values directly.
vi.mock(import('@/src/components/common/markdown'), () => ({
  MarkdownEditor: (() =>
    null) as unknown as typeof import('@/src/components/common/markdown').MarkdownEditor,
}))

type Values = { name: string; description: string }

// The hook's handling of a failed submit has its own suite; this one checks that
// the form hands the hook what the mutation failed with instead of handling it.
const captured: { options?: UseModalFormOptions<Values> } = {}
vi.mock(import('@/src/hooks'), async (importOriginal) => {
  const { Form } = await vi.importActual<typeof import('antd')>('antd')
  return {
    ...(await importOriginal()),
    useModalForm: (<TValues,>(options: UseModalFormOptions<TValues>) => {
      captured.options = options as unknown as UseModalFormOptions<Values>
      const [form] = Form.useForm<TValues>()
      return {
        form,
        isOpen: true,
        isValid: true,
        isSaving: false,
        handleOk: vi.fn(),
        handleCancel: vi.fn(),
      }
    }) as unknown as typeof import('@/src/hooks').useModalForm,
  }
})

type Api =
  typeof import('@/src/store/features/strategic-management/strategic-themes-api')

const mockUpdate = vi.fn()
let mockQuery: { data?: StrategicThemeDetailsDto; error?: unknown } = {}
vi.mock(
  import('@/src/store/features/strategic-management/strategic-themes-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetStrategicThemeQuery: (() =>
      mockQuery) as unknown as Api['useGetStrategicThemeQuery'],
    useUpdateStrategicThemeMutation: (() => [
      mockUpdate,
    ]) as unknown as Api['useUpdateStrategicThemeMutation'],
  }),
)

const theme = {
  id: 'theme-1',
  key: 7,
  name: 'Grow the platform',
  description: 'Why',
} as StrategicThemeDetailsDto

const refused = (status: number, detail: string): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/strategic-themes/7',
  headers: {},
  detail,
})

const LOAD_FALLBACK =
  'An error occurred while loading the Strategic Theme. Please try again.'

const renderForm = () =>
  render(
    <EditStrategicThemeForm
      strategicThemeKey={7}
      onFormComplete={vi.fn()}
      onFormCancel={vi.fn()}
    />,
  )

const submit = () => {
  renderForm()
  const { onSubmit } = captured.options!
  return onSubmit(
    { name: 'Renamed', description: 'New why' },
    {} as Parameters<typeof onSubmit>[1],
  )
}

describe('EditStrategicThemeForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    captured.options = undefined
    mockQuery = { data: theme }
  })

  it('updates the loaded theme with the form values', async () => {
    // Arrange
    mockUpdate.mockResolvedValue({ data: null })

    // Act
    const result = await submit()

    // Assert
    expect(result).toBe(true)
    expect(mockUpdate).toHaveBeenCalledWith({
      request: { id: 'theme-1', name: 'Renamed', description: 'New why' },
      cacheKey: 7,
    })
    expect(mockSuccess).toHaveBeenCalledWith(
      'Strategic Theme updated successfully.',
    )
  })

  it('throws what the mutation failed with, leaving the message to the hook', async () => {
    // Arrange
    const brokenRule = refused(400, 'An archived theme cannot be renamed.')
    mockUpdate.mockResolvedValue({ error: brokenRule })

    // Act
    const result = submit()

    // Assert
    await expect(result).rejects.toBe(brokenRule)
    expect(mockError).not.toHaveBeenCalled()
    expect(mockSuccess).not.toHaveBeenCalled()
    expect(captured.options!.errorMessage).toBe(
      'An error occurred while updating the Strategic Theme. Please try again.',
    )
  })

  it.each([
    [
      400,
      'The theme cannot be edited right now.',
      'The theme cannot be edited right now.',
    ],
    [404, 'Strategic theme 7 was not found.', LOAD_FALLBACK],
  ])(
    'shows the right message when the theme fails to load with a %i',
    async (status, detail, shown) => {
      // Arrange
      mockQuery = { error: refused(status, detail) }

      // Act
      renderForm()

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockError).toHaveBeenCalledTimes(1)
    },
  )
})
