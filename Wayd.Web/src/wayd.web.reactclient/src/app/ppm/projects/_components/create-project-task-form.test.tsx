import { render } from '@testing-library/react'
import type { ApiResponseError } from '@/src/services/api-fetch'
import type { UseModalFormOptions } from '@/src/hooks'
import { formErrorFeedback } from '@/src/utils'
import CreateProjectTaskForm from './create-project-task-form'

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
// The select loads its own options; these tests submit values directly.
vi.mock(import('./project-deliverable-select'), () => ({
  default: (() =>
    null) as unknown as typeof import('./project-deliverable-select').default,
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
  import('@/src/store/features/ppm/projects-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetProjectPlanTreeQuery: (() => ({
      data: undefined,
    })) as unknown as typeof import('@/src/store/features/ppm/projects-api').useGetProjectPlanTreeQuery,
  }),
)

const mockCreate = vi.fn()
vi.mock(
  import('@/src/store/features/ppm/project-tasks-api'),
  async (importOriginal) => {
    type Api = typeof import('@/src/store/features/ppm/project-tasks-api')
    const empty = () => ({ data: [] })
    return {
      ...(await importOriginal()),
      useCreateProjectTaskMutation: (() => [
        mockCreate,
      ]) as unknown as Api['useCreateProjectTaskMutation'],
      useGetTaskPriorityOptionsQuery:
        empty as unknown as Api['useGetTaskPriorityOptionsQuery'],
      useGetTaskTypeOptionsQuery:
        empty as unknown as Api['useGetTaskTypeOptionsQuery'],
      useGetParentTaskOptionsQuery:
        empty as unknown as Api['useGetParentTaskOptionsQuery'],
      useGetTaskStatusOptionsQuery:
        empty as unknown as Api['useGetTaskStatusOptionsQuery'],
    }
  },
)

type Values = Parameters<
  UseModalFormOptions<Record<string, unknown>>['onSubmit']
>[0]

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

const values = { name: 'Draft the charter', type: 1, status: 1 }

const submit = () => {
  render(
    <CreateProjectTaskForm
      projectIdOrKey="APOLLO"
      projectId="p-1"
      onFormComplete={vi.fn()}
      onFormCancel={vi.fn()}
    />,
  )
  const { onSubmit } = captured.options!
  return onSubmit(values, {} as Parameters<typeof onSubmit>[1])
}

describe('CreateProjectTaskForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    captured.options = undefined
  })

  it('creates the task and names its key', async () => {
    // Arrange
    mockCreate.mockResolvedValue({ data: { id: 't-1', key: 'APOLLO-7' } })

    // Act
    const result = await submit()

    // Assert
    expect(result).toBe(true)
    expect(mockCreate).toHaveBeenCalledWith(
      expect.objectContaining({
        projectIdOrKey: 'APOLLO',
        request: expect.objectContaining({ name: 'Draft the charter' }),
      }),
    )
    expect(mockSuccess).toHaveBeenCalledWith(
      'Task created successfully. Task key: APOLLO-7',
    )
  })

  it('throws what the mutation failed with, leaving the message to the hook', async () => {
    // Arrange
    const invalid: ApiResponseError = {
      kind: 'api-response',
      status: 422,
      url: '/api/ppm/projects/APOLLO/tasks',
      headers: {},
      errors: { PlannedEnd: ['The end must be after the start.'] },
    }
    mockCreate.mockResolvedValue({ error: invalid })

    // Act
    const result = submit()

    // Assert
    await expect(result).rejects.toBe(invalid)
    expect(mockError).not.toHaveBeenCalled()
    expect(mockSuccess).not.toHaveBeenCalled()
  })

  it("places a planned date's error on the range picker", () => {
    // Arrange
    render(
      <CreateProjectTaskForm
        projectIdOrKey="APOLLO"
        projectId="p-1"
        onFormComplete={vi.fn()}
        onFormCancel={vi.fn()}
      />,
    )
    const invalid: ApiResponseError = {
      kind: 'api-response',
      status: 422,
      url: '/api/ppm/projects/APOLLO/tasks',
      headers: {},
      errors: { PlannedEnd: ['The end must be after the start.'] },
    }

    // Act
    const { fields } = formErrorFeedback(invalid, 'Failed.', {
      fieldFor: captured.options!.fieldFor,
    })

    // Assert
    expect(fields).toEqual([
      expect.objectContaining({
        name: 'plannedRange',
        errors: ['The end must be after the start.'],
      }),
    ])
  })
})
