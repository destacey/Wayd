import { renderHook } from '@testing-library/react'
import { useLoadFailureToast } from './use-load-failure-toast'
import { refused } from '@/src/services/api-response-error-test-utils'

const mockError = vi.fn()

// Only the toast the hook shows.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({ error: mockError }),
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

const FALLBACK = 'Failed to load the jobs.'

const renderToast = (error: unknown) =>
  renderHook(({ error }) => useLoadFailureToast(error, FALLBACK), {
    initialProps: { error },
  })

describe('useLoadFailureToast', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('says nothing while the load succeeds', () => {
    // Arrange / Act
    renderToast(undefined)

    // Assert
    expect(mockError).not.toHaveBeenCalled()
  })

  it.each([
    ['a 500 shows the fallback', refused({ status: 500 }), FALLBACK],
    [
      'a 400 shows its detail',
      refused({ status: 400, detail: 'The page is out of range.' }),
      'The page is out of range.',
    ],
  ])('toasts a failed load: %s', (_, error, toast) => {
    // Arrange / Act
    renderToast(error)

    // Assert
    expect(mockError).toHaveBeenCalledWith(toast)
  })

  it('toasts once while polls keep failing', () => {
    // Arrange
    const { rerender } = renderToast(refused({ status: 500 }))

    // Act — each failed poll brings a new error object
    rerender({ error: refused({ status: 500 }) })
    rerender({ error: refused({ status: 503 }) })

    // Assert
    expect(mockError).toHaveBeenCalledTimes(1)
  })

  it('toasts again when the load fails after recovering', () => {
    // Arrange
    const { rerender } = renderToast(refused({ status: 500 }))
    rerender({ error: undefined })

    // Act
    rerender({ error: refused({ status: 500 }) })

    // Assert
    expect(mockError).toHaveBeenCalledTimes(2)
  })
})
