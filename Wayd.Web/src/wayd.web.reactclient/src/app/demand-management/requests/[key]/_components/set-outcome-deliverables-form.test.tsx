import React from 'react'
import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import {
  IntakeRequestOutcomeDto,
  IntakeRequestOutcomeKind,
  ProjectDeliverableStatusAlias,
  StatusCategory,
} from '@/src/services/api/wayd.schemas'
import SetOutcomeDeliverablesForm from './set-outcome-deliverables-form'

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

const mockSet = vi.fn()
vi.mock(
  import('@/src/store/features/demand-management/demand-management-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useSetIntakeRequestOutcomeDeliverablesMutation: () => [mockSet],
      useGetIntakeRequestProjectDeliverablesQuery: () => ({
        data: [
          {
            id: 'd-2',
            name: 'Reports',
            statusCategory: StatusCategory.Proposed,
            statusAlias: ProjectDeliverableStatusAlias.NotStarted,
          },
        ],
        isFetching: false,
        isError: false,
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

const outcome = {
  kind: IntakeRequestOutcomeKind.ExistingProjectScope,
  targetId: 'p-1',
  project: { id: 'p-1', key: 'ATLAS', name: 'Atlas' },
  // Deleted from the project since it was mapped, so the picker no longer offers it.
  deliverables: [{ id: 'd-gone', isOnProject: false }],
} as unknown as IntakeRequestOutcomeDto

const renderForm = (onFormComplete = vi.fn(), shown = outcome) =>
  act(async () =>
    render(
      <SetOutcomeDeliverablesForm
        requestId="r-42"
        outcome={shown}
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    ),
  )

describe('SetOutcomeDeliverablesForm', () => {
  beforeEach(() => {
    mockSet.mockReset()
    mockError.mockReset()
  })

  it('sends the outcome whole mapping with the mapping it opened on, keeping a deleted deliverable', async () => {
    // Arrange
    mockSet.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    const onFormComplete = vi.fn()
    await renderForm(onFormComplete)
    expect(screen.getByText('Deleted from the project')).toBeInTheDocument()
    const picker = screen
      .getByText('Deliverables')
      .closest('.ant-form-item')!
      .querySelector('input')!
    await userEvent.click(picker)
    await userEvent.click(screen.getByTitle('Reports · Not Started'))

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockSet).toHaveBeenCalledWith({
      requestId: 'r-42',
      targetId: 'p-1',
      deliverableIds: ['d-gone', 'd-2'],
      expectedDeliverableIds: ['d-gone'],
    })
    expect(onFormComplete).toHaveBeenCalled()
  })

  it('refuses to leave an outcome with no note mapped to nothing', async () => {
    // Arrange
    await renderForm(vi.fn(), { ...outcome, note: undefined, deliverables: [] })

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockSet).not.toHaveBeenCalled()
    expect(
      await screen.findByText(/This outcome has no note/),
    ).toBeInTheDocument()
  })

  it('refuses to leave an outcome with no note mapped only to deliverables deleted from the project', async () => {
    // Arrange
    await renderForm(vi.fn(), { ...outcome, note: undefined })

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockSet).not.toHaveBeenCalled()
    expect(
      await screen.findByText(/This outcome has no note/),
    ).toBeInTheDocument()
  })

  it('clears the mapping of an outcome with a note', async () => {
    // Arrange
    mockSet.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    await renderForm(vi.fn(), {
      ...outcome,
      note: 'The export screen',
      deliverables: [],
    })

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockSet).toHaveBeenCalledWith(
      expect.objectContaining({ deliverableIds: [] }),
    )
  })

  it('closes and says why when another change landed first', async () => {
    // Arrange
    mockSet.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({ status: 409, detail: 'The deliverables changed.' }),
        ),
    })
    const onFormComplete = vi.fn()
    await renderForm(onFormComplete, { ...outcome, note: 'Export' })

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockError).toHaveBeenCalledWith('The deliverables changed.')
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onFormComplete).toHaveBeenCalled()
  })

  it.each(
    failedSubmits('Failed to update the deliverables.').filter(
      ([, error]) => error.status !== 409,
    ),
  )(
    'stays open when any other failure ends the save: %s',
    async (_, error, shown) => {
      // Arrange
      mockSet.mockReturnValue({ unwrap: () => Promise.reject(error) })
      const onFormComplete = vi.fn()
      await renderForm(onFormComplete, { ...outcome, note: 'Export' })

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Save' }))

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(onFormComplete).not.toHaveBeenCalled()
    },
  )
})
