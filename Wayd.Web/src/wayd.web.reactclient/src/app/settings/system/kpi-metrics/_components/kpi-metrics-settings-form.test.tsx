import { act, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { KpiMetricsSettingsDto } from '@/src/services/api/wayd.schemas'
import KpiMetricsSettingsForm, {
  KpiMetricsSettingsFormProps,
} from './kpi-metrics-settings-form'

const mockUpdate = vi.fn()
const mockSuccess = vi.fn()
const mockError = vi.fn()

vi.mock('@/src/store/features/admin/system-settings-api', () => ({
  useUpdateKpiMetricsSettingsMutation: () => [mockUpdate, { isLoading: false }],
}))

vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ success: mockSuccess, error: mockError }),
}))

const settings: KpiMetricsSettingsDto = { settleDays: 14 }

const renderForm = (overrides: Partial<KpiMetricsSettingsFormProps> = {}) =>
  render(
    <KpiMetricsSettingsForm
      settings={settings}
      isLoading={false}
      canUpdate={true}
      {...overrides}
    />,
  )

const settleDaysInput = () =>
  screen.getByRole('spinbutton', { name: 'Settle period (days)' })

describe('KpiMetricsSettingsForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('shows the saved value', () => {
    // Arrange / Act
    renderForm()

    // Assert
    expect(settleDaysInput()).toHaveValue('14')
  })

  it('keeps Save disabled until the value changes', () => {
    // Arrange / Act
    renderForm()

    // Assert
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
  })

  it('saves the edited value', async () => {
    // Arrange
    mockUpdate.mockResolvedValue({ data: undefined })
    renderForm()

    // Act
    fireEvent.change(settleDaysInput(), { target: { value: '21' } })
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Save' }))
    })

    // Assert
    await waitFor(() =>
      expect(mockUpdate).toHaveBeenCalledWith({ settleDays: 21 }),
    )
    expect(mockSuccess).toHaveBeenCalledWith('KPI metrics settings saved.')
  })

  it('reports a validation rejection as one', async () => {
    // Arrange
    mockUpdate.mockResolvedValue({
      error: {
        status: 422,
        errors: { SettleDays: ["'Settle Days' must be between 2 and 90."] },
      },
    })
    renderForm()

    // Act
    fireEvent.change(settleDaysInput(), { target: { value: '21' } })
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Save' }))
    })

    // Assert
    await waitFor(() =>
      expect(mockError).toHaveBeenCalledWith(
        'Correct the validation error(s) to continue.',
      ),
    )
    expect(mockSuccess).not.toHaveBeenCalled()
  })

  it('is read-only without the update permission', () => {
    // Arrange / Act
    renderForm({ canUpdate: false })

    // Assert
    expect(
      screen.queryByRole('button', { name: 'Save' }),
    ).not.toBeInTheDocument()
    expect(settleDaysInput()).toBeDisabled()
  })
})
