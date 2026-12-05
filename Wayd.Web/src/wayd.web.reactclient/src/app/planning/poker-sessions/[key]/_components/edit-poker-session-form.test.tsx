import { render } from '@testing-library/react'
import type { ApiResponseError } from '@/src/services/api-fetch'
import type { UseModalFormOptions } from '@/src/hooks'
import {
  PokerSessionDetailsDto,
  Visibility,
} from '@/src/services/api/wayd.schemas'
import { formErrorFeedback } from '@/src/utils'
import EditPokerSessionForm from './edit-poker-session-form'

const mockSuccess = vi.fn()
const mockError = vi.fn()
// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: mockSuccess,
    error: mockError,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// Only the signed-in user the form reads; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    user: { employeeId: 'e-1' },
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

// Only the tokens the scale cards read.
vi.mock(import('@/src/components/contexts/theme'), () => ({
  default: (() => ({
    token: {},
  })) as unknown as typeof import('@/src/components/contexts/theme').default,
}))

// The access fields load employees and teams of their own; this suite is
// about where a failed save's errors go.
vi.mock(
  import('@/src/app/planning/poker-sessions/_components/session-access-fields'),
  () => ({
    default: (() =>
      null) as unknown as typeof import('@/src/app/planning/poker-sessions/_components/session-access-fields').default,
  }),
)

vi.mock(
  import('@/src/store/features/planning/estimation-scales-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetEstimationScalesQuery: (() => ({
      data: [],
      isLoading: false,
    })) as unknown as typeof import('@/src/store/features/planning/estimation-scales-api').useGetEstimationScalesQuery,
  }),
)

let mockSession: PokerSessionDetailsDto
const mockSetInvitees = vi.fn()
const mockSetFacilitators = vi.fn()
vi.mock(
  import('@/src/store/features/planning/poker-sessions-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useGetPokerSessionQuery: (() => ({
      data: mockSession,
      isLoading: false,
    })) as unknown as typeof import('@/src/store/features/planning/poker-sessions-api').useGetPokerSessionQuery,
    useUpdatePokerSessionMutation: (() => [
      vi.fn(),
    ]) as unknown as typeof import('@/src/store/features/planning/poker-sessions-api').useUpdatePokerSessionMutation,
    useSetPokerSessionVisibilityMutation: (() => [
      vi.fn(),
    ]) as unknown as typeof import('@/src/store/features/planning/poker-sessions-api').useSetPokerSessionVisibilityMutation,
    useSetPokerSessionInviteesMutation: (() => [
      mockSetInvitees,
    ]) as unknown as typeof import('@/src/store/features/planning/poker-sessions-api').useSetPokerSessionInviteesMutation,
    useSetPokerSessionFacilitatorsMutation: (() => [
      mockSetFacilitators,
    ]) as unknown as typeof import('@/src/store/features/planning/poker-sessions-api').useSetPokerSessionFacilitatorsMutation,
  }),
)

type Values = Record<string, unknown>

// The hook's handling of a failed submit has its own suite; this one checks
// that the form hands the hook what the mutation failed with, and where each
// call's errors belong.
const captured: { options?: UseModalFormOptions<Values> } = {}
vi.mock(import('@/src/hooks'), async (importOriginal) => {
  const { Form } = await vi.importActual<typeof import('antd')>('antd')
  return {
    ...(await importOriginal()),
    useModalForm: (<TValues,>(options: UseModalFormOptions<TValues>) => {
      captured.options = options as unknown as UseModalFormOptions<Values>
      const [form] = Form.useForm<TValues>()
      return {
        form,
        isOpen: true,
        isValid: true,
        isSaving: false,
        handleOk: vi.fn(),
        handleCancel: vi.fn(),
      }
    }) as unknown as typeof import('@/src/hooks').useModalForm,
  }
})

// Only what the form compares against; the rest of the session is not read.
const session = (visibility: Visibility) =>
  ({
    id: 'session-1',
    key: 7,
    name: 'Backlog refinement',
    status: 'Active',
    visibility,
    estimationScale: { id: 'scale-1' },
    rounds: [],
    facilitators: [{ id: 'e-1' }],
    invitedEmployees: [],
    invitedTeams: [],
  }) as unknown as PokerSessionDetailsDto

const invalid: ApiResponseError = {
  kind: 'api-response',
  status: 422,
  url: '/api/planning/poker-sessions/session-1',
  headers: {},
  errors: { 'EmployeeIds[1]': ['Employee e-2 is not active.'] },
}

const renderForm = () =>
  render(
    <EditPokerSessionForm
      sessionKey={7}
      onFormUpdate={vi.fn()}
      onFormCancel={vi.fn()}
    />,
  )

describe('EditPokerSessionForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    captured.options = undefined
  })

  it.each([
    [
      'the invitees',
      Visibility.Private,
      { facilitatorIds: ['e-1'], invitedEmployeeIds: ['e-9', 'e-2'] },
      mockSetInvitees,
      'invitedEmployeeIds',
    ],
    [
      'the facilitators',
      Visibility.Public,
      { facilitatorIds: ['e-1', 'e-2'] },
      mockSetFacilitators,
      'facilitatorIds',
    ],
  ])(
    "puts a failed save of %s's employee errors on its own field",
    async (_, visibility, changed, failingCall, field) => {
      // Arrange
      mockSession = session(visibility)
      failingCall.mockResolvedValue({ error: invalid })
      renderForm()
      const { onSubmit, fieldFor } = captured.options!

      // Act
      const result = onSubmit(
        {
          name: 'Backlog refinement',
          estimationScaleId: 'scale-1',
          visibility,
          ...changed,
        },
        // The form never reads the form instance it is handed.
        {} as Parameters<typeof onSubmit>[1],
      )
      await expect(result).rejects.toBe(invalid)
      const { fields } = formErrorFeedback(invalid, 'Failed.', { fieldFor })

      // Assert
      expect(fields).toEqual([
        expect.objectContaining({
          name: field,
          errors: ['Employee e-2 is not active.'],
        }),
      ])
      expect(mockSuccess).not.toHaveBeenCalled()
    },
  )
})
