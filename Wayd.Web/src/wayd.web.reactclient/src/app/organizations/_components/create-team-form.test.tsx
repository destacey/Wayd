import { render, screen } from '@testing-library/react'
import type { ApiResponseError } from '@/src/services/api-response-error'
import { VALIDATION_FAILED_MESSAGE } from '@/src/utils/problem-details'
import { ModalCreateTeamForm } from './create-team-form'

const mockError = vi.fn()
// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: vi.fn(),
    error: mockError,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// The editor needs a browser layout jsdom lacks; this suite is about errors.
vi.mock(import('@/src/components/common/markdown'), async (importOriginal) => ({
  ...(await importOriginal()),
  MarkdownEditor: (() =>
    null) as unknown as typeof import('@/src/components/common/markdown').MarkdownEditor,
}))

// The form reports the error the mutation holds, so the test sets that state.
let mockMutationError: unknown
vi.mock(
  import('@/src/store/features/organizations/team-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useCreateTeamMutation: (() => [
      vi.fn(),
      { isLoading: false, error: mockMutationError, reset: vi.fn() },
    ]) as unknown as typeof import('@/src/store/features/organizations/team-api').useCreateTeamMutation,
  }),
)

const refused = (
  problem: Pick<ApiResponseError, 'status' | 'detail' | 'errors'>,
): ApiResponseError => ({
  kind: 'api-response',
  url: '/api/organization/teams',
  headers: {},
  ...problem,
})

const renderForm = () =>
  render(<ModalCreateTeamForm open={true} onClose={vi.fn()} />)

describe('ModalCreateTeamForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockMutationError = undefined
  })

  it('marks the field a 422 names', async () => {
    // Arrange
    mockMutationError = refused({
      status: 422,
      errors: { Code: ['The code is already taken.'] },
    })

    // Act
    renderForm()

    // Assert
    expect(
      await screen.findByText('The code is already taken.'),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(VALIDATION_FAILED_MESSAGE)
  })

  it.each([
    [
      'a 409 shows its detail',
      refused({ status: 409, detail: 'A team with this code exists.' }),
      'A team with this code exists.',
    ],
    [
      "a 500 shows the form's message",
      refused({ status: 500, detail: 'SqlException' }),
      'An unexpected error occurred while saving.',
    ],
  ])('toasts a failure: %s', (_, error, shown) => {
    // Arrange
    mockMutationError = error

    // Act
    renderForm()

    // Assert
    expect(mockError).toHaveBeenCalledWith(shown)
  })
})
