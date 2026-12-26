import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import { RecordOwnerDetailsDto } from '@/src/services/api/wayd.schemas'
import { OwnershipSubjectTypes } from '@/src/store/features/organizations/record-owners-api'
import { asCalendarDate } from '@/src/utils/calendar-date'
import { ReactElement } from 'react'
import { ChangeRecordOwnerButton, RecordOwnerSection } from '.'

const mockSuccess = vi.fn()
const mockError = vi.fn()
vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ success: mockSuccess, error: mockError }),
}))

let mockCanOpenOrganizations = true
vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({ hasPermissionClaim: () => mockCanOpenOrganizations }),
}))

vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

vi.mock(
  '@/src/app/organizations/business-organizations/_components',
  async () => ({
    BusinessOrganizationLink: (
      await vi.importActual<
        typeof import('@/src/app/organizations/business-organizations/_components/business-organization-link')
      >(
        '@/src/app/organizations/business-organizations/_components/business-organization-link',
      )
    ).default,
    BusinessOrganizationTreeSelect: ({
      onChange,
      asAt,
    }: {
      onChange?: (id: string) => void
      asAt?: string
    }) => (
      <button type="button" onClick={() => onChange?.('wholesale')}>
        {`Pick from ${asAt}`}
      </button>
    ),
  }),
)

const { mockQuery, mockChange, mockCorrect } = vi.hoisted(() => ({
  mockQuery: vi.fn(),
  mockChange: vi.fn(),
  mockCorrect: vi.fn(),
}))
vi.mock(
  import('@/src/store/features/organizations/record-owners-api'),
  () =>
    ({
      OwnershipSubjectTypes: { Team: 'organization.team' },
      useGetRecordOwnerQuery: mockQuery,
      useChangeRecordOwnerMutation: () => [mockChange],
      useCorrectRecordOwnerPeriodMutation: () => [mockCorrect],
    }) as unknown as typeof import('@/src/store/features/organizations/record-owners-api'),
)

const subject = {
  subjectType: OwnershipSubjectTypes.Team,
  subjectId: 'team-1',
}
const retail = { id: 'retail', key: 2, code: 'RETAIL', name: 'Retail' }

const showOwner = (overrides: Partial<RecordOwnerDetailsDto> = {}) =>
  mockQuery.mockReturnValue({
    currentData: {
      name: 'Atlas',
      asAt: asCalendarDate('2026-06-01'),
      owner: retail,
      setOn: { ...subject, name: 'Atlas' },
      isInherited: false,
      canAssign: true,
      periods: [
        {
          id: 'period-1',
          organization: retail,
          start: asCalendarDate('2026-01-01'),
        },
      ],
      ...overrides,
    } satisfies RecordOwnerDetailsDto,
    isFetching: false,
  })

const show = async (ui: ReactElement) => {
  await act(async () => {
    render(ui)
  })
}

const chooseDate = async (label: string, date: string) => {
  const input = screen.getByRole('textbox', { name: label })
  await userEvent.clear(input)
  await userEvent.type(input, `${date}{Enter}`)
}

const click = (name: string | RegExp) =>
  userEvent.click(screen.getByRole('button', { name }))

beforeEach(() => {
  vi.clearAllMocks()
  mockCanOpenOrganizations = true
  showOwner()
  for (const mutation of [mockChange, mockCorrect])
    mutation.mockReturnValue({ unwrap: () => Promise.resolve(null) })
})

