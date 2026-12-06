import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import ScoreIntakeRequestForm from './score-intake-request-form'
import { asCalendarDate } from '@/src/utils/calendar-date'

const mockError = vi.fn()

vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({ error: mockError, success: vi.fn() }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/components/contexts/messaging'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/components/contexts/messaging')
    >),
  }),
)

const mockScore = vi.fn()
const mockPreview = vi.fn()
vi.mock(
  import('@/src/store/features/demand-management/demand-management-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useScoreIntakeRequestMutation: () => [mockScore, { isLoading: false }],
      usePreviewIntakeRequestScoreMutation: () => [
        mockPreview,
        { isLoading: false },
      ],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/demand-management/demand-management-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/demand-management/demand-management-api')
    >),
  }),
)

const model = {
  id: 'm-1',
  key: 1,
  name: 'WSJF',
  description: '',
  state: { id: 2, name: 'Active' },
  criteria: [
    {
      id: 'c-bv',
      name: 'Business Value',
      token: 'BV',
      order: 1,
      scaleId: 'sc-1',
    },
    { id: 'c-js', name: 'Job Size', token: 'JS', order: 2 },
  ],
  scales: [
    {
      id: 'sc-1',
      name: 'Impact',
      order: 1,
      levels: [
        { id: 'l-high', label: 'High', value: 8, order: 1 },
        { id: 'l-low', label: 'Low', value: 1, order: 2 },
      ],
    },
  ],
  outputs: [
    {
      token: 'WSJF',
      name: 'WSJF',
      formula: 'BV / JS',
      isPrimary: true,
      order: 1,
    },
  ],
} as any

const renderForm = async (currentScore?: any) =>
  await act(async () =>
    render(
      <ScoreIntakeRequestForm
        requestId="r-1"
        scoringModel={model}
        modelArchived={false}
        needBy={undefined}
        currentScore={currentScore}
        onFormComplete={vi.fn()}
        onFormCancel={vi.fn()}
      />,
    ),
  )

describe('ScoreIntakeRequestForm', () => {
  beforeEach(() => {
    mockScore.mockReset()
    mockError.mockClear()
    mockScore.mockReturnValue({ unwrap: () => Promise.resolve('s-1') })
    mockPreview.mockReset()
  })

  it('waits for every criterion to be rated before it can save', async () => {
    // Act
    await renderForm()

    // Assert
    expect(screen.getByRole('button', { name: 'Save Score' })).toBeDisabled()
  })

  it('starts from the current score and sends a level for a scale and a number otherwise', async () => {
    // Arrange
    await renderForm({
      ratings: [
        { criterionId: 'c-bv', ratingValue: 8, ratingLevelId: 'l-high' },
        { criterionId: 'c-js', ratingValue: 2 },
      ],
    })

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save Score' }))

    // Assert
    expect(mockScore).toHaveBeenCalledWith({
      requestId: 'r-1',
      ratings: [
        { criterionId: 'c-bv', value: undefined, ratingLevelId: 'l-high' },
        { criterionId: 'c-js', value: 2, ratingLevelId: undefined },
      ],
    })
  })

  it('says when the requester gave no need-by date', async () => {
    // Act
    await renderForm()

    // Assert
    expect(
      screen.getByText('The requester gave no need-by date.'),
    ).toBeInTheDocument()
  })

  it('marks the criterion a 422 names by its position in the ratings', async () => {
    // Arrange
    mockScore.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { 'ratings[1].Value': ['Enter a number.'] },
          }),
        ),
    })
    await renderForm({
      ratings: [
        { criterionId: 'c-bv', ratingValue: 8, ratingLevelId: 'l-high' },
        { criterionId: 'c-js', ratingValue: 2 },
      ],
    })

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save Score' }))

    // Assert
    expect(await screen.findByText('Enter a number.')).toBeInTheDocument()
  })

  it('previews the outputs on the server before saving', async () => {
    // Arrange
    mockPreview.mockReturnValue({
      unwrap: () =>
        Promise.resolve({
          primaryValue: 4,
          outputs: [
            {
              token: 'WSJF',
              name: 'WSJF',
              value: 4,
              isPrimary: true,
              order: 1,
            },
          ],
        }),
    })
    await renderForm({
      ratings: [
        { criterionId: 'c-bv', ratingValue: 8, ratingLevelId: 'l-high' },
        { criterionId: 'c-js', ratingValue: 2 },
      ],
    })

    // Act
    await userEvent.click(
      screen.getByText('Preview', { selector: 'a, button, span' }),
    )

    // Assert
    expect(mockPreview).toHaveBeenCalledWith(
      expect.objectContaining({ requestId: 'r-1' }),
    )
    expect(await screen.findByText('WSJF = BV / JS')).toBeInTheDocument()
  })

  it('shows the need-by and what makes it that date beside the ratings', async () => {
    // Act
    await act(async () =>
      render(
        <ScoreIntakeRequestForm
          requestId="r-1"
          scoringModel={model}
          modelArchived={false}
          needBy={
            {
              date: asCalendarDate('2027-01-31'),
              basis: 'Commitment',
              family: 'ChosenByUs',
              reference: 'Acme renewal',
              committedBy: { id: 'e-2', key: 2, name: 'Dana Lead' },
            } as any
          }
          currentScore={undefined}
          onFormComplete={vi.fn()}
          onFormCancel={vi.fn()}
        />,
      ),
    )

    // Assert
    expect(
      screen.getByText(/Dana Lead promised it to Acme renewal/),
    ).toBeInTheDocument()
  })

  it.each([
    ...failedSubmits('The score could not be recorded.'),
    [
      'a 422 naming no criterion shows its messages',
      refused({ status: 422, errors: { '': ['The scoring model changed.'] } }),
      'The scoring model changed.',
    ] as const,
  ])(
    'stays open when the score is not recorded: %s',
    async (_, error, shown) => {
      // Arrange
      mockScore.mockReturnValue({ unwrap: () => Promise.reject(error) })
      const onFormComplete = vi.fn()
      await act(async () =>
        render(
          <ScoreIntakeRequestForm
            requestId="r-1"
            scoringModel={model}
            modelArchived={false}
            needBy={undefined}
            currentScore={
              {
                ratings: [
                  {
                    criterionId: 'c-bv',
                    ratingValue: 8,
                    ratingLevelId: 'l-high',
                  },
                  { criterionId: 'c-js', ratingValue: 2 },
                ],
              } as any
            }
            onFormComplete={onFormComplete}
            onFormCancel={vi.fn()}
          />,
        ),
      )

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Save Score' }))

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(onFormComplete).not.toHaveBeenCalled()
    },
  )

  it.each(
    failedSubmits(
      'The score could not be previewed. Check the ratings and try again.',
    ),
  )('says why a preview failed: %s', async (_, error, shown) => {
    // Arrange
    mockPreview.mockReturnValue({ unwrap: () => Promise.reject(error) })
    await renderForm({
      ratings: [
        { criterionId: 'c-bv', ratingValue: 8, ratingLevelId: 'l-high' },
        { criterionId: 'c-js', ratingValue: 2 },
      ],
    })

    // Act
    await userEvent.click(
      screen.getByText('Preview', { selector: 'a, button, span' }),
    )

    // Assert
    expect(await screen.findByText(shown)).toBeInTheDocument()
    expect(mockError).not.toHaveBeenCalled()
  })
})
