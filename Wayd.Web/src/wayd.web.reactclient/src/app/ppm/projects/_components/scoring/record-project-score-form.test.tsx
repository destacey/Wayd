import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-fetch'
import {
  ProjectScoreDetailsDto,
  ScoringModelDetailsDto,
} from '@/src/services/api/wayd.schemas'
import RecordProjectScoreForm from './record-project-score-form'

const mockSuccess = vi.fn()
const mockError = vi.fn()
// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: mockSuccess,
    error: mockError,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

const mockRecord = vi.fn()
vi.mock(
  import('@/src/store/features/ppm/project-scores-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useRecordProjectScoreMutation: (() => [
      mockRecord,
      { isLoading: false },
    ]) as unknown as typeof import('@/src/store/features/ppm/project-scores-api').useRecordProjectScoreMutation,
  }),
)

const mockEvaluate = vi.fn()
vi.mock(
  import('@/src/store/features/scoring/scoring-models-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useEvaluateScoringModelMutation: (() => [
      mockEvaluate,
    ]) as unknown as typeof import('@/src/store/features/scoring/scoring-models-api').useEvaluateScoringModelMutation,
  }),
)

// Two numeric criteria, listed by order: Reach first, then Effort.
const model = {
  id: 'model-1',
  versionId: 'model-1-v1',
  key: 1,
  name: 'RICE',
  description: '',
  state: { id: 1, name: 'Active' },
  criteria: [
    { id: 'c-effort', name: 'Effort', token: 'effort', order: 2 },
    { id: 'c-reach', name: 'Reach', token: 'reach', order: 1 },
  ],
  scales: [],
  outputs: [],
} as unknown as ScoringModelDetailsDto

// Every criterion already rated, so Preview and Save are enabled.
const currentScore = {
  ratings: [
    { criterionId: 'c-reach', ratingValue: 5, order: 1 },
    { criterionId: 'c-effort', ratingValue: 3, order: 2 },
  ],
} as unknown as ProjectScoreDetailsDto

const refused = (
  status: number,
  problem: Partial<ApiResponseError> = {},
): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/ppm/projects/p-1/scores',
  headers: {},
  ...problem,
})

const renderForm = () => {
  const onFormComplete = vi.fn()
  render(
    <RecordProjectScoreForm
      projectId="p-1"
      scoringModel={model}
      modelArchived={false}
      currentScore={currentScore}
      onFormComplete={onFormComplete}
      onFormCancel={vi.fn()}
    />,
  )
  return { onFormComplete }
}

const save = () =>
  userEvent.click(screen.getByRole('button', { name: 'Save score' }))

describe('RecordProjectScoreForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  describe('preview', () => {
    it.each([
      [
        'a 400 shows its detail',
        refused(400, { detail: 'Effort must not be zero.' }),
        'Effort must not be zero.',
      ],
      [
        "a 422 shows the form's hint, not the detail",
        refused(422, {
          detail: 'See the errors property for details.',
          errors: { 'criterionValues[0].value': ['Out of range.'] },
        }),
        'Unable to preview the score. Check the entered values and try again.',
      ],
    ])('%s', async (_, error, shown) => {
      // Arrange
      mockEvaluate.mockResolvedValue({ error })
      renderForm()

      // Act
      await userEvent.click(screen.getByText('Preview', { selector: 'a' }))

      // Assert
      expect(await screen.findByText(shown)).toBeInTheDocument()
      expect(mockEvaluate).toHaveBeenCalledWith({
        versionId: 'model-1-v1',
        criterionValues: [
          { criterionId: 'c-reach', value: 5 },
          { criterionId: 'c-effort', value: 3 },
        ],
      })
    })
  })

  describe('save', () => {
    it('records the ratings in display order and completes', async () => {
      // Arrange
      mockRecord.mockResolvedValue({ data: null })
      const { onFormComplete } = renderForm()

      // Act
      await save()

      // Assert
      await waitFor(() => expect(onFormComplete).toHaveBeenCalledTimes(1))
      expect(mockRecord).toHaveBeenCalledWith({
        projectId: 'p-1',
        request: {
          ratings: [
            { criterionId: 'c-reach', value: 5, ratingLevelId: undefined },
            { criterionId: 'c-effort', value: 3, ratingLevelId: undefined },
          ],
        },
      })
      expect(mockSuccess).toHaveBeenCalledWith('Score recorded successfully.')
    })

    it('marks the criterion a 422 names by its position in the request', async () => {
      // Arrange
      mockRecord.mockResolvedValue({
        error: refused(422, {
          errors: { 'ratings[1].value': ['Effort must be at most 10.'] },
        }),
      })
      const { onFormComplete } = renderForm()

      // Act
      await save()

      // Assert
      expect(
        await screen.findByText('Effort must be at most 10.'),
      ).toBeInTheDocument()
      expect(mockError).toHaveBeenCalledWith(
        'Correct the validation error(s) to continue.',
      )
      expect(onFormComplete).not.toHaveBeenCalled()
    })

    it("shows a 422's own messages when it names no criterion", async () => {
      // Arrange
      mockRecord.mockResolvedValue({
        error: refused(422, {
          detail: 'See the errors property for details.',
          errors: { ratings: ['Every criterion must be rated.'] },
        }),
      })
      renderForm()

      // Act
      await save()

      // Assert
      await waitFor(() =>
        expect(mockError).toHaveBeenCalledWith(
          'Every criterion must be rated.',
        ),
      )
      expect(mockError).toHaveBeenCalledTimes(1)
    })

    it.each([
      [
        'a 400 shows its detail',
        refused(400, { detail: 'An archived model cannot be scored.' }),
        'An archived model cannot be scored.',
      ],
      [
        "a 500 shows the form's message",
        refused(500, { detail: 'SqlException: timeout' }),
        'An error occurred while recording the score.',
      ],
    ])('%s', async (_, error, shown) => {
      // Arrange
      mockRecord.mockResolvedValue({ error })
      const { onFormComplete } = renderForm()

      // Act
      await save()

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(onFormComplete).not.toHaveBeenCalled()
    })
  })
})
