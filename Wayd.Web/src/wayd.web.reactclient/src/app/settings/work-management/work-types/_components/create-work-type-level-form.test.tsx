import { render } from '@testing-library/react'
import type { ApiResponseError } from '@/src/services/api-response-error'
import type { UseModalFormOptions } from '@/src/hooks'
import { formErrorFeedback } from '@/src/utils'
import CreateWorkTypeLevelForm from './create-work-type-level-form'

const mockSuccess = vi.fn()
const mockError = vi.fn()
// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: mockSuccess,
    error: mockError,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// The editor needs a browser layout jsdom lacks; this suite is about errors.
vi.mock(import('@/src/components/common/markdown'), async (importOriginal) => ({
  ...(await importOriginal()),
  MarkdownEditor: (() =>
    null) as unknown as typeof import('@/src/components/common/markdown').MarkdownEditor,
}))

interface FormValues {
  name: string
  description?: string
}

// The hook's handling of a failed submit has its own suite; this one checks
// that the form hands the hook what the mutation failed with, and the message
// and permission it gives.
const captured: { options?: UseModalFormOptions<FormValues> } = {}
vi.mock(import('@/src/hooks'), async (importOriginal) => {
  const { Form } = await vi.importActual<typeof import('antd')>('antd')
  return {
    ...(await importOriginal()),
    useModalForm: (<TValues,>(options: UseModalFormOptions<TValues>) => {
      captured.options = options as unknown as UseModalFormOptions<FormValues>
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

const mockCreate = vi.fn()
vi.mock(
  import('@/src/store/features/work-management/work-type-level-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useCreateWorkTypeLevelMutation: (() => [
      mockCreate,
    ]) as unknown as typeof import('@/src/store/features/work-management/work-type-level-api').useCreateWorkTypeLevelMutation,
  }),
)

const problem = (
  status: number,
  detail?: string,
  errors?: Record<string, string[]>,
): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/work/work-type-levels',
  headers: {},
  detail,
  errors,
})

const fallback =
  'An unexpected error occurred while creating the work type level.'

const submit = () =>
  captured.options!.onSubmit(
    { name: 'Initiative', description: '' },
    // The form never reads the form instance it is handed.
    {} as Parameters<UseModalFormOptions<FormValues>['onSubmit']>[1],
  )

describe('CreateWorkTypeLevelForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    captured.options = undefined
    render(
      <CreateWorkTypeLevelForm onFormSave={vi.fn()} onFormCancel={vi.fn()} />,
    )
  })

  it('creates the level and reports success', async () => {
    // Arrange
    mockCreate.mockResolvedValue({ data: 5 })

    // Act
    const result = await submit()

    // Assert
    expect(result).toBe(true)
    expect(mockCreate).toHaveBeenCalledWith({
      name: 'Initiative',
      description: '',
    })
    expect(mockSuccess).toHaveBeenCalledWith(
      'Successfully created work type level.',
    )
  })

  it.each([
    [
      '422',
      problem(422, 'One or more validation errors occurred.', {
        Name: ['A level named Initiative already exists.'],
      }),
    ],
    ['400', problem(400, 'Portfolio levels are limited to ten.')],
    ['500', problem(500, 'DbUpdateException')],
  ])('throws a %s to the hook without a toast of its own', async (_, error) => {
    // Arrange
    mockCreate.mockResolvedValue({ error })

    // Act
    const result = submit()

    // Assert
    await expect(result).rejects.toBe(error)
    expect(mockError).not.toHaveBeenCalled()
    expect(mockSuccess).not.toHaveBeenCalled()
  })

  it('gives the hook its message and the permission the API requires', () => {
    // Arrange / Act
    const { errorMessage, permission } = captured.options!

    // Assert
    expect(errorMessage).toBe(fallback)
    expect(permission).toBe('Permissions.WorkTypeLevels.Create')
  })

  it.each([
    [
      'a 422 marks the name',
      problem(422, 'One or more validation errors occurred.', {
        Name: ['A level named Initiative already exists.'],
      }),
      'Correct the validation error(s) to continue.',
      [
        expect.objectContaining({
          name: 'name',
          errors: ['A level named Initiative already exists.'],
        }),
      ],
    ],
    [
      'a 400 shows its detail',
      problem(400, 'Portfolio levels are limited to ten.'),
      'Portfolio levels are limited to ten.',
      [],
    ],
    [
      'a 409 shows its detail',
      problem(409, 'The levels changed while you were editing.'),
      'The levels changed while you were editing.',
      [],
    ],
    [
      "a 500 shows the form's message",
      problem(500, 'DbUpdateException'),
      fallback,
      [],
    ],
  ])('%s', (_, error, message, fields) => {
    // Arrange
    const { errorMessage, fieldFor } = captured.options!

    // Act
    const feedback = formErrorFeedback(error, errorMessage!, {
      fieldFor,
      fieldNames: ['name', 'description'],
    })

    // Assert
    expect(feedback.message).toBe(message)
    expect(feedback.fields).toEqual(fields)
  })
})
