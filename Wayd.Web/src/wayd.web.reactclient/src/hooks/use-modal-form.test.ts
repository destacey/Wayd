// @vitest-environment jsdom
import { renderHook, act } from '@testing-library/react'
import type { ApiResponseError } from '../services/api-response-error'
import { markUnreachable } from '../services/request-failures'
import { rangeErrorsOn } from '../utils/problem-details'
import { SubmitStepError } from './submit-step-error'
import useModalForm from './use-modal-form'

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

// Mock Ant Design Form.useForm and Form.useWatch
const mockValidateFields = vi.fn()
const mockResetFields = vi.fn()
const mockSetFields = vi.fn()
// The fields the form has registered, as antd reports them.
const mockGetFieldsError = vi.fn(() => [
  { name: ['name'], errors: [], warnings: [] },
  { name: ['value'], errors: [], warnings: [] },
  { name: ['dates'], errors: [], warnings: [] },
])

vi.mock('antd', () => ({
  Form: {
    useForm: () => [
      {
        validateFields: mockValidateFields,
        resetFields: mockResetFields,
        setFields: mockSetFields,
        getFieldsError: mockGetFieldsError,
      },
    ],
    useWatch: () => undefined,
  },
}))

interface TestFormValues {
  name: string
  value: number
}

const refused = (
  status: number,
  problem: Partial<ApiResponseError> = {},
): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/things',
  headers: {},
  ...problem,
})

const createDefaultOptions = (overrides = {}) => ({
  onSubmit: vi.fn().mockResolvedValue(true),
  onComplete: vi.fn(),
  onCancel: vi.fn(),
  ...overrides,
})

