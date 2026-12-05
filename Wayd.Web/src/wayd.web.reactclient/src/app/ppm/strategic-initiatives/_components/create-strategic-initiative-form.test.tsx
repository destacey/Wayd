import { render } from '@testing-library/react'
import dayjs from 'dayjs'
import type { ApiResponseError } from '@/src/services/api-fetch'
import type { UseModalFormOptions } from '@/src/hooks'
import { formErrorFeedback } from '@/src/utils'
import CreateStrategicInitiativeForm from './create-strategic-initiative-form'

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
vi.mock(import('@/src/components/common/organizations'), () => ({
  EmployeeSelect: () => null,
}))

vi.mock(
  import('@/src/store/features/organizations/employee-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetEmployeeOptionsQuery: (() => ({
      data: [],
    })) as unknown as typeof import('@/src/store/features/organizations/employee-api').useGetEmployeeOptionsQuery,
  }),
)

vi.mock(
  import('@/src/store/features/ppm/portfolios-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetPortfolioOptionsQuery: (() => ({
      data: [],
    })) as unknown as typeof import('@/src/store/features/ppm/portfolios-api').useGetPortfolioOptionsQuery,
  }),
)

const mockCreate = vi.fn()
vi.mock(
  import('@/src/store/features/ppm/strategic-initiatives-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useCreateStrategicInitiativeMutation: (() => [
      mockCreate,
    ]) as unknown as typeof import('@/src/store/features/ppm/strategic-initiatives-api').useCreateStrategicInitiativeMutation,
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
  url: '/api/ppm/strategic-initiatives',
  headers: {},
  errors: { End: ['The end must be after the start.'] },
}

const renderForm = () =>
  render(
    <CreateStrategicInitiativeForm
      onFormComplete={vi.fn()}
      onFormCancel={vi.fn()}
    />,
  )

describe('CreateStrategicInitiativeForm', () => {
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
        portfolioId: 'pf-1',
        name: 'Enter Europe',
        description: 'Open two offices',
        dateRange: [dayjs('2027-01-04'), dayjs('2027-06-30')],
      },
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
        name: 'dateRange',
        errors: ['The end must be after the start.'],
      }),
    ])
  })
})