describe('RecordOwnerSection', () => {
  it.each([
    ['set on the record', {}, 'Set on this record.'],
    [
      'inherited',
      { isInherited: true, setOn: { ...subject, name: 'Tribe' } },
      'Inherited from Tribe.',
    ],
    [
      'inherited from a record the viewer cannot read',
      { isInherited: true, setOn: { ...subject, name: null } },
      'Inherited from the record above it.',
    ],
    [
      'not set at all',
      { setOn: null, periods: [] },
      'No owner is set, so it belongs to the top of the business organization tree.',
    ],
  ])('says where an owner comes from: %s', async (_, overrides, text) => {
    // Arrange
    showOwner(overrides)

    // Act
    await show(<RecordOwnerSection subject={subject} />)

    // Assert
    expect(screen.getByText(text)).toBeInTheDocument()
  })

  it('names the owner without a link for someone who cannot open it', async () => {
    // Arrange
    mockCanOpenOrganizations = false

    // Act
    await show(<RecordOwnerSection subject={subject} />)

    // Assert
    expect(screen.getAllByText('Retail').length).toBeGreaterThan(0)
    expect(screen.queryByRole('link', { name: 'Retail' })).toBeNull()
  })

  it('offers no correction to someone who cannot set the owner', async () => {
    // Arrange
    showOwner({ canAssign: false })

    // Act
    await show(<RecordOwnerSection subject={subject} />)

    // Assert
    expect(
      screen.queryByRole('button', { name: 'Owner period actions' }),
    ).toBeNull()
  })

  it('corrects a period, starting from what was recorded', async () => {
    // Arrange
    await show(<RecordOwnerSection subject={subject} />)
    await click('Owner period actions')
    await userEvent.click(
      await screen.findByRole('menuitem', { name: 'Correct' }),
    )
    await click('Pick from 2026-01-01')

    // Act
    await click('Correct')

    // Assert
    await waitFor(() =>
      expect(mockCorrect).toHaveBeenCalledWith({
        ...subject,
        periodId: 'period-1',
        request: { organizationId: 'wholesale', start: '2026-01-01' },
      }),
    )
    expect(mockChange).not.toHaveBeenCalled()
  })

  it('offers a retry when the owner fails to load', async () => {
    // Arrange
    mockQuery.mockReturnValue({
      error: refused({ status: 500 }),
      isFetching: false,
      refetch: vi.fn(),
    })

    // Act
    await show(<RecordOwnerSection subject={subject} />)

    // Assert
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument()
  })
})

describe('ChangeRecordOwnerButton', () => {
  it('renders nothing for someone who cannot set the owner', async () => {
    // Arrange
    showOwner({ canAssign: false })

    // Act
    await show(<ChangeRecordOwnerButton subject={subject} />)

    // Assert
    expect(screen.queryByRole('button')).toBeNull()
  })

  it('changes the owner between the days given', async () => {
    // Arrange
    await show(<ChangeRecordOwnerButton subject={subject} />)
    await click('Change Owner')
    await chooseDate('Effective Date', '2027-04-01')
    await chooseDate('Last Day', '2027-06-30')
    await click(/^Pick from/)

    // Act
    await click('Change')

    // Assert
    await waitFor(() =>
      expect(mockChange).toHaveBeenCalledWith({
        ...subject,
        request: {
          organizationId: 'wholesale',
          effectiveOn: '2027-04-01',
          lastDay: '2027-06-30',
        },
      }),
    )
    expect(mockCorrect).not.toHaveBeenCalled()
  })

  it('marks the date when the server refuses the day', async () => {
    // Arrange
    mockChange.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { EffectiveOn: ['The day is not allowed.'] },
          }),
        ),
    })
    await show(<ChangeRecordOwnerButton subject={subject} />)
    await click('Change Owner')
    await chooseDate('Effective Date', '2027-04-01')
    await click(/^Pick from/)

    // Act
    await click('Change')

    // Assert
    expect(
      await screen.findByText('The day is not allowed.'),
    ).toBeInTheDocument()
  })

  it('refuses a last day before the first', async () => {
    // Arrange
    await show(<ChangeRecordOwnerButton subject={subject} />)
    await click('Change Owner')
    await chooseDate('Effective Date', '2027-04-01')
    await click(/^Pick from/)

    // Act
    await chooseDate('Last Day', '2027-03-31')

    // Assert
    expect(
      await screen.findByText('The last day cannot be before the first.'),
    ).toBeInTheDocument()
  })

  it.each(
    failedSubmits(
      'An error occurred while changing the owner. Please try again.',
    ),
  )('stays open when refused: %s', async (_, error, shown) => {
    // Arrange
    mockChange.mockReturnValue({ unwrap: () => Promise.reject(error) })
    await show(<ChangeRecordOwnerButton subject={subject} />)
    await click('Change Owner')
    await chooseDate('Effective Date', '2027-04-01')
    await click(/^Pick from/)

    // Act
    await click('Change')

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(screen.getByRole('button', { name: 'Change' })).toBeInTheDocument()
  })
})
