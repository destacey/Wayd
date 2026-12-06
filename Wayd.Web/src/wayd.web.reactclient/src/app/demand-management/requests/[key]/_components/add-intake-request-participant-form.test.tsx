import React from 'react'
import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import { IntakeRequestDetailsDto } from '@/src/services/api/wayd.schemas'
import AddIntakeRequestParticipantForm from './add-intake-request-participant-form'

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

const mockAdd = vi.fn()
vi.mock(
  import('@/src/store/features/demand-management/demand-management-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useAddIntakeRequestParticipantMutation: () => [mockAdd],
      useGetIntakeEmployeeOptionsQuery: () => ({
        data: [
          { id: 'e-1', key: 1, name: 'Avery Requester' },
          { id: 'e-2', key: 2, name: 'Blake Submitter' },
          { id: 'e-3', key: 3, name: 'Casey Participant' },
          { id: 'e-4', key: 4, name: 'Drew Newcomer' },
        ],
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

const request = {
  summary: {
    id: 'r-42',
    key: 42,
    requester: { id: 'e-1', key: 1, name: 'Avery Requester' },
  },
  substance: {
    submittedBy: { id: 'e-2', key: 2, name: 'Blake Submitter' },
    participants: [
      {
        employee: { id: 'e-3', key: 3, name: 'Casey Participant' },
        addedOn: new Date(),
      },
    ],
  },
  canAddParticipants: true,
} as unknown as IntakeRequestDetailsDto

const openPicker = async () => {
  const select = screen
    .getByText('Person')
    .closest('.ant-form-item')!
    .querySelector('input')!
  await userEvent.click(select)
}

describe('AddIntakeRequestParticipantForm', () => {
  beforeEach(() => {
    mockAdd.mockReset()
    mockError.mockClear()
  })

  it('offers only people who are not already on the request', async () => {
    // Arrange
    await act(async () =>
      render(
        <AddIntakeRequestParticipantForm
          request={request}
          onFormComplete={vi.fn()}
          onFormCancel={vi.fn()}
        />,
      ),
    )

    // Act
    await openPicker()

    // Assert
    expect(screen.getByTitle('Drew Newcomer')).toBeInTheDocument()
    expect(screen.queryByTitle('Avery Requester')).not.toBeInTheDocument()
    expect(screen.queryByTitle('Blake Submitter')).not.toBeInTheDocument()
    expect(screen.queryByTitle('Casey Participant')).not.toBeInTheDocument()
  })

  it('adds the chosen person to the request', async () => {
    // Arrange
    mockAdd.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    const onFormComplete = vi.fn()
    await act(async () =>
      render(
        <AddIntakeRequestParticipantForm
          request={request}
          onFormComplete={onFormComplete}
          onFormCancel={vi.fn()}
        />,
      ),
    )
    await openPicker()
    await userEvent.click(screen.getByTitle('Drew Newcomer'))

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Add' }))

    // Assert
    expect(mockAdd).toHaveBeenCalledWith({
      requestId: 'r-42',
      employeeId: 'e-4',
    })
    expect(onFormComplete).toHaveBeenCalled()
  })

  it('marks the field a 422 names', async () => {
    // Arrange
    mockAdd.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { EmployeeId: ['That person cannot see this request.'] },
          }),
        ),
    })
    await act(async () =>
      render(
        <AddIntakeRequestParticipantForm
          request={request}
          onFormComplete={vi.fn()}
          onFormCancel={vi.fn()}
        />,
      ),
    )
    await openPicker()
    await userEvent.click(screen.getByTitle('Drew Newcomer'))

    // Act
    await act(async () => {
      await userEvent.click(screen.getByRole('button', { name: 'Add' }))
    })

    // Assert
    expect(
      await screen.findByText('That person cannot see this request.'),
    ).toBeInTheDocument()
  })

  it.each(failedSubmits('Failed to add the participant.'))(
    'stays open when the save fails: %s',
    async (_, error, shown) => {
      // Arrange
      mockAdd.mockReturnValue({ unwrap: () => Promise.reject(error) })
      await act(async () =>
        render(
          <AddIntakeRequestParticipantForm
            request={request}
            onFormComplete={vi.fn()}
            onFormCancel={vi.fn()}
          />,
        ),
      )
      await openPicker()
      await userEvent.click(screen.getByTitle('Drew Newcomer'))

      // Act
      await act(async () => {
        await userEvent.click(screen.getByRole('button', { name: 'Add' }))
      })

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockError).toHaveBeenCalledTimes(1)
    },
  )
})
