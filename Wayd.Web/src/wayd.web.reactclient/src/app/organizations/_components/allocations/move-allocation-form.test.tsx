import { act, render } from '@testing-library/react'
import type { FormInstance } from 'antd'
import dayjs from 'dayjs'
import MoveAllocationForm, { fieldForError } from './move-allocation-form'
import { asCalendarDate } from '@/src/utils/calendar-date'
import type { ApiResponseError } from '@/src/services/api-response-error'
import type { UseModalFormOptions } from '@/src/hooks'
import { formErrorFeedback } from '@/src/utils'

// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useMessage: (() => ({
      error: vi.fn(),
      success: vi.fn(),
    })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
  }),
)

let formInstance: FormInstance | undefined
let captured: UseModalFormOptions<Record<string, unknown>> | undefined

// The form instance is real — antd's Form binds to it, and a stub breaks on render.
vi.mock(import('@/src/hooks'), async () => {
  const { Form } = await vi.importActual<typeof import('antd')>('antd')
  return {
    useModalForm: <TValues,>(options: UseModalFormOptions<TValues>) => {
      captured = options as unknown as UseModalFormOptions<
        Record<string, unknown>
      >
      const [form] = Form.useForm()
      formInstance = form
      return {
        form,
        isOpen: true,
        isValid: true,
        isSaving: false,
        handleOk: vi.fn(),
        handleCancel: vi.fn(),
      }
    },
  }
})

// Option lists as data only; the rest of each query result is unused.
vi.mock(
  import('@/src/store/features/organizations/team-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetTeamOptionsQuery: (() => ({
      data: [],
    })) as unknown as typeof import('@/src/store/features/organizations/team-api').useGetTeamOptionsQuery,
  }),
)

// Roles as data only; the rest of the query result is unused.
vi.mock(
  import('@/src/store/features/organization/team-member-roles-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetTeamMemberRolesQuery: (() => ({
      data: [],
    })) as unknown as typeof import('@/src/store/features/organization/team-member-roles-api').useGetTeamMemberRolesQuery,
  }),
)

const mockMove = vi.fn()
// The mutation trigger only; its result state is unused.
vi.mock(
  import('@/src/store/features/organization/employee-allocations-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useMoveEmployeeAllocationMutation: (() => [
      mockMove,
    ]) as unknown as typeof import('@/src/store/features/organization/employee-allocations-api').useMoveEmployeeAllocationMutation,
  }),
)

const invalid: ApiResponseError = {
  kind: 'api-response',
  status: 422,
  url: '/api/organization/employees/employee-1/allocations/move',
  headers: {},
  errors: { FromTeamId: ['The employee has no allocation to this team.'] },
}

/** The End field's errors once the given values are validated. */
const endErrors = async (values: Record<string, unknown>) => {
  await act(async () => {
    formInstance!.setFieldsValue(values)
    await formInstance!.validateFields(['end']).catch(() => {})
  })
  return formInstance!.getFieldError('end')
}

const noEndError = 'Enter an end date for someone who is no longer active.'

const renderForm = (requireEnd?: boolean) =>
  render(
    <MoveAllocationForm
      employeeId="employee-1"
      allocations={[]}
      requireEnd={requireEnd}
      onFormComplete={() => {}}
      onFormCancel={() => {}}
    />,
  )

describe('fieldForError', () => {
  it('shows a source team or role error on the From field', () => {
    // Arrange / Act / Assert
    expect(fieldForError('fromTeamId')).toBe('from')
    expect(fieldForError('fromRoleId')).toBe('from')
  })

  it('leaves other errors to the default field names', () => {
    // Arrange / Act / Assert
    expect(fieldForError('toTeamId')).toBeUndefined()
  })
})

describe('MoveAllocationForm', () => {
  it('requires an end for someone who is no longer active', async () => {
    // Arrange
    renderForm(true)

    // Act
    const errors = await endErrors({
      start: dayjs(asCalendarDate('2027-02-01')),
    })

    // Assert
    expect(errors).toEqual([noEndError])
  })

  it('accepts no end for someone who is active', async () => {
    // Arrange
    renderForm()

    // Act
    const errors = await endErrors({
      start: dayjs(asCalendarDate('2027-02-01')),
    })

    // Assert
    expect(errors).toEqual([])
  })
})

describe('submitting', () => {
  it('throws what the mutation failed with, leaving the message to the hook', async () => {
    // Arrange
    mockMove.mockResolvedValue({ error: invalid })
    render(
      <MoveAllocationForm
        employeeId="employee-1"
        allocations={[
          {
            id: 'allocation-1',
            team: { id: 'team-1', key: 1, name: 'Cards', code: 'CARDS' },
            role: { id: 'role-1', key: 1, name: 'Engineer' },
            start: asCalendarDate('2027-01-01'),
            percent: 50,
            canManage: true,
          } as never,
        ]}
        onFormComplete={() => {}}
        onFormCancel={() => {}}
      />,
    )

    // Act
    const result = captured!.onSubmit(
      {
        from: 0,
        toTeamId: 'team-2',
        start: dayjs(asCalendarDate('2027-02-01')),
        percent: 50,
      },
      // The form never reads the form instance it is handed.
      {} as FormInstance,
    )

    // Assert
    await expect(result).rejects.toBe(invalid)
    expect(mockMove).toHaveBeenCalledWith(
      expect.objectContaining({
        request: expect.objectContaining({
          fromTeamId: 'team-1',
          fromRoleId: 'role-1',
        }),
      }),
    )
  })

  it('places a source team error on the From field', () => {
    // Arrange
    renderForm()

    // Act
    const { fields } = formErrorFeedback(invalid, 'Failed.', {
      fieldFor: captured!.fieldFor,
    })

    // Assert
    expect(fields).toEqual([
      expect.objectContaining({
        name: 'from',
        errors: ['The employee has no allocation to this team.'],
      }),
    ])
  })
})
