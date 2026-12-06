import { act, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import MergeFreeTagForm from './merge-free-tag-form'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'

const mockError = vi.fn()
const mockHasPermissionClaim = vi.fn(() => true)

// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    error: mockError,
    success: vi.fn(),
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: mockHasPermissionClaim,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

const source = {
  id: 't-payment',
  name: 'payment',
  isFree: true,
  isActive: true,
  requestCount: 2,
}

const mockMerge = vi.fn()
vi.mock(
  import('@/src/store/features/demand-management/demand-management-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useMergeIntakeRequestTagMutation: (() => [
      mockMerge,
    ]) as unknown as typeof import('@/src/store/features/demand-management/demand-management-api').useMergeIntakeRequestTagMutation,
    useSearchIntakeRequestTagsQuery: (() => ({
      data: [
        source,
        {
          id: 't-payments',
          name: 'Payments',
          categoryId: 'a-area',
          categoryName: 'Area',
          isFree: false,
          isActive: true,
          requestCount: 5,
        },
        {
          id: 't-billing',
          name: 'billing',
          isFree: true,
          isActive: true,
          requestCount: 1,
        },
      ],
      isLoading: false,
    })) as unknown as typeof import('@/src/store/features/demand-management/demand-management-api').useSearchIntakeRequestTagsQuery,
  }),
)

const openTargets = async () => {
  const input = screen.getByRole('combobox')
  await userEvent.setup().click(input)
  const listboxId = input.getAttribute('aria-controls')!
  return await waitFor(() => {
    const el = document
      .getElementById(listboxId)
      ?.closest('.ant-select-dropdown') as HTMLElement | null
    if (!el) throw new Error('no dropdown')
    return el
  })
}

describe('MergeFreeTagForm', () => {
  beforeEach(() => {
    mockMerge.mockReset()
    mockError.mockReset()
    mockMerge.mockReturnValue({ unwrap: () => Promise.resolve() })
  })

  it('offers every other tag, a tag in a category named with its category', async () => {
    // Arrange
    await act(async () =>
      render(
        <MergeFreeTagForm
          tag={source}
          onFormComplete={vi.fn()}
          onFormCancel={vi.fn()}
        />,
      ),
    )

    // Act
    const dropdown = await openTargets()

    // Assert — a tag cannot be merged into itself, and category tags come first
    expect(within(dropdown).getByTitle('Area | Payments')).toBeInTheDocument()
    expect(within(dropdown).getByTitle('billing')).toBeInTheDocument()
    expect(within(dropdown).queryByTitle('payment')).not.toBeInTheDocument()
  })

  it('merges into the chosen tag', async () => {
    // Arrange
    const onComplete = vi.fn()
    await act(async () =>
      render(
        <MergeFreeTagForm
          tag={source}
          onFormComplete={onComplete}
          onFormCancel={vi.fn()}
        />,
      ),
    )
    const dropdown = await openTargets()
    await userEvent
      .setup()
      .click(within(dropdown).getByTitle('Area | Payments'))

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Merge' }))

    // Assert
    expect(mockMerge).toHaveBeenCalledWith({
      id: 't-payment',
      targetTagId: 't-payments',
    })
    expect(onComplete).toHaveBeenCalled()
  })

  it.each(
    failedSubmits(
      'An error occurred while merging the tags. Please try again.',
    ),
  )('stays open when the merge fails: %s', async (_, error, shown) => {
    // Arrange
    mockMerge.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const onComplete = vi.fn()
    await act(async () =>
      render(
        <MergeFreeTagForm
          tag={source}
          onFormComplete={onComplete}
          onFormCancel={vi.fn()}
        />,
      ),
    )
    const dropdown = await openTargets()
    await userEvent.setup().click(within(dropdown).getByTitle('billing'))

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Merge' }))

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onComplete).not.toHaveBeenCalled()
  })
})
