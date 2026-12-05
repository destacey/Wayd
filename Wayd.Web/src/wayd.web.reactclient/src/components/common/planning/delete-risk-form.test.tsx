import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ApiResponseError } from '@/src/services/api-fetch'
import { RiskDetailsDto } from '@/src/services/api/wayd.schemas'
import DeleteRiskForm from './delete-risk-form'

const mockMessageSuccess = vi.fn()
const mockMessageError = vi.fn()
// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: mockMessageSuccess,
    error: mockMessageError,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

const mockDelete = vi.fn()
vi.mock(
  import('@/src/store/features/planning/risks-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useDeleteRiskMutation: (() => [
      mockDelete,
    ]) as unknown as typeof import('@/src/store/features/planning/risks-api').useDeleteRiskMutation,
  }),
)

const risk = {
  id: '3c9e2f7a-1b4d-4e8f-a6c2-5d7b9e0f1a23',
  key: 314,
  summary: 'Vendor API sunset before cutover',
} as RiskDetailsDto

const refused = (status: number, detail: string): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: `/api/planning/risks/${risk.id}`,
  headers: {},
  detail,
})

const renderForm = () => {
  const onFormSave = vi.fn()
  render(
    <DeleteRiskForm
      risk={risk}
      onFormSave={onFormSave}
      onFormCancel={vi.fn()}
    />,
  )
  return { onFormSave }
}

const confirm = () =>
  userEvent.click(screen.getByRole('button', { name: 'Delete' }))

describe('DeleteRiskForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockDelete.mockResolvedValue({ data: null })
  })

  it('names the risk by its key and summary, never its id', () => {
    // Arrange / Act
    renderForm()

    // Assert
    expect(
      screen.getByText('314 - Vendor API sunset before cutover'),
    ).toBeInTheDocument()
    expect(screen.queryByText(new RegExp(risk.id))).not.toBeInTheDocument()
  })

  it('deletes the risk by its id and reports success', async () => {
    // Arrange
    const { onFormSave } = renderForm()

    // Act
    await confirm()

    // Assert
    await waitFor(() => expect(onFormSave).toHaveBeenCalledTimes(1))
    expect(mockDelete).toHaveBeenCalledWith(risk.id)
    expect(mockMessageSuccess).toHaveBeenCalledWith(
      'Successfully deleted risk.',
    )
  })

  it.each([
    [
      'a 400 shows its detail',
      refused(400, 'A risk linked to an objective cannot be deleted.'),
      'A risk linked to an objective cannot be deleted.',
    ],
    [
      "a 404 shows the form's message",
      refused(404, 'Risk 314 not found.'),
      'An unexpected error occurred while deleting the risk.',
    ],
    [
      "a 500 shows the form's message",
      refused(500, 'DbUpdateException'),
      'An unexpected error occurred while deleting the risk.',
    ],
  ])('stays open when the delete fails: %s', async (_, error, shown) => {
    // Arrange
    mockDelete.mockResolvedValue({ error })
    const { onFormSave } = renderForm()

    // Act
    await confirm()

    // Assert
    await waitFor(() => expect(mockMessageError).toHaveBeenCalledWith(shown))
    expect(mockMessageError).toHaveBeenCalledTimes(1)
    expect(mockMessageSuccess).not.toHaveBeenCalled()
    expect(onFormSave).not.toHaveBeenCalled()
  })
})
