import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import { BusinessOrganizationParentPeriodDto } from '@/src/services/api/wayd.schemas'
import { asCalendarDate } from '@/src/utils/calendar-date'
import { ReactElement } from 'react'
import EndBusinessOrganizationForm from './end-business-organization-form'
import PlaceBusinessOrganizationForm from './place-business-organization-form'

const mockSuccess = vi.fn()
const mockError = vi.fn()
vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ success: mockSuccess, error: mockError }),
}))

vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({ hasPermissionClaim: () => true }),
}))

vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

vi.mock('../../_components', () => ({
  BusinessOrganizationTreeSelect: ({
    onChange,
    placing,
  }: {
    onChange?: (id: string) => void
    placing?: string
  }) => (
    <button type="button" onClick={() => onChange?.('wholesale')}>
      {`Pick a parent for ${placing}`}
    </button>
  ),
}))

const { mockMove, mockCorrect, mockEnd, mockCorrectEnd } = vi.hoisted(() => ({
  mockMove: vi.fn(),
  mockCorrect: vi.fn(),
  mockEnd: vi.fn(),
  mockCorrectEnd: vi.fn(),
}))
vi.mock(
  '@/src/store/features/organizations/business-organizations-api',
  () => ({
    useMoveBusinessOrganizationMutation: () => [mockMove],
    useCorrectBusinessOrganizationParentPeriodMutation: () => [mockCorrect],
    useEndBusinessOrganizationMutation: () => [mockEnd],
    useCorrectBusinessOrganizationEndMutation: () => [mockCorrectEnd],
  }),
)

const organization = { id: 'org-1', name: 'Stores' }

const period: BusinessOrganizationParentPeriodDto = {
  id: 'period-1',
  parent: { id: 'retail', key: 2, code: 'RETAIL', name: 'Retail' },
  start: asCalendarDate('2026-01-01'),
}

const show = async (form: ReactElement) => {
  await act(async () => {
    render(form)
  })
}

const chooseDate = async (label: string, date: string) => {
  const input = screen.getByRole('textbox', { name: label })
  await userEvent.clear(input)
  await userEvent.type(input, `${date}{Enter}`)
}

const click = (name: string) =>
  userEvent.click(screen.getByRole('button', { name }))

beforeEach(() => {
  vi.clearAllMocks()
  for (const mutation of [mockMove, mockCorrect, mockEnd, mockCorrectEnd])
    mutation.mockReturnValue({ unwrap: () => Promise.resolve(null) })
})

describe('PlaceBusinessOrganizationForm', () => {
  it('moves the organization beneath the new parent from the day', async () => {
    // Arrange
    const onFormComplete = vi.fn()
    await show(
      <PlaceBusinessOrganizationForm
        organization={organization}
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    )
    await chooseDate('Effective Date', '2027-04-01')
    await click('Pick a parent for org-1')

    // Act
    await click('Move')

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(mockMove).toHaveBeenCalledWith({
      id: 'org-1',
      request: { parentId: 'wholesale', effectiveOn: '2027-04-01' },
    })
    expect(mockCorrect).not.toHaveBeenCalled()
  })

  it('corrects the period it is given, starting from what was recorded', async () => {
    // Arrange
    const onFormComplete = vi.fn()
    await show(
      <PlaceBusinessOrganizationForm
        organization={organization}
        period={period}
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    )
    await chooseDate('Start Date', '2026-02-01')

    // Act
    await click('Correct')

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(mockCorrect).toHaveBeenCalledWith({
      id: 'org-1',
      periodId: 'period-1',
      request: { parentId: 'retail', start: '2026-02-01' },
    })
    expect(mockMove).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits(
      'An error occurred while correcting the parent period. Please try again.',
    ),
  )('stays open when refused: %s', async (_, error, shown) => {
    // Arrange
    mockCorrect.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const onFormComplete = vi.fn()
    await show(
      <PlaceBusinessOrganizationForm
        organization={organization}
        period={period}
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    )

    // Act
    await click('Correct')

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})

describe('EndBusinessOrganizationForm', () => {
  it('ends an organization that has no end', async () => {
    // Arrange
    await show(
      <EndBusinessOrganizationForm
        organization={organization}
        onFormComplete={vi.fn()}
        onFormCancel={vi.fn()}
      />,
    )
    await chooseDate('Last Day', '2027-03-31')

    // Act
    await click('End')

    // Assert
    await waitFor(() =>
      expect(mockEnd).toHaveBeenCalledWith({
        id: 'org-1',
        lastDay: '2027-03-31',
      }),
    )
    expect(mockCorrectEnd).not.toHaveBeenCalled()
  })

  it('corrects the last day of one that has an end', async () => {
    // Arrange
    await show(
      <EndBusinessOrganizationForm
        organization={{
          ...organization,
          endsOn: asCalendarDate('2027-03-31'),
        }}
        onFormComplete={vi.fn()}
        onFormCancel={vi.fn()}
      />,
    )
    await chooseDate('Last Day', '2027-06-30')

    // Act
    await click('Correct')

    // Assert
    await waitFor(() =>
      expect(mockCorrectEnd).toHaveBeenCalledWith({
        id: 'org-1',
        lastDay: '2027-06-30',
      }),
    )
    expect(mockEnd).not.toHaveBeenCalled()
  })
})
