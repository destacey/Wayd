// @vitest-environment jsdom
import { renderHook, act } from '@testing-library/react'
import type { ApiResponseError } from '../services/api-response-error'
import useConfirmModal, { SubmitStepError } from './use-confirm-modal'

// Mock dependencies
const mockMessageSuccess = vi.fn()
const mockMessageError = vi.fn()
vi.mock('../components/contexts/messaging', () => ({
  useMessage: () => ({
    success: mockMessageSuccess,
    error: mockMessageError,
  }),
}))

const mockHasPermissionClaim = vi.fn()
vi.mock('../components/contexts/auth', () => ({
  default: () => ({
    hasPermissionClaim: mockHasPermissionClaim,
  }),
}))

const refused = (
  status: number,
  problem: Partial<ApiResponseError> = {},
): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/things/1',
  headers: {},
  ...problem,
})

const createDefaultOptions = (overrides = {}) => ({
  onSubmit: vi.fn().mockResolvedValue(true),
  onComplete: vi.fn(),
  onCancel: vi.fn(),
  ...overrides,
})

describe('useConfirmModal', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockHasPermissionClaim.mockReturnValue(true)
  })

  describe('initial state', () => {
    it('starts with isSaving false', () => {
      const { result } = renderHook(() =>
        useConfirmModal(createDefaultOptions()),
      )

      expect(result.current.isSaving).toBe(false)
    })

    it('starts with isOpen true when no permission is provided', () => {
      const { result } = renderHook(() =>
        useConfirmModal(createDefaultOptions()),
      )

      expect(result.current.isOpen).toBe(true)
    })

    it('returns handler functions', () => {
      const { result } = renderHook(() =>
        useConfirmModal(createDefaultOptions()),
      )

      expect(typeof result.current.handleOk).toBe('function')
      expect(typeof result.current.handleCancel).toBe('function')
    })
  })

  describe('permission gate', () => {
    it('sets isOpen true when permission claim is granted', () => {
      mockHasPermissionClaim.mockReturnValue(true)

      const { result } = renderHook(() =>
        useConfirmModal(
          createDefaultOptions({ permission: 'Permissions.Test.Delete' }),
        ),
      )

      expect(result.current.isOpen).toBe(true)
      expect(mockHasPermissionClaim).toHaveBeenCalledWith(
        'Permissions.Test.Delete',
      )
    })

    it('sets isOpen false when permission claim is denied', () => {
      mockHasPermissionClaim.mockReturnValue(false)

      const { result } = renderHook(() =>
        useConfirmModal(
          createDefaultOptions({ permission: 'Permissions.Test.Delete' }),
        ),
      )

      expect(result.current.isOpen).toBe(false)
    })

    it('calls onCancel when permission is denied', () => {
      mockHasPermissionClaim.mockReturnValue(false)
      const onCancel = vi.fn()

      renderHook(() =>
        useConfirmModal(
          createDefaultOptions({
            permission: 'Permissions.Test.Delete',
            onCancel,
          }),
        ),
      )

      expect(onCancel).toHaveBeenCalled()
    })

    it('shows error toast when permission is denied', () => {
      mockHasPermissionClaim.mockReturnValue(false)

      renderHook(() =>
        useConfirmModal(
          createDefaultOptions({ permission: 'Permissions.Test.Delete' }),
        ),
      )

      expect(mockMessageError).toHaveBeenCalledWith(
        'You do not have permission to perform this action.',
      )
    })

    it('only shows permission error once on re-renders', () => {
      mockHasPermissionClaim.mockReturnValue(false)
      const onCancel = vi.fn()

      const { rerender } = renderHook(() =>
        useConfirmModal(
          createDefaultOptions({
            permission: 'Permissions.Test.Delete',
            onCancel,
          }),
        ),
      )

      rerender()
      rerender()

      expect(mockMessageError).toHaveBeenCalledTimes(1)
      expect(onCancel).toHaveBeenCalledTimes(1)
    })

    it('does not check permission when no permission string is provided', () => {
      const onCancel = vi.fn()

      renderHook(() => useConfirmModal(createDefaultOptions({ onCancel })))

      expect(onCancel).not.toHaveBeenCalled()
      expect(mockMessageError).not.toHaveBeenCalled()
    })
  })

  describe('handleOk', () => {
    it('calls onSubmit', async () => {
      const onSubmit = vi.fn().mockResolvedValue(true)

      const { result } = renderHook(() =>
        useConfirmModal(createDefaultOptions({ onSubmit })),
      )

      await act(async () => {
        await result.current.handleOk()
      })

      expect(onSubmit).toHaveBeenCalled()
    })

    it('calls onComplete when onSubmit returns true', async () => {
      const onSubmit = vi.fn().mockResolvedValue(true)
      const onComplete = vi.fn()

      const { result } = renderHook(() =>
        useConfirmModal(createDefaultOptions({ onSubmit, onComplete })),
      )

      await act(async () => {
        await result.current.handleOk()
      })

      expect(onComplete).toHaveBeenCalled()
    })

    it('does not call onComplete when onSubmit returns false', async () => {
      const onSubmit = vi.fn().mockResolvedValue(false)
      const onComplete = vi.fn()

      const { result } = renderHook(() =>
        useConfirmModal(createDefaultOptions({ onSubmit, onComplete })),
      )

      await act(async () => {
        await result.current.handleOk()
      })

      expect(onComplete).not.toHaveBeenCalled()
    })

    it('sets isSaving to true while submitting', async () => {
      let resolveFn: (value: boolean) => void
      const submitPromise = new Promise<boolean>((resolve) => {
        resolveFn = resolve
      })
      const onSubmit = vi.fn().mockReturnValue(submitPromise)

      const { result } = renderHook(() =>
        useConfirmModal(createDefaultOptions({ onSubmit })),
      )

      let okPromise: Promise<void>
      act(() => {
        okPromise = result.current.handleOk()
      })

      expect(result.current.isSaving).toBe(true)

      await act(async () => {
        resolveFn!(true)
        await okPromise
      })

      expect(result.current.isSaving).toBe(false)
    })

    it('sets isSaving back to false after submit failure', async () => {
      vi.spyOn(console, 'error').mockImplementation(() => {})
      const onSubmit = vi.fn().mockRejectedValue(new Error('API error'))

      const { result } = renderHook(() =>
        useConfirmModal(createDefaultOptions({ onSubmit })),
      )

      await act(async () => {
        await result.current.handleOk()
      })

      expect(result.current.isSaving).toBe(false)
    })

    it('shows default error message when onSubmit throws', async () => {
      vi.spyOn(console, 'error').mockImplementation(() => {})
      const onSubmit = vi.fn().mockRejectedValue(new Error('API error'))

      const { result } = renderHook(() =>
        useConfirmModal(createDefaultOptions({ onSubmit })),
      )

      await act(async () => {
        await result.current.handleOk()
      })

      expect(mockMessageError).toHaveBeenCalledWith(
        'An unexpected error occurred. Please try again.',
      )
    })

    it('shows custom error message when provided and onSubmit throws', async () => {
      vi.spyOn(console, 'error').mockImplementation(() => {})
      const onSubmit = vi.fn().mockRejectedValue(new Error('API error'))

      const { result } = renderHook(() =>
        useConfirmModal(
          createDefaultOptions({
            onSubmit,
            errorMessage: 'Failed to delete the item.',
          }),
        ),
      )

      await act(async () => {
        await result.current.handleOk()
      })

      expect(mockMessageError).toHaveBeenCalledWith(
        'Failed to delete the item.',
      )
    })
  })

  describe('failed submit', () => {
    const submitFailingWith = async (error: unknown) => {
      const { result } = renderHook(() =>
        useConfirmModal(
          createDefaultOptions({
            onSubmit: vi.fn().mockRejectedValue(error),
            errorMessage: 'Failed to delete the item.',
          }),
        ),
      )
      await act(async () => {
        await result.current.handleOk()
      })
    }

    it.each([400, 409])(
      "shows a %i's detail instead of the modal's message",
      async (status) => {
        // Arrange
        const error = refused(status, {
          detail: 'The team has members and cannot be deleted.',
        })

        // Act
        await submitFailingWith(error)

        // Assert
        expect(mockMessageError).toHaveBeenCalledWith(
          'The team has members and cannot be deleted.',
        )
      },
    )

    it("shows a 422's messages, since a confirm has no fields to mark", async () => {
      // Arrange
      const error = refused(422, {
        errors: {
          Id: ['The team has open work.'],
          Members: ['The team has members.'],
        },
      })

      // Act
      await submitFailingWith(error)

      // Assert
      expect(mockMessageError).toHaveBeenCalledWith(
        'The team has open work. The team has members.',
      )
    })

    it.each([
      ['a 422 with no messages', refused(422, { errors: {} })],
      ['a 500', refused(500, { detail: 'Object reference not set.' })],
    ])("shows the modal's message for %s", async (_case, error) => {
      // Arrange / Act
      await submitFailingWith(error)

      // Assert
      expect(mockMessageError).toHaveBeenCalledWith(
        'Failed to delete the item.',
      )
    })

    it('reads and does not log a refusal a slice wrapped as status and data', async () => {
      // Arrange
      const consoleError = vi
        .spyOn(console, 'error')
        .mockImplementation(() => {})
      const error = { status: 400, data: refused(400, { detail: 'No.' }) }

      // Act
      await submitFailingWith(error)

      // Assert
      expect(mockMessageError).toHaveBeenCalledWith('No.')
      expect(consoleError).not.toHaveBeenCalled()
    })

    it('leaves logging a refused response to the transport', async () => {
      // Arrange
      const consoleError = vi
        .spyOn(console, 'error')
        .mockImplementation(() => {})

      // Act
      await submitFailingWith(refused(400, { detail: 'No.' }))

      // Assert
      expect(consoleError).not.toHaveBeenCalled()
    })
  })

  describe('failed step', () => {
    const submitFailingWith = async (error: unknown) => {
      const { result } = renderHook(() =>
        useConfirmModal(
          createDefaultOptions({
            onSubmit: vi.fn().mockRejectedValue(error),
            errorMessage: 'Failed to delete the item.',
          }),
        ),
      )
      await act(async () => {
        await result.current.handleOk()
      })
    }

    it("shows the step's message instead of the modal's for a 500", async () => {
      // Arrange
      const failure = new SubmitStepError(
        refused(500, { detail: 'Object reference not set.' }),
        'Could not archive it.',
      )

      // Act
      await submitFailingWith(failure)

      // Assert
      expect(mockMessageError).toHaveBeenCalledWith('Could not archive it.')
    })

    it("still shows a 422's messages", async () => {
      // Arrange
      const failure = new SubmitStepError(
        refused(422, { errors: { Id: ['It has open work.'] } }),
        'Could not archive it.',
      )

      // Act
      await submitFailingWith(failure)

      // Assert
      expect(mockMessageError).toHaveBeenCalledWith('It has open work.')
    })

    it("still shows a 400's detail", async () => {
      // Arrange
      const failure = new SubmitStepError(
        refused(400, { detail: 'It is already archived.' }),
        'Could not archive it.',
      )

      // Act
      await submitFailingWith(failure)

      // Assert
      expect(mockMessageError).toHaveBeenCalledWith('It is already archived.')
    })

    it.each([
      ['a detail', refused(409, { detail: 'It was deleted.' })],
      [
        'a detail without a full stop',
        refused(409, { detail: 'It was deleted' }),
      ],
    ])('adds the note after %s', async (_case, error) => {
      // Arrange
      const failure = new SubmitStepError(
        error,
        'Could not delete it.',
        'It was archived first.',
      )

      // Act
      await submitFailingWith(failure)

      // Assert
      expect(mockMessageError).toHaveBeenCalledWith(
        'It was deleted. It was archived first.',
      )
    })

    it('logs what the step failed with when it is not a request failure', async () => {
      // Arrange
      const consoleError = vi
        .spyOn(console, 'error')
        .mockImplementation(() => {})
      const bug = new TypeError('roleIds is not iterable')

      // Act
      await submitFailingWith(new SubmitStepError(bug, 'Could not archive it.'))

      // Assert
      expect(consoleError).toHaveBeenCalledWith('handleOk error', bug)
      expect(mockMessageError).toHaveBeenCalledWith('Could not archive it.')
    })

    it('leaves logging a refused step to the transport', async () => {
      // Arrange
      const consoleError = vi
        .spyOn(console, 'error')
        .mockImplementation(() => {})

      // Act
      await submitFailingWith(
        new SubmitStepError(refused(500), 'Could not archive it.'),
      )

      // Assert
      expect(consoleError).not.toHaveBeenCalled()
    })
  })

  describe('handleCancel', () => {
    it('calls onCancel callback', () => {
      const onCancel = vi.fn()

      const { result } = renderHook(() =>
        useConfirmModal(createDefaultOptions({ onCancel })),
      )

      act(() => {
        result.current.handleCancel()
      })

      expect(onCancel).toHaveBeenCalled()
    })
  })
})
