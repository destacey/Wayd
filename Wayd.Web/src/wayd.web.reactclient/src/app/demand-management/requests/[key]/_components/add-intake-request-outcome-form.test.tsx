import React from 'react'
import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import {
  IntakeRequestDetailsDto,
  IntakeRequestOutcomeKind,
  ProjectDeliverableStatusAlias,
  StatusCategory,
} from '@/src/services/api/wayd.schemas'
import AddIntakeRequestOutcomeForm from './add-intake-request-outcome-form'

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

vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await (
    await import('@/src/hooks/use-modal-form-test-utils')
  ).alwaysValidModalForm(importOriginal)),
  // The search waits for typing to settle; the tests search at once.
  useDebounce: (<T,>(value: T) =>
    value) as typeof import('@/src/hooks').useDebounce,
}))

const mockAdd = vi.fn()
vi.mock(
  import('@/src/store/features/demand-management/demand-management-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useAddIntakeRequestOutcomeMutation: () => [mockAdd],
      useGetIntakeRequestProjectDeliverablesQuery: (args: unknown) =>
        mockProjectDeliverables(args),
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

const mockProjectDeliverables = vi.fn()

const mockSearchWorkItems = vi.fn()
vi.mock(
  import('@/src/store/features/work-management/workspace-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useSearchWorkItemsQuery: (term: string, options: { skip: boolean }) =>
        mockSearchWorkItems(term, options),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/work-management/workspace-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/work-management/workspace-api')
    >),
  }),
)

vi.mock(
  import('@/src/store/features/ppm/projects-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetProjectOptionsQuery: () => ({
        data: [
          { label: 'Atlas (ATLAS)', value: 'p-1' },
          { label: 'Borealis (BOREAL)', value: 'p-2' },
        ],
        isLoading: false,
      }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/ppm/projects-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/ppm/projects-api')
    >),
  }),
)

const request = {
  summary: { id: 'r-42', key: 42 },
  outcomes: [{ targetId: 'p-1', kind: IntakeRequestOutcomeKind.NewProject }],
  canChangeOutcomes: true,
} as unknown as IntakeRequestDetailsDto

const renderForm = (onFormComplete = vi.fn()) =>
  act(async () =>
    render(
      <AddIntakeRequestOutcomeForm
        request={request}
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    ),
  )

const openProjectPicker = async () => {
  const select = screen
    .getByText('Project')
    .closest('.ant-form-item')!
    .querySelector('input')!
  await userEvent.click(select)
}

