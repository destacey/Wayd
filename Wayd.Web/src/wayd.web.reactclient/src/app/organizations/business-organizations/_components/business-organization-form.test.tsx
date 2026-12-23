import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import { BusinessOrganizationDetailsDto } from '@/src/services/api/wayd.schemas'
import { asCalendarDate, todayCalendarDate } from '@/src/utils/calendar-date'
import BusinessOrganizationForm, {
  BusinessOrganizationFormProps,
} from './business-organization-form'

const mockSuccess = vi.fn()
const mockError = vi.fn()
vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ success: mockSuccess, error: mockError }),
}))

vi.mock('@/src/components/contexts/auth', () => ({
  default: () => ({ hasPermissionClaim: () => true }),
}))

vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

vi.mock('@/src/components/common/markdown', () => ({
  MarkdownEditor: ({
    value,
    onChange,
  }: {
    value?: string
    onChange?: (value: string) => void
  }) => (
    <textarea
      aria-label="Description"
      value={value ?? ''}
      onChange={(e) => onChange?.(e.target.value)}
    />
  ),
}))

vi.mock('./business-organization-tree-select', () => ({
  default: ({ value, asAt }: { value?: string; asAt?: string }) => (
    <div data-testid="parent">{`${value ?? 'none'} on ${asAt}`}</div>
  ),
}))

const mockLabels = vi.fn()
const mockCreate = vi.fn()
const mockUpdate = vi.fn()
vi.mock(
  '@/src/store/features/organizations/business-organizations-api',
  () => ({
    useCreateBusinessOrganizationMutation: () => [mockCreate],
    useUpdateBusinessOrganizationMutation: () => [mockUpdate],
    useGetBusinessOrganizationLevelLabelsQuery: () => mockLabels(),
  }),
)

const resolves = (data: unknown) => ({ unwrap: () => Promise.resolve(data) })
const rejects = (error: unknown) => ({ unwrap: () => Promise.reject(error) })

const organization: BusinessOrganizationDetailsDto = {
  id: 'org-1',
  key: 7,
  code: 'RETAIL',
  name: 'Retail',
  description: 'Shops.',
  levelLabelId: 'label-old',
  levelLabel: 'Segment',
  isRoot: false,
  state: 'Active',
  ancestors: [],
  children: [],
  parentPeriods: [],
  canBeDeleted: true,
}

const renderForm = async (
  props: Partial<BusinessOrganizationFormProps> = {},
) => {
  const onFormComplete = vi.fn()
  await act(async () => {
    render(
      <BusinessOrganizationForm
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
        {...props}
      />,
    )
  })
  return { onFormComplete }
}

const fillNew = async () => {
  await userEvent.type(screen.getByRole('textbox', { name: /Name/ }), 'Stores')
  await userEvent.type(screen.getByRole('textbox', { name: /Code/ }), 'stores')
}

describe('BusinessOrganizationForm', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockLabels.mockReturnValue({
      data: [{ id: 'label-1', name: 'Division' }],
      isLoading: false,
    })
    mockCreate.mockReturnValue(resolves({ id: 'org-2', key: 8 }))
    mockUpdate.mockReturnValue(resolves(null))
  })

  it('creates an organization beneath the given parent from today, its code in upper case', async () => {
    // Arrange
    const { onFormComplete } = await renderForm({ parent: { id: 'org-1' } })
    await fillNew()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Create' }))

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(mockCreate).toHaveBeenCalledWith({
      name: 'Stores',
      code: 'STORES',
      description: undefined,
      levelLabelId: undefined,
      parentId: 'org-1',
      startsOn: todayCalendarDate(),
    })
    expect(mockSuccess).toHaveBeenCalledWith('Stores created.')
  })

  it('starts no earlier than a parent that is still planned', async () => {
    // Arrange
    await renderForm({
      parent: { id: 'org-1', startsOn: asCalendarDate('2099-04-01') },
    })
    await fillNew()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Create' }))

    // Assert
    await waitFor(() =>
      expect(mockCreate).toHaveBeenCalledWith(
        expect.objectContaining({ startsOn: '2099-04-01' }),
      ),
    )
  })

  it('creates nothing without a parent', async () => {
    // Arrange
    await renderForm()
    await fillNew()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Create' }))

    // Assert
    expect(await screen.findByText('Choose a parent.')).toBeInTheDocument()
    expect(mockCreate).not.toHaveBeenCalled()
  })

  it('edits only the descriptive fields, keeping a label that is no longer offered', async () => {
    // Arrange
    const { onFormComplete } = await renderForm({ organization })
    const name = screen.getByRole('textbox', { name: /Name/ })
    await userEvent.clear(name)
    await userEvent.type(name, 'Retail Group')

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(screen.getByText('Segment')).toBeInTheDocument()
    expect(screen.queryByTestId('parent')).not.toBeInTheDocument()
    expect(mockUpdate).toHaveBeenCalledWith({
      id: 'org-1',
      request: {
        name: 'Retail Group',
        code: 'RETAIL',
        description: 'Shops.',
        levelLabelId: 'label-old',
      },
    })
  })

  it('offers a retry when the level labels fail to load, and still saves with the label it had', async () => {
    // Arrange
    const refetch = vi.fn()
    mockLabels.mockReturnValue({
      error: refused({ status: 500 }),
      isFetching: false,
      refetch,
    })
    const { onFormComplete } = await renderForm({ organization })

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    await waitFor(() => expect(onFormComplete).toHaveBeenCalled())
    expect(refetch).toHaveBeenCalled()
    expect(mockUpdate).toHaveBeenCalledWith({
      id: 'org-1',
      request: expect.objectContaining({ levelLabelId: 'label-old' }),
    })
  })

  it('stays open and says so when another organization has the code', async () => {
    // Arrange
    const message = 'Another business organization already has this code.'
    mockCreate.mockReturnValue(
      rejects(refused({ status: 400, detail: message })),
    )
    const { onFormComplete } = await renderForm({ parent: { id: 'org-1' } })
    await fillNew()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Create' }))

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(message))
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it.each(
    failedSubmits(
      'An error occurred while updating the business organization. Please try again.',
    ),
  )('stays open when the save fails: %s', async (_, error, shown) => {
    // Arrange
    mockUpdate.mockReturnValue(rejects(error))
    const { onFormComplete } = await renderForm({ organization })

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(onFormComplete).not.toHaveBeenCalled()
  })
})
