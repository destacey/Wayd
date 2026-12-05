import { render } from '@testing-library/react'
import type { ApiResponseError } from '@/src/services/api-fetch'
import type { UseModalFormOptions } from '@/src/hooks'
import { formErrorFeedback } from '@/src/utils'
import CreateEstimationScaleForm from './create-estimation-scale-form'

const mockSuccess = vi.fn()
const mockError = vi.fn()
// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: mockSuccess,
    error: mockError,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

const mockCreate = vi.fn()
vi.mock(
  import('@/src/store/features/planning/estimation-scales-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useCreateEstimationScaleMutation: (() => [
      mockCreate,
    ]) as unknown as typeof import('@/src/store/features/planning/estimation-scales-api').useCreateEstimationScaleMutation,
  }),
)

type Values = Record<string, unknown>

// The hook's handling of a failed submit has its own suite; this one checks
// that the form hands the hook what the mutation failed with, and where a
// value's errors belong.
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

const invalid: ApiResponseError = {
  kind: 'api-response',
  status: 422,
  url: '/api/planning/estimation-scales',
  headers: {},
  errors: { 'Values[1].Value': ['The value must be 10 characters or fewer.'] },
}

const renderForm = () =>
  render(
    <CreateEstimationScaleForm
      onFormComplete={vi.fn()}
      onFormCancel={vi.fn()}
    />,
  )

describe('CreateEstimationScaleForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    captured.options = undefined
  })

  it('throws what the mutation failed with, leaving the message to the hook', async () => {
    // Arrange
    mockCreate.mockResolvedValue({ error: invalid })
    renderForm()
    const { onSubmit } = captured.options!

    // Act
    const result = onSubmit(
      {
        name: 'Fibonacci',
        values: [
          { value: '1', isEstimate: true },
          { value: 'eleven chars', isEstimate: true },
        ],
      },
      // The form never reads the form instance it is handed.
      {} as Parameters<typeof onSubmit>[1],
    )

    // Assert
    await expect(result).rejects.toBe(invalid)
    expect(mockError).not.toHaveBeenCalled()
    expect(mockSuccess).not.toHaveBeenCalled()
  })

  it("places a value's error on that row's input", () => {
    // Arrange
    renderForm()

    // Act
    const { fields } = formErrorFeedback(invalid, 'Failed.', {
      fieldFor: captured.options!.fieldFor,
    })

    // Assert
    expect(fields).toEqual([
      expect.objectContaining({
        name: ['values', 1, 'value'],
        errors: ['The value must be 10 characters or fewer.'],
      }),
    ])
  })
})
