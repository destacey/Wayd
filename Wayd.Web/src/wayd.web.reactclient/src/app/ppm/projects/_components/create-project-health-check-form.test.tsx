import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { startClockAt } from '@/src/hooks/use-today-test-utils'
import dayjs, { type Dayjs } from 'dayjs'
import type { ApiResponseError } from '@/src/services/api-fetch'
import type { UseModalFormOptions } from '@/src/hooks'
import { HealthStatus } from '@/src/services/api/wayd.schemas'
import CreateProjectHealthCheckForm from './create-project-health-check-form'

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

vi.mock(
  import('@/src/store/features/common/health-checks-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetHealthStatusesQuery: (() => ({
      data: [],
    })) as unknown as typeof import('@/src/store/features/common/health-checks-api').useGetHealthStatusesQuery,
  }),
)

type Values = { status: HealthStatus; expiration: Dayjs; note?: string }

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

const mockCreate = vi.fn()
vi.mock(
  import('@/src/store/features/ppm/project-health-checks-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useCreateProjectHealthCheckMutation: (() => [
      mockCreate,
    ]) as unknown as typeof import('@/src/store/features/ppm/project-health-checks-api').useCreateProjectHealthCheckMutation,
  }),
)

const values: Values = {
  status: HealthStatus.AtRisk,
  expiration: dayjs('2027-01-15T12:00:00Z'),
  note: 'Vendor slipped',
}

const submit = () => {
  render(
    <CreateProjectHealthCheckForm
      projectId="p-1"
      onFormCreate={vi.fn()}
      onFormCancel={vi.fn()}
    />,
  )
  const { onSubmit } = captured.options!
  return onSubmit(values, {} as Parameters<typeof onSubmit>[1])
}

describe('CreateProjectHealthCheckForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    captured.options = undefined
  })

  it('counts a preset from the day it is picked, not the day the page loaded', async () => {
    // Arrange
    startClockAt(new Date(2026, 2, 10, 12))
    render(
      <CreateProjectHealthCheckForm
        projectId="p-1"
        onFormCreate={vi.fn()}
        onFormCancel={vi.fn()}
      />,
    )

    // Act
    await userEvent.click(screen.getByLabelText('Expiration'))
    await userEvent.click(await screen.findByText('Tomorrow'))

    // Assert
    expect(screen.getByLabelText('Expiration')).toHaveValue('2026-03-11 23:59')
  })

  it('creates the health check for the project', async () => {
    // Arrange
    mockCreate.mockResolvedValue({ data: 'hc-1' })

    // Act
    const result = await submit()

    // Assert
    expect(result).toBe(true)
    expect(mockCreate).toHaveBeenCalledWith({
      projectId: 'p-1',
      request: {
        status: HealthStatus.AtRisk,
        expiration: '2027-01-15T12:00:00.000Z',
        note: 'Vendor slipped',
      },
    })
    expect(mockSuccess).toHaveBeenCalledWith('Health check created.')
  })

  it('throws what the mutation failed with, leaving the message to the hook', async () => {
    // Arrange
    const invalid: ApiResponseError = {
      kind: 'api-response',
      status: 422,
      url: '/api/ppm/projects/p-1/health-checks',
      headers: {},
      errors: { Expiration: ['The expiration must be in the future.'] },
    }
    mockCreate.mockResolvedValue({ error: invalid })

    // Act
    const result = submit()

    // Assert
    await expect(result).rejects.toBe(invalid)
    expect(mockError).not.toHaveBeenCalled()
    expect(mockSuccess).not.toHaveBeenCalled()
    expect(captured.options!.errorMessage).toBe(
      'An error occurred while creating the health check. Please try again.',
    )
  })
})
