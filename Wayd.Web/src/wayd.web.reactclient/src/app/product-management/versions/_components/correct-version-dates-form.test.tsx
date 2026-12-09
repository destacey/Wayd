import { VersionDto } from '@/src/services/api/wayd.schemas'
import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import dayjs from 'dayjs'
import CorrectVersionDatesForm from './correct-version-dates-form'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import { asInstant } from '@/src/utils/instant'

const correctDates = vi.fn()
const mockSuccess = vi.fn()
const mockError = vi.fn()

// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: mockSuccess,
    error: mockError,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

vi.mock(
  import('@/src/store/features/product-management/versions-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useCorrectVersionDatesMutation: (() => [
      correctDates,
    ]) as unknown as typeof import('@/src/store/features/product-management/versions-api').useCorrectVersionDatesMutation,
  }),
)

const version = (overrides: Partial<VersionDto> = {}): VersionDto =>
  ({
    id: 'version-1',
    key: 4,
    product: { id: 'product-1', key: 7, name: 'Wayd API' },
    version: '4.8.2',
    ...overrides,
  }) as VersionDto

const CUT_AT = asInstant('2026-04-01T15:00:00Z')
// Late evening US Central: the 1st there, the 2nd in UTC.
const RELEASED_AT = asInstant('2026-04-02T02:30:00Z')

const released = () =>
  version({
    cutAt: asInstant(CUT_AT),
    releasedAt: asInstant(RELEASED_AT),
  })

const renderForm = async (dto: VersionDto) => {
  const onFormComplete = vi.fn()
  await act(async () => {
    render(
      <CorrectVersionDatesForm
        version={dto}
        onFormComplete={onFormComplete}
        onFormCancel={() => {}}
      />,
    )
  })
  return { onFormComplete }
}

const clickSave = () =>
  userEvent.click(screen.getByRole('button', { name: 'Save' }))

describe('CorrectVersionDatesForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    correctDates.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it("pre-fills what is already recorded, in the viewer's zone", async () => {
    // Arrange / Act — a correction starts from what is there; the field is rarely blank.
    await renderForm(released())

    // Assert
    expect(screen.getByLabelText('Cut At')).toHaveValue(
      dayjs(CUT_AT).format('YYYY-MM-DD HH:mm:ss'),
    )
    expect(screen.getByLabelText('Released At')).toHaveValue(
      dayjs(RELEASED_AT).format('YYYY-MM-DD HH:mm:ss'),
    )
  })

  it('offers every value, including ones the version does not have', async () => {
    // Arrange — a missing value is as likely to be the error as a wrong one. A version can be marked
    // released without ever being cut, so the cut moment is commonly filled in afterwards; hiding the
    // field would leave no route to it at all.
    // Act
    await renderForm(version({ cutAt: asInstant(CUT_AT) }))

    // Assert
    expect(screen.getByLabelText('Target Date')).toBeInTheDocument()
    expect(screen.getByLabelText('Cut At')).toBeInTheDocument()
    expect(screen.getByLabelText('Released At')).toBeInTheDocument()
  })

  it('sends all three values, the moments as instants', async () => {
    // Arrange — the API takes them together, since the ordering rule spans the pair and an omitted
    // value is a cleared one rather than an unchanged one.
    const { onFormComplete } = await renderForm(released())

    // Act
    await clickSave()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(correctDates).toHaveBeenCalledWith({
      id: 'version-1',
      cacheKey: 4,
      request: expect.objectContaining({
        cutAt: new Date(CUT_AT),
        releasedAt: new Date(RELEASED_AT),
      }),
    })
    expect(mockSuccess).toHaveBeenCalledWith(
      'Version dates corrected successfully.',
    )
  })

  it.each(
    failedSubmits(
      'An error occurred while correcting the version dates. Please try again.',
    ),
  )('stays open when the correction fails: %s', async (_, error, shown) => {
    // Arrange — the ordering rule spans the pair, so a refusal arrives as a 400.
    correctDates.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const { onFormComplete } = await renderForm(released())

    // Act
    await clickSave()

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockSuccess).not.toHaveBeenCalled()
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it('says the status is left alone', async () => {
    // Arrange / Act — the distinction from Cut and Mark Released is the reason this action exists,
    // so it is stated rather than left to be inferred from the absence of a status field.
    await renderForm(released())

    // Assert
    expect(
      screen.getByText('Corrects what was recorded, not what happened.'),
    ).toBeInTheDocument()
  })
})
