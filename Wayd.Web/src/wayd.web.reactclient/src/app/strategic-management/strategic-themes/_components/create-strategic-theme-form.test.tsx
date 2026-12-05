import { render } from '@testing-library/react'
import type { ApiResponseError } from '@/src/services/api-fetch'
import type { UseModalFormOptions } from '@/src/hooks'
import CreateStrategicThemeForm from './create-strategic-theme-form'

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

const mockCreate = vi.fn()
vi.mock(
  import('@/src/store/features/strategic-management/strategic-themes-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useCreateStrategicThemeMutation: (() => [
      mockCreate,
    ]) as unknown as Api['useCreateStrategicThemeMutation'],
  }),
)

const values: Values = { name: 'Grow the platform', description: 'Why' }

const submit = () => {
  render(
    <CreateStrategicThemeForm
      onFormComplete={vi.fn()}
      onFormCancel={vi.fn()}
    />,
  )
  const { onSubmit } = captured.options!
  return onSubmit(values, {} as Parameters<typeof onSubmit>[1])
}

describe('CreateStrategicThemeForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    captured.options = undefined
  })

  it('creates the theme from the form values and reports its key', async () => {
    // Arrange
    mockCreate.mockResolvedValue({ data: { id: 'theme-1', key: 12 } })

    // Act
    const result = await submit()

    // Assert
    expect(result).toBe(true)
    expect(mockCreate).toHaveBeenCalledWith({
      name: 'Grow the platform',
      description: 'Why',
    })
    expect(mockSuccess).toHaveBeenCalledWith(
      'Strategic Theme created successfully. Strategic Theme key: 12',
    )
  })

  it('throws what the mutation failed with, leaving the message to the hook', async () => {
    // Arrange
    const invalid: ApiResponseError = {
      kind: 'api-response',
      status: 422,
      url: '/api/strategic-themes',
      headers: {},
      errors: { Name: ['A theme with this name already exists.'] },
    }
    mockCreate.mockResolvedValue({ error: invalid })

    // Act
    const result = submit()

    // Assert
    await expect(result).rejects.toBe(invalid)
    expect(mockError).not.toHaveBeenCalled()
    expect(mockSuccess).not.toHaveBeenCalled()
    expect(captured.options!.errorMessage).toBe(
      'An error occurred while creating the strategic theme. Please try again.',
    )
  })
})