describe('AddIntakeRequestOutcomeForm', () => {
  beforeEach(() => {
    mockAdd.mockReset()
    mockError.mockClear()
    mockProjectDeliverables.mockReset()
    mockProjectDeliverables.mockReturnValue({
      data: [
        {
          id: 'd-1',
          name: 'Customer portal',
          statusCategory: StatusCategory.Active,
          statusAlias: ProjectDeliverableStatusAlias.InProgress,
        },
        {
          id: 'd-2',
          name: 'Reports',
          statusCategory: StatusCategory.Proposed,
          statusAlias: ProjectDeliverableStatusAlias.NotStarted,
        },
      ],
      isFetching: false,
      isError: false,
    })
    mockSearchWorkItems.mockReset()
    mockSearchWorkItems.mockImplementation((term: string) => ({
      data:
        term === ''
          ? undefined
          : term === 'zzz'
            ? [{ id: 'w-3', key: 'APP-3', title: 'Unrelated' }]
            : [
                { id: 'w-1', key: 'APP-1', title: 'Already linked' },
                { id: 'w-2', key: 'APP-2', title: 'Export screen' },
              ],
      isFetching: false,
      isError: false,
    }))
  })

  const chooseWorkItemKind = async () => {
    await userEvent.click(screen.getByLabelText('Work item'))
  }

  const searchWorkItems = async (term: string) => {
    const select = screen
      .getByText('Work Item')
      .closest('.ant-form-item')!
      .querySelector('input')!
    await userEvent.click(select)
    await userEvent.type(select, term)
  }

  it('records a work item with no project and no note', async () => {
    // Arrange
    mockAdd.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    const onFormComplete = vi.fn()
    await renderForm(onFormComplete)
    await chooseWorkItemKind()
    await searchWorkItems('export')
    await userEvent.click(screen.getByTitle('APP-2 · Export screen'))

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Add' }))

    // Assert
    expect(mockAdd).toHaveBeenCalledWith({
      requestId: 'r-42',
      request: {
        kind: IntakeRequestOutcomeKind.WorkItem,
        projectId: undefined,
        workItemId: 'w-2',
        note: undefined,
      },
    })
    expect(onFormComplete).toHaveBeenCalled()
  })

  it('submits only the work item after switching from a chosen project', async () => {
    // Arrange
    mockAdd.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    await renderForm()
    await openProjectPicker()
    await userEvent.click(screen.getByTitle('Borealis (BOREAL)'))
    await chooseWorkItemKind()
    await searchWorkItems('export')
    await userEvent.click(screen.getByTitle('APP-2 · Export screen'))

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Add' }))

    // Assert
    expect(mockAdd).toHaveBeenCalledWith(
      expect.objectContaining({
        request: expect.objectContaining({
          kind: IntakeRequestOutcomeKind.WorkItem,
          projectId: undefined,
          workItemId: 'w-2',
        }),
      }),
    )
  })

  it('keeps naming the chosen work item when a later search does not return it', async () => {
    // Arrange
    await renderForm()
    await chooseWorkItemKind()
    await searchWorkItems('export')
    await userEvent.click(screen.getByTitle('APP-2 · Export screen'))

    // Act
    await searchWorkItems('zzz')

    // Assert
    expect(screen.getByTitle('APP-3 · Unrelated')).toBeInTheDocument()
    const workItemField = screen
      .getByText('Work Item')
      .closest('.ant-form-item')!
    expect(workItemField.querySelector('.ant-select-content')).toHaveAttribute(
      'title',
      'APP-2 · Export screen',
    )
  })

  it('searches work items only once something is typed, leaving out ones already linked', async () => {
    // Arrange
    const linked = {
      ...request,
      outcomes: [
        ...request.outcomes,
        { targetId: 'w-1', kind: IntakeRequestOutcomeKind.WorkItem },
      ],
    } as unknown as IntakeRequestDetailsDto
    await act(async () =>
      render(
        <AddIntakeRequestOutcomeForm
          request={linked}
          onFormComplete={vi.fn()}
          onFormCancel={vi.fn()}
        />,
      ),
    )
    await chooseWorkItemKind()

    // Act
    await searchWorkItems('app')

    // Assert
    expect(mockSearchWorkItems).toHaveBeenCalledWith('', { skip: true })
    expect(mockSearchWorkItems).toHaveBeenCalledWith('app', { skip: false })
    expect(screen.getByTitle('APP-2 · Export screen')).toBeInTheDocument()
    expect(screen.queryByTitle('APP-1 · Already linked')).toBeNull()
  })

  it('offers only projects the request does not already point at', async () => {
    // Arrange
    await renderForm()

    // Act
    await openProjectPicker()

    // Assert
    expect(screen.getByTitle('Borealis (BOREAL)')).toBeInTheDocument()
    expect(screen.queryByTitle('Atlas (ATLAS)')).not.toBeInTheDocument()
  })

  it('records a new project with no note', async () => {
    // Arrange
    mockAdd.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    const onFormComplete = vi.fn()
    await renderForm(onFormComplete)
    await openProjectPicker()
    await userEvent.click(screen.getByTitle('Borealis (BOREAL)'))

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Add' }))

    // Assert
    expect(mockAdd).toHaveBeenCalledWith({
      requestId: 'r-42',
      request: {
        kind: IntakeRequestOutcomeKind.NewProject,
        projectId: 'p-2',
        note: undefined,
      },
    })
    expect(onFormComplete).toHaveBeenCalled()
  })

  it('maps existing project scope to the project deliverables chosen', async () => {
    // Arrange
    mockAdd.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    await renderForm()
    await userEvent.click(
      screen.getByLabelText('Scope added to an existing project'),
    )
    await openProjectPicker()
    await userEvent.click(screen.getByTitle('Borealis (BOREAL)'))
    await userEvent.type(
      screen.getByLabelText('Note', { selector: 'textarea' }),
      'The export screen',
    )
    const picker = screen
      .getByText('Deliverables')
      .closest('.ant-form-item')!
      .querySelector('input')!
    await userEvent.click(picker)
    await userEvent.click(screen.getByTitle('Reports · Not Started'))

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Add' }))

    // Assert
    expect(mockProjectDeliverables).toHaveBeenCalledWith({
      requestId: 'r-42',
      projectId: 'p-2',
    })
    expect(mockAdd).toHaveBeenCalledWith({
      requestId: 'r-42',
      request: {
        kind: IntakeRequestOutcomeKind.ExistingProjectScope,
        projectId: 'p-2',
        note: 'The export screen',
        deliverableIds: ['d-2'],
      },
    })
  })

  it('does not offer deliverables for a new project', async () => {
    // Arrange
    await renderForm()

    // Act
    await openProjectPicker()
    await userEvent.click(screen.getByTitle('Borealis (BOREAL)'))

    // Assert
    expect(screen.queryByText('Deliverables')).toBeNull()
    expect(mockProjectDeliverables).not.toHaveBeenCalled()
  })

  it('maps existing project scope to deliverables with no note', async () => {
    // Arrange
    mockAdd.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    await renderForm()
    await userEvent.click(
      screen.getByLabelText('Scope added to an existing project'),
    )
    await openProjectPicker()
    await userEvent.click(screen.getByTitle('Borealis (BOREAL)'))
    const picker = screen
      .getByText('Deliverables')
      .closest('.ant-form-item')!
      .querySelector('input')!
    await userEvent.click(picker)
    await userEvent.click(screen.getByTitle('Reports · Not Started'))

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Add' }))

    // Assert
    expect(mockAdd).toHaveBeenCalledWith({
      requestId: 'r-42',
      request: {
        kind: IntakeRequestOutcomeKind.ExistingProjectScope,
        projectId: 'p-2',
        note: undefined,
        deliverableIds: ['d-2'],
      },
    })
  })

  it('refuses existing project scope with neither deliverables nor a note', async () => {
    // Arrange
    await renderForm()
    await userEvent.click(
      screen.getByLabelText('Scope added to an existing project'),
    )
    await openProjectPicker()
    await userEvent.click(screen.getByTitle('Borealis (BOREAL)'))

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Add' }))

    // Assert
    expect(
      await screen.findByText(
        'Choose the deliverables that meet this request, or say what the project absorbed from it.',
      ),
    ).toBeInTheDocument()
    expect(mockAdd).not.toHaveBeenCalled()
  })

  const addNewProject = async () => {
    await openProjectPicker()
    await userEvent.click(screen.getByTitle('Borealis (BOREAL)'))
    await act(async () => {
      await userEvent.click(screen.getByRole('button', { name: 'Add' }))
    })
  }

  it('marks the field a 422 names', async () => {
    // Arrange
    mockAdd.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { ProjectId: ['That project is closed.'] },
          }),
        ),
    })
    const onFormComplete = vi.fn()
    await renderForm(onFormComplete)

    // Act
    await addNewProject()

    // Assert
    expect(
      await screen.findByText('That project is closed.'),
    ).toBeInTheDocument()
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(failedSubmits('Failed to add the outcome.'))(
    'stays open when the add fails: %s',
    async (_, error, shown) => {
      // Arrange
      mockAdd.mockReturnValue({ unwrap: () => Promise.reject(error) })
      const onFormComplete = vi.fn()
      await renderForm(onFormComplete)

      // Act
      await addNewProject()

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(onFormComplete).not.toHaveBeenCalled()
    },
  )
})
