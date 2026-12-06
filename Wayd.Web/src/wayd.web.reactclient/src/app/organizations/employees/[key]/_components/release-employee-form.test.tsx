import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ApiResponseError } from '@/src/services/api-response-error'
import ReleaseEmployeeForm from './release-employee-form'

const mockMessageSuccess = vi.fn()
const mockMessageError = vi.fn()
vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ success: mockMessageSuccess, error: mockMessageError }),
}))

const mockHasPermissionClaim = vi.fn()
vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
}))

const mockRelease = vi.fn()
vi.mock('@/src/store/features/organizations/employee-api', () => ({
  useReleaseEmployeeMutation: () => [mockRelease],
}))

const refusal = (detail: string): ApiResponseError => ({
  kind: 'api-response',
  status: 400,
  url: '/api/organization/employees/employee-1/release',
  headers: {},
  detail,
})

const renderForm = async ({
  onFormSave = vi.fn(),
  onFormCancel = vi.fn(),
} = {}) =>
  act(async () =>
    render(
      <ReleaseEmployeeForm
        employeeId="employee-1"
        employeeName="Ada Lovelace"
        onFormSave={onFormSave}
        onFormCancel={onFormCancel}
      />,
    ),
  )

const chooseAccessEndDate = async (date: string) => {
  await userEvent.type(
    screen.getByRole('textbox', { name: 'Access End Date' }),
    `${date}{Enter}`,
  )
  await waitFor(() => expect(releaseButton()).toBeEnabled())
}

const releaseButton = () => screen.getByRole('button', { name: 'Release' })

describe('ReleaseEmployeeForm', () => {
  // Ant Design tells Form.useWatch about a change through a MessageChannel
  // message, which the global stub in vitest.setup.dom.ts never delivers, so
  // the form would never notice the date and Release would stay disabled.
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
    mockRelease.mockResolvedValue({ data: null })
  })

  it('offers no release until an access end date is chosen', async () => {
    // Arrange / Act
    await renderForm()

    // Assert
    expect(releaseButton()).toBeDisabled()
  })

  it('releases the employee with the access end date and confirms it', async () => {
    // Arrange
    const user = userEvent.setup()
    const onFormSave = vi.fn()
    await renderForm({ onFormSave })
    await chooseAccessEndDate('2099-01-15')

    // Act
    await user.click(releaseButton())

    // Assert
    expect(mockRelease).toHaveBeenCalledWith({
      id: 'employee-1',
      accessEndDate: '2099-01-15',
    })
    expect(mockMessageSuccess).toHaveBeenCalledWith(
      'Released Ada Lovelace to Wayd.',
    )
    expect(onFormSave).toHaveBeenCalled()
  })

  it('shows why the release was refused and stays open', async () => {
    // Arrange
    const user = userEvent.setup()
    const onFormSave = vi.fn()
    const detail = 'Ada Lovelace is not synced, so there is nothing to release.'
    mockRelease.mockResolvedValue({ error: refusal(detail) })
    await renderForm({ onFormSave })
    await chooseAccessEndDate('2099-01-15')

    // Act
    await user.click(releaseButton())

    // Assert
    expect(mockMessageError).toHaveBeenCalledWith(detail)
    expect(onFormSave).not.toHaveBeenCalled()
  })
})
