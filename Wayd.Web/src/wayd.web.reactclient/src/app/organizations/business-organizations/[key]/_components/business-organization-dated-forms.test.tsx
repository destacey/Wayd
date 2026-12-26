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
    asOwner,
    asAt,
  }: {
    onChange?: (id: string) => void
    placing?: string
    asOwner?: boolean
    asAt?: string
  }) => (
    <button type="button" onClick={() => onChange?.('wholesale')}>
      {asOwner
        ? `Pick who takes over on ${asAt}`
        : `Pick a parent for ${placing}`}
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

const click = async (name: string) =>
  userEvent.click(await screen.findByRole('button', { name }))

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
  // Ant Design tells Form.useWatch about a change through a MessageChannel
  // message, which the global stub in vitest.setup.dom.ts never delivers.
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
        request: { lastDay: '2027-03-31', successorId: null },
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
        request: { lastDay: '2027-06-30', successorId: null },
      }),
    )
    expect(mockEnd).not.toHaveBeenCalled()
  })

  it('names who takes over, from the tree of the day after its last', async () => {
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
    await chooseDate('Last Day', '2027-01-31')
    await click('Pick who takes over on 2027-02-01')

    // Act
    await click('Correct')

    // Assert
    await waitFor(() =>
      expect(mockCorrectEnd).toHaveBeenCalledWith({
        id: 'org-1',
        request: { lastDay: '2027-01-31', successorId: 'wholesale' },
      }),
    )
  })

  it.each([
    ['kept', '2027-03-31'],
    ['moved later', '2027-06-30'],
  ])(
    'names nobody to take over when the last day is %s, even one chosen before',
    async (_, day) => {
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
      await chooseDate('Last Day', '2027-01-31')
      await click('Pick who takes over on 2027-02-01')
      await chooseDate('Last Day', day)
      await waitFor(() => expect(screen.queryByText('New Owner')).toBeNull())

      // Act
      await click('Correct')

      // Assert
      await waitFor(() =>
        expect(mockCorrectEnd).toHaveBeenCalledWith({
          id: 'org-1',
          request: { lastDay: day, successorId: null },
        }),
      )
    },
  )
})