describe('useModalForm', () => {
  beforeEach(() => {
    mockHasPermissionClaim.mockReturnValue(true)
    // Default: validation fails (empty form)
    mockValidateFields.mockRejectedValue(new Error('Required'))
  })

  describe('initial state', () => {
    it('returns a form instance', () => {
      const { result } = renderHook(() =>
        useModalForm<TestFormValues>(createDefaultOptions()),
      )

      expect(result.current.form).toBeDefined()
      expect(result.current.form.validateFields).toBeDefined()
      expect(result.current.form.resetFields).toBeDefined()
    })

    it('starts with isValid false', () => {
      const { result } = renderHook(() =>
        useModalForm<TestFormValues>(createDefaultOptions()),
      )

      expect(result.current.isValid).toBe(false)
    })

    it('starts with isSaving false', () => {
      const { result } = renderHook(() =>
        useModalForm<TestFormValues>(createDefaultOptions()),
      )

      expect(result.current.isSaving).toBe(false)
    })

    it('starts with isOpen true when no permission is provided', () => {
      const { result } = renderHook(() =>
        useModalForm<TestFormValues>(createDefaultOptions()),
      )

      expect(result.current.isOpen).toBe(true)
    })

    it('returns handler functions', () => {
      const { result } = renderHook(() =>
        useModalForm<TestFormValues>(createDefaultOptions()),
      )

      expect(typeof result.current.handleOk).toBe('function')
      expect(typeof result.current.handleCancel).toBe('function')
    })
  })

  describe('permission gate', () => {
    it('sets isOpen true when permission claim is granted', () => {
      mockHasPermissionClaim.mockReturnValue(true)

      const { result } = renderHook(() =>
        useModalForm<TestFormValues>(
          createDefaultOptions({ permission: 'Permissions.Test.Create' }),
        ),
      )

      expect(result.current.isOpen).toBe(true)
      expect(mockHasPermissionClaim).toHaveBeenCalledWith(
        'Permissions.Test.Create',
      )
    })

    it('sets isOpen false when permission claim is denied', () => {
      mockHasPermissionClaim.mockReturnValue(false)

      const { result } = renderHook(() =>
        useModalForm<TestFormValues>(
          createDefaultOptions({ permission: 'Permissions.Test.Create' }),
        ),
      )

      expect(result.current.isOpen).toBe(false)
    })

    it('calls onCancel when permission is denied', () => {
      mockHasPermissionClaim.mockReturnValue(false)
      const onCancel = vi.fn()

      renderHook(() =>
        useModalForm<TestFormValues>(
          createDefaultOptions({
            permission: 'Permissions.Test.Create',
            onCancel,
          }),
        ),
      )

      expect(onCancel).toHaveBeenCalled()
    })

    it('shows error toast when permission is denied', () => {
      mockHasPermissionClaim.mockReturnValue(false)

      renderHook(() =>
        useModalForm<TestFormValues>(
          createDefaultOptions({ permission: 'Permissions.Test.Create' }),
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
        useModalForm<TestFormValues>(
          createDefaultOptions({
            permission: 'Permissions.Test.Create',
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

      renderHook(() =>
        useModalForm<TestFormValues>(createDefaultOptions({ onCancel })),
      )

      expect(onCancel).not.toHaveBeenCalled()
      expect(mockMessageError).not.toHaveBeenCalled()
    })
  })

  describe('validation via useWatch', () => {
    it('sets isValid true when validation passes', async () => {
      mockValidateFields.mockResolvedValue({})

      const { result } = renderHook(() =>
        useModalForm<TestFormValues>(createDefaultOptions()),
      )

      // useEffect runs after render — wait for it
      await act(async () => {})

      expect(result.current.isValid).toBe(true)
    })

    it('sets isValid false when validation fails', async () => {
      mockValidateFields.mockRejectedValue(new Error('Validation failed'))

      const { result } = renderHook(() =>
        useModalForm<TestFormValues>(createDefaultOptions()),
      )

      await act(async () => {})

      expect(result.current.isValid).toBe(false)
    })

    it('validates again when a run is rejected as out of date, rather than counting it as invalid', async () => {
      // Arrange — Ant Design rejects a run with outOfDate when another
      // validation started while it was in flight. Every run the effects start
      // is rejected that way, so only a retry can find the form valid.
      let effectsHaveRun = false
      mockValidateFields.mockImplementation(() =>
        effectsHaveRun
          ? Promise.resolve({})
          : Promise.reject({ errorFields: [], outOfDate: true }),
      )

      // Act
      const { result } = renderHook(() =>
        useModalForm<TestFormValues>(createDefaultOptions()),
      )
      effectsHaveRun = true
      await act(async () => {})

      // Assert
      expect(result.current.isValid).toBe(true)
    })

    it('calls validateFields with validateOnly option', async () => {
      mockValidateFields.mockResolvedValue({})

      renderHook(() => useModalForm<TestFormValues>(createDefaultOptions()))

      await act(async () => {})

      expect(mockValidateFields).toHaveBeenCalledWith({
        validateOnly: true,
      })
    })
  })

  describe('handleOk', () => {
    it('validates the form before submitting', async () => {
      const values = { name: 'test', value: 42 }
      mockValidateFields.mockResolvedValue(values)
      const onSubmit = vi.fn().mockResolvedValue(true)

      const { result } = renderHook(() =>
        useModalForm<TestFormValues>(createDefaultOptions({ onSubmit })),
      )

      await act(async () => {
        await result.current.handleOk()
      })

      expect(mockValidateFields).toHaveBeenCalled()
    })

    it('calls onSubmit with validated values and form instance', async () => {
      const values = { name: 'test', value: 42 }
      mockValidateFields.mockResolvedValue(values)
      const onSubmit = vi.fn().mockResolvedValue(true)

      const { result } = renderHook(() =>
        useModalForm<TestFormValues>(createDefaultOptions({ onSubmit })),
      )

      await act(async () => {
        await result.current.handleOk()
      })

      expect(onSubmit).toHaveBeenCalledWith(values, result.current.form)
    })

    it('resets form and calls onComplete when onSubmit returns true', async () => {
      mockValidateFields.mockResolvedValue({ name: 'test', value: 1 })
      const onSubmit = vi.fn().mockResolvedValue(true)
      const onComplete = vi.fn()

      const { result } = renderHook(() =>
        useModalForm<TestFormValues>(
          createDefaultOptions({ onSubmit, onComplete }),
        ),
      )

      await act(async () => {
        await result.current.handleOk()
      })

      expect(mockResetFields).toHaveBeenCalled()
      expect(onComplete).toHaveBeenCalled()
    })

    it('does not reset form or call onComplete when onSubmit returns false', async () => {
      mockValidateFields.mockResolvedValue({ name: 'test', value: 1 })
      const onSubmit = vi.fn().mockResolvedValue(false)
      const onComplete = vi.fn()

      const { result } = renderHook(() =>
        useModalForm<TestFormValues>(
          createDefaultOptions({ onSubmit, onComplete }),
        ),
      )

      await act(async () => {
        await result.current.handleOk()
      })

      expect(mockResetFields).not.toHaveBeenCalled()
      expect(onComplete).not.toHaveBeenCalled()
    })

    it('sets isSaving to true while submitting', async () => {
      let resolveFn: (value: boolean) => void
      const submitPromise = new Promise<boolean>((resolve) => {
        resolveFn = resolve
      })
      mockValidateFields.mockResolvedValue({ name: 'test', value: 1 })
      const onSubmit = vi.fn().mockReturnValue(submitPromise)

      const { result } = renderHook(() =>
        useModalForm<TestFormValues>(createDefaultOptions({ onSubmit })),
      )

      // Start the submit
      let okPromise: Promise<void>
      act(() => {
        okPromise = result.current.handleOk()
      })

      // isSaving should be true while the promise is pending
      expect(result.current.isSaving).toBe(true)

      // Resolve the submit
      await act(async () => {
        resolveFn!(true)
        await okPromise
      })

      expect(result.current.isSaving).toBe(false)
    })

    it('sets isSaving back to false after submit failure', async () => {
      vi.spyOn(console, 'error').mockImplementation(() => {})
      mockValidateFields.mockResolvedValue({ name: 'test', value: 1 })
      const onSubmit = vi.fn().mockRejectedValue(new Error('API error'))

      const { result } = renderHook(() =>
        useModalForm<TestFormValues>(createDefaultOptions({ onSubmit })),
      )

      await act(async () => {
        await result.current.handleOk()
      })

      expect(result.current.isSaving).toBe(false)
    })

    it('shows default error message when onSubmit throws', async () => {
      vi.spyOn(console, 'error').mockImplementation(() => {})
      mockValidateFields.mockResolvedValue({ name: 'test', value: 1 })
      const onSubmit = vi.fn().mockRejectedValue(new Error('API error'))

      const { result } = renderHook(() =>
        useModalForm<TestFormValues>(createDefaultOptions({ onSubmit })),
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
      mockValidateFields.mockResolvedValue({ name: 'test', value: 1 })
      const onSubmit = vi.fn().mockRejectedValue(new Error('API error'))

      const { result } = renderHook(() =>
        useModalForm<TestFormValues>(
          createDefaultOptions({
            onSubmit,
            errorMessage: 'Failed to save the item.',
          }),
        ),
      )

      await act(async () => {
        await result.current.handleOk()
      })

      expect(mockMessageError).toHaveBeenCalledWith('Failed to save the item.')
    })

    it('does not show error toast for client-side validation failures', async () => {
      mockValidateFields.mockRejectedValue({
        errorFields: [{ name: ['name'], errors: ['Required'] }],
      })

      const { result } = renderHook(() =>
        useModalForm<TestFormValues>(createDefaultOptions()),
      )

      await act(async () => {
        await result.current.handleOk()
      })

      expect(mockMessageError).not.toHaveBeenCalled()
    })

    it('sets isSaving back to false after client-side validation failure', async () => {
      mockValidateFields.mockRejectedValue({
        errorFields: [{ name: ['name'], errors: ['Required'] }],
      })

      const { result } = renderHook(() =>
        useModalForm<TestFormValues>(createDefaultOptions()),
      )

      await act(async () => {
        await result.current.handleOk()
      })

      expect(result.current.isSaving).toBe(false)
    })
  })

  describe('failed submit', () => {
    beforeEach(() => {
      vi.clearAllMocks()
      mockValidateFields.mockResolvedValue({ name: 'test', value: 1 })
    })

    const submitFailingWith = async (error: unknown, overrides = {}) => {
      const onSubmit = vi.fn().mockRejectedValue(error)
      const onComplete = vi.fn()
      const { result } = renderHook(() =>
        useModalForm<TestFormValues>(
          createDefaultOptions({
            onSubmit,
            onComplete,
            errorMessage: 'Failed to save the item.',
            ...overrides,
          }),
        ),
      )
      await act(async () => {
        await result.current.handleOk()
      })
      return { onComplete }
    }

    it('marks the fields a 422 names and shows the validation toast', async () => {
      // Arrange
      const error = refused(422, {
        detail: 'One or more validation errors occurred.',
        errors: { Name: ['Name is required.'] },
      })

      // Act
      const { onComplete } = await submitFailingWith(error)

      // Assert
      expect(mockSetFields).toHaveBeenCalledTimes(1)
      expect(mockSetFields.mock.calls[0][0]).toContainEqual({
        name: 'name',
        errors: ['Name is required.'],
      })
      expect(mockMessageError).toHaveBeenCalledWith(
        'Correct the validation error(s) to continue.',
      )
      expect(onComplete).not.toHaveBeenCalled()
      expect(mockResetFields).not.toHaveBeenCalled()
    })

    it('places a 422 error through fieldFor', async () => {
      // Arrange
      const error = refused(422, {
        errors: { End: ['End must follow Start.'] },
      })

      // Act
      await submitFailingWith(error, { fieldFor: rangeErrorsOn('dates') })

      // Assert
      expect(mockSetFields).toHaveBeenCalledWith([
        { name: 'dates', errors: ['End must follow Start.'] },
      ])
    })

    it("shows a 400's detail instead of the form's message", async () => {
      // Arrange
      const error = refused(400, { detail: 'The roadmap is archived.' })

      // Act
      await submitFailingWith(error)

      // Assert
      expect(mockMessageError).toHaveBeenCalledWith('The roadmap is archived.')
      expect(mockSetFields).not.toHaveBeenCalled()
    })

    it("shows a 409's detail instead of the form's message", async () => {
      // Arrange
      const error = refused(409, {
        detail: 'The roadmap was changed by someone else.',
      })

      // Act
      await submitFailingWith(error)

      // Assert
      expect(mockMessageError).toHaveBeenCalledWith(
        'The roadmap was changed by someone else.',
      )
    })

    it("shows a 422's own messages when it names none of the form's fields", async () => {
      // Arrange
      const error = refused(422, {
        errors: { Id: ['The id does not match the route.'] },
      })

      // Act
      await submitFailingWith(error)

      // Assert
      expect(mockSetFields).not.toHaveBeenCalled()
      expect(mockMessageError).toHaveBeenCalledWith(
        'The id does not match the route.',
      )
    })

    it('reads and does not log a refusal a slice wrapped as status and data', async () => {
      // Arrange
      const consoleError = vi
        .spyOn(console, 'error')
        .mockImplementation(() => {})
      const error = {
        status: 400,
        data: refused(400, { detail: 'The roadmap is archived.' }),
      }

      // Act
      await submitFailingWith(error)

      // Assert
      expect(mockMessageError).toHaveBeenCalledWith('The roadmap is archived.')
      expect(consoleError).not.toHaveBeenCalled()
    })

    it("shows the form's message for a 5xx", async () => {
      // Arrange
      const error = refused(500, { detail: 'Object reference not set.' })

      // Act
      await submitFailingWith(error)

      // Assert
      expect(mockMessageError).toHaveBeenCalledWith('Failed to save the item.')
      expect(mockSetFields).not.toHaveBeenCalled()
    })

    it('leaves logging a refused response or a network failure to the transport', async () => {
      // Arrange
      const consoleError = vi
        .spyOn(console, 'error')
        .mockImplementation(() => {})

      // Act
      await submitFailingWith(refused(400, { detail: 'No.' }))
      await submitFailingWith(markUnreachable(new TypeError('Failed to fetch')))

      // Assert
      expect(consoleError).not.toHaveBeenCalled()
    })

    it("shows a failed step's own message with its note", async () => {
      // Arrange
      const error = new SubmitStepError(
        refused(500),
        'Failed to save the details.',
        'The name was saved.',
      )

      // Act
      await submitFailingWith(error)

      // Assert
      expect(mockMessageError).toHaveBeenCalledWith(
        'Failed to save the details. The name was saved.',
      )
    })

    it("shows a failed step's 400 detail, ended as a sentence, with its note", async () => {
      // Arrange
      const error = new SubmitStepError(
        refused(400, { detail: 'The roadmap is archived' }),
        'Failed to save the details.',
        'The name was saved.',
      )

      // Act
      await submitFailingWith(error)

      // Assert
      expect(mockMessageError).toHaveBeenCalledWith(
        'The roadmap is archived. The name was saved.',
      )
    })

    it("marks the fields a failed step's 422 names", async () => {
      // Arrange
      const error = new SubmitStepError(
        refused(422, { errors: { Name: ['Name is taken.'] } }),
        'Failed to save the details.',
      )

      // Act
      await submitFailingWith(error)

      // Assert
      expect(mockSetFields.mock.calls[0][0]).toContainEqual({
        name: 'name',
        errors: ['Name is taken.'],
      })
      expect(mockMessageError).toHaveBeenCalledWith(
        'Correct the validation error(s) to continue.',
      )
    })

    it('does not log a failed step the transport already logged', async () => {
      // Arrange
      const consoleError = vi
        .spyOn(console, 'error')
        .mockImplementation(() => {})

      // Act
      await submitFailingWith(
        new SubmitStepError(refused(500), 'Failed to save the details.'),
      )

      // Assert
      expect(consoleError).not.toHaveBeenCalled()
    })

    it('logs an error the transport never saw, such as a bug in onSubmit', async () => {
      // Arrange
      const consoleError = vi
        .spyOn(console, 'error')
        .mockImplementation(() => {})
      const bug = new TypeError(
        "Cannot read properties of undefined (reading 'id')",
      )

      // Act
      await submitFailingWith(bug)

      // Assert
      expect(consoleError).toHaveBeenCalledWith('handleOk error', bug)
      expect(mockMessageError).toHaveBeenCalledWith('Failed to save the item.')
    })
  })

  describe('handleCancel', () => {
    it('resets the form', () => {
      const { result } = renderHook(() =>
        useModalForm<TestFormValues>(createDefaultOptions()),
      )

      act(() => {
        result.current.handleCancel()
      })

      expect(mockResetFields).toHaveBeenCalled()
    })

    it('calls onCancel callback', () => {
      const onCancel = vi.fn()

      const { result } = renderHook(() =>
        useModalForm<TestFormValues>(createDefaultOptions({ onCancel })),
      )

      act(() => {
        result.current.handleCancel()
      })

      expect(onCancel).toHaveBeenCalled()
    })
  })
})
