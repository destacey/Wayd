import { act, fireEvent, render, screen, waitFor } from '@testing-library/react'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import { ProductTagSettingsDto } from '@/src/services/api/wayd.schemas'
import ProductTagSettingsForm, {
  ProductTagSettingsFormProps,
} from './product-tag-settings-form'

const mockUpdate = vi.fn()
const mockSuccess = vi.fn()
const mockError = vi.fn()

vi.mock('@/src/store/features/admin/system-settings-api', () => ({
  useUpdateProductTagSettingsMutation: () => [mockUpdate, { isLoading: false }],
}))

vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ success: mockSuccess, error: mockError }),
}))

const settings: ProductTagSettingsDto = { allowsFreeTags: false }

const renderForm = (overrides: Partial<ProductTagSettingsFormProps> = {}) =>
  render(
    <ProductTagSettingsForm
      settings={settings}
      isLoading={false}
      canUpdate={true}
      {...overrides}
    />,
  )

const freeTagsSwitch = () =>
  screen.getByRole('switch', { name: 'Allow free tags on products' })

describe('ProductTagSettingsForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('shows the saved value', () => {
    // Arrange / Act
    renderForm({ settings: { allowsFreeTags: true } })

    // Assert
    expect(freeTagsSwitch()).toBeChecked()
  })

  it('keeps Save disabled until the value changes', () => {
    // Arrange / Act
    renderForm()

    // Assert
    expect(screen.getByRole('button', { name: 'Save' })).toBeDisabled()
  })

  it('saves free tags turned on', async () => {
    // Arrange
    mockUpdate.mockReturnValue({ unwrap: () => Promise.resolve(undefined) })
    renderForm()

    // Act
    fireEvent.click(freeTagsSwitch())
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Save' }))
    })

    // Assert
    await waitFor(() =>
      expect(mockUpdate).toHaveBeenCalledWith({ allowsFreeTags: true }),
    )
    expect(mockSuccess).toHaveBeenCalled()
  })

  const saveTurnedOn = async () => {
    fireEvent.click(freeTagsSwitch())
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Save' }))
    })
  }

  it.each(
    failedSubmits('An error occurred while saving the product tag settings.'),
  )('reports a failed save: %s', async (_, error, shown) => {
    // Arrange
    mockUpdate.mockReturnValue({ unwrap: () => Promise.reject(error) })
    renderForm()

    // Act
    await saveTurnedOn()

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(mockSuccess).not.toHaveBeenCalled()
  })

  it('marks the switch for a 422 naming it', async () => {
    // Arrange
    mockUpdate.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { AllowsFreeTags: ['Free tags cannot be turned on yet.'] },
          }),
        ),
    })
    renderForm()

    // Act
    await saveTurnedOn()

    // Assert
    expect(
      await screen.findByText('Free tags cannot be turned on yet.'),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
  })

  it("shows a 422's messages when it names no field the form has", async () => {
    // Arrange
    mockUpdate.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { Section: ['The settings section is unknown.'] },
          }),
        ),
    })
    renderForm()

    // Act
    await saveTurnedOn()

    // Assert
    await waitFor(() =>
      expect(mockError).toHaveBeenCalledWith(
        'The settings section is unknown.',
      ),
    )
  })

  it('is read-only without the update permission', () => {
    // Arrange / Act
    renderForm({ canUpdate: false })

    // Assert
    expect(
      screen.queryByRole('button', { name: 'Save' }),
    ).not.toBeInTheDocument()
    expect(freeTagsSwitch()).toBeDisabled()
  })
})
