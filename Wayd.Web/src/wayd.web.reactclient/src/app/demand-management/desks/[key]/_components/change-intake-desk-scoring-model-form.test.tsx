import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import ChangeIntakeDeskScoringModelForm from './change-intake-desk-scoring-model-form'

const mockError = vi.fn()

const mockHasPermissionClaim = vi.fn(() => true)

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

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

vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

const mockChangeScoringModel = vi.fn()
vi.mock(
  import('@/src/store/features/demand-management/demand-management-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useChangeIntakeDeskScoringModelMutation: () => [mockChangeScoringModel],
      useGetIntakeScoringModelChoicesQuery: () => ({
        data: [
          { id: 'm-1', key: 1, name: 'WSJF', description: '' },
          { id: 'm-2', key: 2, name: 'Weighted Criteria', description: '' },
        ],
        isLoading: false,
      }),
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

const renderForm = async (scoringModel?: { id: string; name: string }) =>
  await act(async () =>
    render(
      <ChangeIntakeDeskScoringModelForm
        desk={
          {
            id: 'd-1',
            name: 'IT',
            scoringModel: scoringModel && { ...scoringModel, key: 9 },
          } as any
        }
        onFormComplete={vi.fn()}
        onFormCancel={vi.fn()}
      />,
    ),
  )

const submit = async () => {
  await userEvent.click(screen.getByRole('button', { name: 'Change' }))
}

describe('ChangeIntakeDeskScoringModelForm', () => {
  beforeEach(() => {
    mockChangeScoringModel.mockReset()
    mockChangeScoringModel.mockReturnValue({ unwrap: () => Promise.resolve() })
  })

  it('gives the desk the chosen model', async () => {
    // Arrange
    await renderForm()
    await userEvent.click(screen.getByRole('combobox'))
    await userEvent.click(await screen.findByTitle('WSJF'))

    // Act
    await submit()

    // Assert
    expect(mockChangeScoringModel).toHaveBeenCalledWith({
      deskId: 'd-1',
      scoringModelId: 'm-1',
    })
  })

  it('stops scoring when no model is chosen', async () => {
    // Act
    await renderForm()
    await submit()

    // Assert
    expect(mockChangeScoringModel).toHaveBeenCalledWith({
      deskId: 'd-1',
      scoringModelId: undefined,
    })
  })

  it('keeps an archived model the desk still scores with showing by name', async () => {
    // Act
    await renderForm({ id: 'm-old', name: 'Old Model' })

    // Assert
    expect(screen.getByTitle('Old Model (Archived)')).toBeInTheDocument()
  })

  it.each(failedSubmits('Failed to change the scoring model.'))(
    'stays open when the save fails: %s',
    async (_, error, shown) => {
      // Arrange
      mockError.mockClear()
      mockChangeScoringModel.mockReturnValue({
        unwrap: () => Promise.reject(error),
      })
      await renderForm({ id: 'm-1', name: 'Value' })

      // Act
      await submit()

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockError).toHaveBeenCalledTimes(1)
    },
  )
})
