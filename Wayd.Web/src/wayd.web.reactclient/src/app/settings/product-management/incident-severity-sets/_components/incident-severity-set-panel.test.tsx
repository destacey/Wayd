import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import { IncidentSeveritySetDto } from '@/src/services/api/wayd.schemas'
import {
  CreateIncidentSeveritySetForm,
  IncidentSeveritySetPanel,
} from './incident-severity-set-panel'

const set = {
  id: 'set-1',
  name: 'Four levels',
  description: 'Our scale.',
  isSystem: false,
  isActive: true,
  isSelected: false,
  levels: [
    { id: 'level-1', name: 'Critical', color: '#E07A4C' },
    { id: 'level-2', name: 'High', color: '#D4A017' },
  ],
} as unknown as IncidentSeveritySetDto

const updateSet = vi.fn()
const deleteSet = vi.fn()
const createSet = vi.fn()
const mockSuccess = vi.fn()
const mockError = vi.fn()

// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: mockSuccess,
    error: mockError,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// Only the permission check the components make; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

// The color picker has its own suite and needs a layout jsdom lacks.
vi.mock(import('@/src/components/common/wayd-color-picker'), () => ({
  default: (() => (
    <span />
  )) as unknown as typeof import('@/src/components/common/wayd-color-picker').default,
}))

vi.mock(
  import('@/src/store/features/product-management/incident-severity-sets-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useUpdateIncidentSeveritySetMutation: (() => [
      updateSet,
      { isLoading: false },
    ]) as unknown as typeof import('@/src/store/features/product-management/incident-severity-sets-api').useUpdateIncidentSeveritySetMutation,
    useSetIncidentSeveritySetActiveStatusMutation: (() => [
      vi.fn(),
    ]) as unknown as typeof import('@/src/store/features/product-management/incident-severity-sets-api').useSetIncidentSeveritySetActiveStatusMutation,
    useDeleteIncidentSeveritySetMutation: (() => [
      deleteSet,
      { isLoading: false },
    ]) as unknown as typeof import('@/src/store/features/product-management/incident-severity-sets-api').useDeleteIncidentSeveritySetMutation,
    useCreateIncidentSeveritySetMutation: (() => [
      createSet,
      { isLoading: false },
    ]) as unknown as typeof import('@/src/store/features/product-management/incident-severity-sets-api').useCreateIncidentSeveritySetMutation,
  }),
)

const renderPanel = (isCurrent = true) => {
  const onChanged = vi.fn()
  const onDeleted = vi.fn()
  render(
    <IncidentSeveritySetPanel
      set={set}
      isCurrent={isCurrent}
      onChanged={onChanged}
      onDeleted={onDeleted}
    />,
  )
  return { onChanged, onDeleted }
}

const saveLevels = () =>
  userEvent.click(screen.getByRole('button', { name: 'Save levels' }))

beforeEach(() => {
  vi.clearAllMocks()
  updateSet.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  deleteSet.mockReturnValue({ unwrap: () => Promise.resolve(null) })
  createSet.mockReturnValue({ unwrap: () => Promise.resolve('set-2') })
})

