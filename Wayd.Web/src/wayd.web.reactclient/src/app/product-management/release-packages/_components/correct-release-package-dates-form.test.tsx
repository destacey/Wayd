import { ReleasePackageDto } from '@/src/services/api/wayd.schemas'
import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import dayjs from 'dayjs'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import CorrectReleasePackageDatesForm from './correct-release-package-dates-form'
import { asCalendarDate } from '@/src/utils/calendar-date'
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

vi.mock(
  import('@/src/store/features/product-management/release-packages-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useCorrectReleasePackageDatesMutation: (() => [
      correctDates,
    ]) as unknown as typeof import('@/src/store/features/product-management/release-packages-api').useCorrectReleasePackageDatesMutation,
  }),
)

vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

const releasePackage = (
  overrides: Partial<ReleasePackageDto> = {},
): ReleasePackageDto =>
  ({
    id: 'package-1',
    key: 4,
    version: '2026.38',
    ...overrides,
  }) as ReleasePackageDto

// Late evening US Central: the 17th there, the 18th in UTC.
const RELEASED_AT = asInstant('2026-09-18T02:30:00Z')

const released = () =>
  releasePackage({
    targetDate: asCalendarDate('2026-09-16'),
    releasedAt: asInstant(RELEASED_AT),
  })

const renderForm = async (dto: ReleasePackageDto) => {
  const onFormComplete = vi.fn()
  await act(async () => {
    render(
      <CorrectReleasePackageDatesForm
        releasePackage={dto}
        onFormComplete={onFormComplete}
        onFormCancel={() => {}}
      />,
    )
  })
  return { onFormComplete }
}

const clickSave = () =>
  userEvent.click(screen.getByRole('button', { name: 'Save' }))

describe('CorrectReleasePackageDatesForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    correctDates.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  })

  it("pre-fills what is already recorded, the released moment in the viewer's zone", async () => {
    // Arrange / Act — a correction starts from what is there.
    await renderForm(released())

    // Assert
    expect(screen.getByLabelText('Target Date')).toHaveValue('2026-09-16')
    expect(screen.getByLabelText('Released At')).toHaveValue(
      dayjs(RELEASED_AT).format('YYYY-MM-DD HH:mm:ss'),
    )
  })

  it('offers no released moment on a package that has not been released', async () => {
    // Arrange — the domain refuses adding one here: a released date closes the manifest, and
    // Mark Released is the action that records the first.
    // Act
    await renderForm(
      releasePackage({ targetDate: asCalendarDate('2026-09-16') }),
    )

    // Assert
    expect(screen.getByLabelText('Target Date')).toBeInTheDocument()
    expect(screen.queryByLabelText('Released At')).not.toBeInTheDocument()
  })

  it('sends both values, the released moment as an instant', async () => {
    // Arrange — an omitted target date is a cleared one, not an unchanged one.
    const { onFormComplete } = await renderForm(released())

    // Act
    await clickSave()

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(correctDates).toHaveBeenCalledWith({
      id: 'package-1',
      request: {
        targetDate: '2026-09-16',
        releasedAt: new Date(RELEASED_AT),
      },
    })
  })

  it.each(
    failedSubmits(
      'An error occurred while correcting the package dates. Please try again.',
    ),
  )('stays open when the correction fails: %s', async (_, error, shown) => {
    // Arrange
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
    // Arrange / Act — the distinction from Mark Released is the reason this action exists.
    await renderForm(released())

    // Assert
    expect(
      screen.getByText('Corrects what was recorded, not what happened.'),
    ).toBeInTheDocument()
  })
})
