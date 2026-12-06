import { act, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import {
  IntakeRequestDetailsDto,
  IntakeRequestTagCategoryDto,
} from '@/src/services/api/wayd.schemas'
import ManageIntakeRequestTagsForm from './manage-intake-request-tags-form'

const tag = (id: string, name: string) => ({
  id,
  name,
  isActive: true,
  requestCount: 0,
})

const tagCategory = (
  id: string,
  name: string,
  allowsMany: boolean,
  tags: ReturnType<typeof tag>[],
): IntakeRequestTagCategoryDto => ({
  id,
  name,
  allowsMany,
  order: 1,
  isActive: true,
  isSystem: false,
  tags,
})

const AREA = tagCategory('a-area', 'Area', true, [
  tag('t-payments', 'Payments'),
  tag('t-onboarding', 'Onboarding'),
])
const SEGMENT = tagCategory('a-segment', 'Segment', false, [
  tag('t-enterprise', 'Enterprise'),
  tag('t-smb', 'SMB'),
])
// Not offered by the request's desk; the request brought Legacy with it from another desk.
const OLD_AREA = tagCategory('a-old', 'Old Area', true, [
  tag('t-legacy', 'Legacy'),
  tag('t-other', 'Other'),
])
// Not offered, and carried by nothing.
const UNRELATED = tagCategory('a-unrelated', 'Unrelated', true, [
  tag('t-unrelated', 'Whatever'),
])

const request = {
  summary: {
    id: 'r-1',
    key: 1,
    title: 'A request',
    desk: { id: 'd-1', key: 1, name: 'IT' },
    tags: [
      {
        id: 't-enterprise',
        name: 'Enterprise',
        categoryId: 'a-segment',
        categoryName: 'Segment',
      },
      {
        id: 't-legacy',
        name: 'Legacy',
        categoryId: 'a-old',
        categoryName: 'Old Area',
      },
    ],
  },
} as unknown as IntakeRequestDetailsDto

/** What a mutation trigger returns, for a call that succeeds or fails. */
const succeeds = (data: unknown) => ({ unwrap: () => Promise.resolve(data) })
const fails = (error: unknown) => ({ unwrap: () => Promise.reject(error) })

const mockTag = vi.fn()
const mockUntag = vi.fn()
const mockTagByName = vi.fn()
let mockAllowsFreeTags = false
const mockError = vi.fn()
const mockComplete = vi.fn()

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

vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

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

vi.mock(
  import('@/src/store/features/demand-management/demand-management-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetIntakeRequestTagCategoriesQuery: (args?: { deskId?: string }) => ({
        // With the desk, what it offers; without, every category.
        data: args?.deskId
          ? [AREA, SEGMENT]
          : [AREA, SEGMENT, OLD_AREA, UNRELATED],
        isLoading: false,
      }),
      useTagIntakeRequestMutation: () => [mockTag],
      useUntagIntakeRequestMutation: () => [mockUntag],
      useTagIntakeRequestByNameMutation: () => [mockTagByName],
      useGetIntakeDeskQuery: () => ({
        data: { id: 'd-1', allowsFreeTags: mockAllowsFreeTags },
        isLoading: false,
      }),
      useSearchIntakeRequestTagsQuery: () => ({
        data: [
          {
            id: 't-followup',
            name: 'follow up',
            isFree: true,
            isActive: true,
            requestCount: 2,
          },
        ],
        isLoading: false,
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

const renderForm = async () =>
  await act(async () =>
    render(
      <ManageIntakeRequestTagsForm
        request={request}
        onFormComplete={mockComplete}
        onFormCancel={vi.fn()}
      />,
    ),
  )

const fieldFor = (label: string) =>
  screen.getByText(label).closest('.ant-form-item') as HTMLElement

/** Opens a category's dropdown, returning it. antd portals each one out of the form. */
const openDropdown = async (label: string) => {
  const user = userEvent.setup()
  const input = fieldFor(label).querySelector(
    'input[role="combobox"]',
  ) as HTMLElement
  await user.click(input)
  const listboxId = input.getAttribute('aria-controls')!
  return await waitFor(() => {
    const el = document
      .getElementById(listboxId)
      ?.closest('.ant-select-dropdown') as HTMLElement | null
    if (!el) throw new Error(`no dropdown for ${label}`)
    return el
  })
}

const selectOption = async (label: string, option: string) => {
  const dropdown = await openDropdown(label)
  await userEvent.setup().click(await within(dropdown).findByTitle(option))
}

const save = async () => {
  await userEvent.setup().click(screen.getByRole('button', { name: 'Save' }))
}

describe('ManageIntakeRequestTagsForm', () => {
  beforeEach(() => {
    mockError.mockClear()
    mockTag.mockReset().mockReturnValue(succeeds(null))
    mockUntag.mockReset().mockReturnValue(succeeds(null))
    mockTagByName.mockReset().mockReturnValue(succeeds('t-new'))
    mockAllowsFreeTags = false
    mockError.mockReset()
    mockComplete.mockReset()
  })

  it('offers the desk’s categories and, for a category it does not use, only the tag the request carries', async () => {
    // Arrange / Act
    await renderForm()

    // Assert
    expect(screen.getByText('Area')).toBeInTheDocument()
    expect(screen.getByText('Segment')).toBeInTheDocument()
    expect(screen.getByText('Old Area')).toBeInTheDocument()
    expect(screen.queryByText('Unrelated')).not.toBeInTheDocument()
    const oldArea = await openDropdown('Old Area')
    expect(within(oldArea).queryByTitle('Other')).not.toBeInTheDocument()
  })

  it('removes the tag a single-value category held before applying its replacement', async () => {
    // Arrange — tagging first would have the server replace Enterprise, and the untag would then strip SMB
    await renderForm()

    // Act
    await selectOption('Segment', 'SMB')
    await save()

    // Assert
    expect(mockUntag).toHaveBeenCalledWith({
      requestId: 'r-1',
      tagId: 't-enterprise',
    })
    expect(mockTag).toHaveBeenCalledWith({ requestId: 'r-1', tagId: 't-smb' })
    expect(mockUntag.mock.invocationCallOrder[0]).toBeLessThan(
      mockTag.mock.invocationCallOrder[0],
    )
  })

  it('offers no free tags on a desk that does not allow them', async () => {
    // Arrange / Act
    await renderForm()

    // Assert
    expect(screen.queryByText('Free tags')).not.toBeInTheDocument()
  })

  it('applies an existing free tag by id and a typed name by name, on a desk allowing them', async () => {
    // Arrange
    mockAllowsFreeTags = true
    await renderForm()
    const input = fieldFor('Free tags').querySelector(
      'input[role="combobox"]',
    ) as HTMLInputElement

    // Act — committed with the field's comma separator, which jsdom drives reliably
    await userEvent.setup().type(input, 'Follow Up,escalated,')
    await save()

    // Assert
    expect(mockTag).toHaveBeenCalledWith({
      requestId: 'r-1',
      tagId: 't-followup',
    })
    expect(mockTagByName).toHaveBeenCalledWith({
      requestId: 'r-1',
      name: 'escalated',
    })
    expect(mockUntag).not.toHaveBeenCalled()
  })

  it.each([
    [
      'a 400 names its detail',
      refused({
        status: 400,
        detail: 'This desk does not use that tag category.',
      }),
      'This desk does not use that tag category. 1 of 2 changes were saved — reopen Manage Tags to see the current tags.',
    ],
    [
      'a 500 names the fallback',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'An error occurred while updating the request tags. 1 of 2 changes were saved — reopen Manage Tags to see the current tags.',
    ],
  ])(
    'says how many changes were saved and closes when one fails part-way: %s',
    async (_, error, shown) => {
      // Arrange — the removal goes first and succeeds; the tag that replaces it fails.
      mockTag.mockReturnValue(fails(error))
      await renderForm()

      // Act
      await selectOption('Segment', 'SMB')
      await save()

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(mockComplete).toHaveBeenCalled()
    },
  )

  it.each(
    failedSubmits(
      'An error occurred while updating the tags. Please try again.',
    ),
  )(
    'leaves a failure that saved nothing to the form: %s',
    async (_, error, shown) => {
      // Arrange — the first change, the removal, fails.
      mockUntag.mockReturnValue(fails(error))
      await renderForm()

      // Act
      await selectOption('Segment', 'SMB')
      await save()

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(mockTag).not.toHaveBeenCalled()
      expect(mockComplete).not.toHaveBeenCalled()
    },
  )
})
