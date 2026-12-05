import { render } from '@testing-library/react'
import dayjs from 'dayjs'
import type { ApiResponseError } from '@/src/services/api-fetch'
import type { UseModalFormOptions } from '@/src/hooks'
import { formErrorFeedback } from '@/src/utils'
import CreatePlanningIntervalForm from './create-planning-interval-form'

const mockSuccess = vi.fn()
const mockError = vi.fn()
// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: mockSuccess,
    error: mockError,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// The editor needs a browser layout jsdom lacks; this suite is about saving.
vi.mock(import('@/src/components/common/markdown'), async (importOriginal) => ({
  ...(await importOriginal()),
  MarkdownEditor: (() =>
    null) as unknown as typeof import('@/src/components/common/markdown').MarkdownEditor,
}))

const mockCreate = vi.fn()
vi.mock(
  import('@/src/store/features/planning/planning-interval-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useCreatePlanningIntervalMutation: (() => [
      mockCreate,
    ]) as unknown as typeof import('@/src/store/features/planning/planning-interval-api').useCreatePlanningIntervalMutation,
  }),
)

type Values = Record<string, unknown>

// The hook's handling of a failed submit has its own suite; this one checks
// that the form hands the hook what the mutation failed with, and where a
// date range's errors belong.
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
  url: '/api/planning/planning-intervals',
  headers: {},
  errors: { End: ['The end must be after the start.'] },
}

const renderForm = () =>
  render(
    <CreatePlanningIntervalForm
      onFormCreate={vi.fn()}
      onFormCancel={vi.fn()}
    />,
  )

describe('CreatePlanningIntervalForm', () => {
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
        name: 'PI 2027.1',
        dates: [dayjs('2027-01-04'), dayjs('2027-03-26')],
        iterationWeeks: 2,
        iterationPrefix: 'Sprint',
      },
      // The form never reads the form instance it is handed.
      {} as Parameters<typeof onSubmit>[1],
    )

    // Assert
    await expect(result).rejects.toBe(invalid)
    expect(mockError).not.toHaveBeenCalled()
    expect(mockSuccess).not.toHaveBeenCalled()
  })

  it("places a date's error on the range picker", () => {
    // Arrange
    renderForm()

    // Act
    const { fields } = formErrorFeedback(invalid, 'Failed.', {
      fieldFor: captured.options!.fieldFor,
    })

    // Assert
    expect(fields).toEqual([
      expect.objectContaining({
        name: 'dates',
        errors: ['The end must be after the start.'],
      }),
    ])
  })
})
