// @vitest-environment jsdom
import { act, renderHook } from '@testing-library/react'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import useDeadLetterActions, { shortTypeName } from './use-dead-letter-actions'

const mockReplay = vi.fn()
const mockDiscard = vi.fn()
const mockError = vi.fn()
const mockSuccess = vi.fn()

interface ConfirmConfig {
  onOk?: () => unknown
}

/** The last dialog an action opened, so confirming it can be exercised. */
let lastConfirm: ConfirmConfig | undefined

// Only useApp is read, for its confirm dialog. Capturing the config tests what
// confirming does without rendering antd's portal.
vi.mock(import('antd'), async (importOriginal) => {
  const actual = await importOriginal()
  return {
    ...actual,
    App: {
      ...actual.App,
      useApp: () => ({
        modal: {
          confirm: (config: ConfirmConfig) => {
            lastConfirm = config
          },
        },
      }),
    } as unknown as typeof actual.App,
  }
})

// The two calls the actions make, each answering through unwrap as RTK's do.
vi.mock(
  import('@/src/store/features/admin/messaging-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useReplayDeadLettersMutation: () => [
        (ids: string[]) => ({ unwrap: () => mockReplay(ids) }),
      ],
      useDiscardDeadLettersMutation: () => [
        (ids: string[]) => ({ unwrap: () => mockDiscard(ids) }),
      ],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/admin/messaging-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/admin/messaging-api')
    >),
  }),
)

// Only the toasts the actions show.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({ error: mockError, success: mockSuccess }),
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

const deadLetter = {
  id: 'm-1',
  messageType: 'Wayd.Events.PersonSyncedEvent, Wayd.Events',
}

type Actions = ReturnType<typeof useDeadLetterActions>

describe('useDeadLetterActions', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    lastConfirm = undefined
  })

  it('queues a message for replay', async () => {
    // Arrange
    mockReplay.mockResolvedValue(undefined)
    const onSuccess = vi.fn()
    const { result } = renderHook(() => useDeadLetterActions())

    // Act
    await act(() => result.current.handleReplay(deadLetter, onSuccess))

    // Assert
    expect(mockReplay).toHaveBeenCalledWith(['m-1'])
    expect(mockSuccess).toHaveBeenCalledWith('Message queued for replay.')
    expect(onSuccess).toHaveBeenCalledTimes(1)
  })

  describe.each([
    {
      action: 'replay',
      mock: mockReplay,
      run: async (actions: Actions) => actions.handleReplay(deadLetter),
      fallback: 'Failed to queue message for replay.',
    },
    {
      action: 'discard',
      mock: mockDiscard,
      run: async (actions: Actions) => {
        actions.handleDiscard(deadLetter)
        await lastConfirm?.onOk?.()
      },
      fallback: 'Failed to discard message.',
    },
  ])('when $action is refused', ({ mock, run, fallback }) => {
    it.each(failedSubmits(fallback))('%s once', async (_, error, toast) => {
      // Arrange
      mock.mockRejectedValue(error)
      const { result } = renderHook(() => useDeadLetterActions())

      // Act
      await act(() => run(result.current))

      // Assert
      expect(mockError).toHaveBeenCalledWith(toast)
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(mockSuccess).not.toHaveBeenCalled()
    })
  })
})

describe('shortTypeName', () => {
  it('trims the namespace and assembly', () => {
    // Arrange / Act
    const name = shortTypeName(deadLetter.messageType)

    // Assert
    expect(name).toBe('PersonSyncedEvent')
  })
})
