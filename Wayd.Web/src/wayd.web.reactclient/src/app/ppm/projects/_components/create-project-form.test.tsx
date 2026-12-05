import { render } from '@testing-library/react'
import type { ApiResponseError } from '@/src/services/api-fetch'
import type { UseModalFormOptions } from '@/src/hooks'
import { formErrorFeedback } from '@/src/utils'
import CreateProjectForm from './create-project-form'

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

// Every option list loads empty; this suite is about the submit.
const { noOptions } = vi.hoisted(() => ({ noOptions: () => ({ data: [] }) }))

vi.mock(
  import('@/src/store/features/organizations/employee-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetEmployeeOptionsQuery:
      noOptions as unknown as typeof import('@/src/store/features/organizations/employee-api').useGetEmployeeOptionsQuery,
  }),
)

vi.mock(
  import('@/src/store/features/strategic-management/strategic-themes-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetStrategicThemeOptionsQuery:
      noOptions as unknown as typeof import('@/src/store/features/strategic-management/strategic-themes-api').useGetStrategicThemeOptionsQuery,
  }),
)

vi.mock(
  import('@/src/store/features/ppm/expenditure-categories-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetExpenditureCategoryOptionsQuery:
      noOptions as unknown as typeof import('@/src/store/features/ppm/expenditure-categories-api').useGetExpenditureCategoryOptionsQuery,
  }),
)

vi.mock(
  import('@/src/store/features/ppm/project-lifecycles-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetProjectLifecyclesQuery:
      noOptions as unknown as typeof import('@/src/store/features/ppm/project-lifecycles-api').useGetProjectLifecyclesQuery,
    useGetProjectLifecycleQuery: (() => ({
      data: undefined,
    })) as unknown as typeof import('@/src/store/features/ppm/project-lifecycles-api').useGetProjectLifecycleQuery,
  }),
)

vi.mock(
  import('@/src/store/features/ppm/portfolios-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetPortfolioOptionsQuery:
      noOptions as unknown as typeof import('@/src/store/features/ppm/portfolios-api').useGetPortfolioOptionsQuery,
    useGetPortfolioProgramOptionsQuery:
      noOptions as unknown as typeof import('@/src/store/features/ppm/portfolios-api').useGetPortfolioProgramOptionsQuery,
  }),
)

const mockCreate = vi.fn()
vi.mock(
  import('@/src/store/features/ppm/projects-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useCreateProjectMutation: (() => [
      mockCreate,
    ]) as unknown as typeof import('@/src/store/features/ppm/projects-api').useCreateProjectMutation,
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
  url: '/api/ppm/projects',
  headers: {},
  errors: { End: ['The end must be after the start.'] },
}

const renderForm = () =>
  render(<CreateProjectForm onFormComplete={vi.fn()} onFormCancel={vi.fn()} />)

describe('CreateProjectForm', () => {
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
        key: 'APOLLO',
        name: 'Apollo',
        description: 'Moonshot',
        expenditureCategoryId: 1,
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
