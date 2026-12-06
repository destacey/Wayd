import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ApiResponseError } from '@/src/services/api-response-error'
import { asCalendarDate, type CalendarDate } from '@/src/utils/calendar-date'
import ActivateEmployeeForm from './activate-employee-form'

const mockMessageSuccess = vi.fn()
const mockMessageError = vi.fn()
vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ success: mockMessageSuccess, error: mockMessageError }),
}))

const mockHasPermissionClaim = vi.fn()
vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
}))

const mockActivate = vi.fn()
vi.mock('@/src/store/features/organizations/employee-api', () => ({
  useActivateEmployeeMutation: () => [mockActivate],
}))

const refusal = (detail: string): ApiResponseError => ({
  kind: 'api-response',
  status: 400,
  url: '/api/organization/employees/employee-1/activate',
  headers: {},
  detail,
})

const renderForm = async ({
  accessEndDate = null as CalendarDate | null,
  onFormSave = vi.fn(),
} = {}) =>
  act(async () =>
    render(
      <ActivateEmployeeForm
        employeeId="employee-1"
        employeeName="Ada Lovelace"
        accessEndDate={accessEndDate}
        onFormSave={onFormSave}
        onFormCancel={vi.fn()}
      />,
    ),
  )

const activateButton = () => screen.getByRole('button', { name: 'Activate' })
const accessEndDateInput = () =>
  screen.getByRole('textbox', { name: 'Access End Date' })

describe('ActivateEmployeeForm', () => {
  // Ant Design tells Form.useWatch about a change through a MessageChannel
  // message, which the global stub in vitest.setup.dom.ts never delivers, so
  // the form would never notice a typed date and Activate would stay disabled.
  const stubChannel = global.MessageChannel
  beforeAll(() => {
    global.MessageChannel = class {
      port1: { onmessage: ((event: unknown) => void) | null } = {
        onmessage: null,
      }
      port2 = {
        postMessage: () => setTimeout(() => this.port1.onmessage?.({})),
      }
    } as unknown as typeof MessageChannel
  })
  afterAll(() => {
    global.MessageChannel = stubChannel
  })

  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockReturnValue(true)
    mockActivate.mockResolvedValue({ data: null })
  })

  it('starts from an access end date still ahead and activates with it', async () => {
    // Arrange
    const user = userEvent.setup()
    const onFormSave = vi.fn()
    await renderForm({
      accessEndDate: asCalendarDate('2099-01-15'),
      onFormSave,
    })
    await waitFor(() => expect(activateButton()).toBeEnabled())

    // Act
    await user.click(activateButton())

    // Assert
    expect(mockActivate).toHaveBeenCalledWith({
      id: 'employee-1',
      accessEndDate: '2099-01-15',
    })
    expect(mockMessageSuccess).toHaveBeenCalledWith('Activated Ada Lovelace.')
    expect(onFormSave).toHaveBeenCalled()
  })

  it('asks for a later date when the access end date has passed', async () => {
    // Arrange — the access end job deactivated the employee on this date
    const user = userEvent.setup()
    await renderForm({ accessEndDate: asCalendarDate('2000-01-15') })
    expect(accessEndDateInput()).toHaveValue('')
    expect(activateButton()).toBeDisabled()

    // Act
    await userEvent.type(accessEndDateInput(), '2099-03-01{Enter}')
    await waitFor(() => expect(activateButton()).toBeEnabled())
    await user.click(activateButton())

    // Assert
    expect(mockActivate).toHaveBeenCalledWith({
      id: 'employee-1',
      accessEndDate: '2099-03-01',
    })
  })

  it('shows why activation was refused and stays open', async () => {
    // Arrange
    const user = userEvent.setup()
    const onFormSave = vi.fn()
    const detail = 'The access end date must be today or later.'
    mockActivate.mockResolvedValue({ error: refusal(detail) })
    await renderForm({
      accessEndDate: asCalendarDate('2099-01-15'),
      onFormSave,
    })
    await waitFor(() => expect(activateButton()).toBeEnabled())

    // Act
    await user.click(activateButton())

    // Assert
    expect(mockMessageError).toHaveBeenCalledWith(detail)
    expect(onFormSave).not.toHaveBeenCalled()
  })
})