describe('IncidentSeveritySetPanel levels', () => {
  it('saves every level', async () => {
    // Arrange
    const { onChanged } = renderPanel()

    // Act
    await saveLevels()

    // Assert
    await waitFor(() => expect(onChanged).toHaveBeenCalled())
    expect(updateSet).toHaveBeenCalledWith(
      expect.objectContaining({
        id: 'set-1',
        levels: [
          { id: 'level-1', name: 'Critical', color: '#E07A4C' },
          { id: 'level-2', name: 'High', color: '#D4A017' },
        ],
      }),
    )
  })

  it('marks the level a 422 names', async () => {
    // Arrange
    updateSet.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { 'Levels[1].Name': ['Level names must be unique.'] },
          }),
        ),
    })
    renderPanel()

    // Act
    await saveLevels()

    // Assert
    expect(
      await screen.findByText('Level names must be unique.'),
    ).toBeInTheDocument()
    expect(screen.getByLabelText('Level 2 name')).toHaveClass(
      'ant-input-status-error',
    )
    expect(screen.getByLabelText('Level 1 name')).not.toHaveClass(
      'ant-input-status-error',
    )
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
  })

  it('shows the messages of a 422 that names no level', async () => {
    // Arrange
    updateSet.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { Levels: ['A set needs at least two levels.'] },
          }),
        ),
    })
    renderPanel()

    // Act
    await saveLevels()

    // Assert
    await waitFor(() =>
      expect(mockError).toHaveBeenCalledWith(
        'A set needs at least two levels.',
      ),
    )
  })

  it.each(failedSubmits('Could not update severity set'))(
    '%s',
    async (_case, error, toast) => {
      // Arrange
      updateSet.mockReturnValue({ unwrap: () => Promise.reject(error) })
      const { onChanged } = renderPanel()

      // Act
      await saveLevels()

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(updateSet).toHaveBeenCalled()
      expect(onChanged).not.toHaveBeenCalled()
    },
  )

  it('offers Save only on the current copy of the set', () => {
    // Arrange — Save sends every level, so saving a copy left from before a
    // reload, or one being replaced, would undo what the reload brought.
    // Act
    renderPanel(false)

    // Assert
    expect(screen.getByRole('button', { name: 'Save levels' })).toBeDisabled()
  })
})

describe('IncidentSeveritySetPanel delete', () => {
  const confirmDelete = async () => {
    await userEvent.click(screen.getByRole('button', { name: 'Delete' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.click(
      within(dialog).getByRole('button', { name: 'Delete' }),
    )
  }

  it('deletes only once confirmed', async () => {
    // Arrange
    const { onDeleted } = renderPanel()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Delete' }))

    // Assert
    expect(await screen.findByRole('dialog')).toBeInTheDocument()
    expect(deleteSet).not.toHaveBeenCalled()
    expect(onDeleted).not.toHaveBeenCalled()
  })

  it('deletes the set when confirmed', async () => {
    // Arrange
    const { onDeleted } = renderPanel()

    // Act
    await confirmDelete()

    // Assert
    await waitFor(() => expect(onDeleted).toHaveBeenCalled())
    expect(deleteSet).toHaveBeenCalledWith('set-1')
  })

  it.each(
    failedSubmits(
      'An error occurred while deleting the severity set. Please try again.',
    ),
  )('%s', async (_case, error, toast) => {
    // Arrange
    deleteSet.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const { onDeleted } = renderPanel()

    // Act
    await confirmDelete()

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
    expect(mockError).toHaveBeenCalledTimes(1)
    expect(onDeleted).not.toHaveBeenCalled()
  })
})

describe('CreateIncidentSeveritySetForm', () => {
  const fillAndCreate = async () => {
    render(
      <CreateIncidentSeveritySetForm
        open
        onClose={() => {}}
        onCreated={vi.fn()}
      />,
    )
    await userEvent.type(screen.getByLabelText('Name'), 'Three levels')
    const levels = screen.getAllByPlaceholderText('Level name')
    await userEvent.type(levels[0], 'Major')
    await userEvent.type(levels[1], 'Minor')
    await userEvent.click(screen.getByRole('button', { name: 'OK' }))
  }

  it('shows the message of a 422 naming a level, which has no message of its own', async () => {
    // Arrange
    createSet.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { 'Levels[1].Name': ['Level names must be unique.'] },
          }),
        ),
    })

    // Act
    await fillAndCreate()

    // Assert
    await waitFor(() =>
      expect(mockError).toHaveBeenCalledWith('Level names must be unique.'),
    )
  })

  it('marks the name a 422 names', async () => {
    // Arrange
    createSet.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { Name: ['Another set already has this name.'] },
          }),
        ),
    })

    // Act
    await fillAndCreate()

    // Assert
    expect(
      await screen.findByText('Another set already has this name.'),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
  })

  it.each(failedSubmits('Could not create severity set'))(
    '%s',
    async (_case, error, toast) => {
      // Arrange
      createSet.mockReturnValue({ unwrap: () => Promise.reject(error) })

      // Act
      await fillAndCreate()

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(toast))
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(createSet).toHaveBeenCalled()
    },
  )
})
