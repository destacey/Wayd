import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { refused } from '@/src/services/api-response-error-test-utils'
import LinksCard from './links-card'

const mockGetLinks = vi.fn()
const mockDeleteLink = vi.fn()
const mockMessage = { success: vi.fn(), error: vi.fn() }

// The load and the delete are the boundary; no request leaves the test.
vi.mock(
  import('@/src/store/features/common/links-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetLinksQuery: (...args: unknown[]) => mockGetLinks(...args),
      useDeleteLinkMutation: () => [mockDeleteLink],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/common/links-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/common/links-api')
    >),
  }),
)

// The form has its own tests; here it only has to say what it opened on.
vi.mock(import('./link-form'), () => ({
  default: ({ link }: { link?: { name: string } }) => (
    <div data-testid="link-form">{link ? `edit ${link.name}` : 'create'}</div>
  ),
}))

// The toasts are what the person is told, so the test reads them.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => mockMessage,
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

const owner = { ownerType: 'ppm.project' as const, ownerId: 'project-1' }

const link = (id: string, name: string) => ({
  id,
  ownerType: owner.ownerType,
  ownerId: owner.ownerId,
  name,
  url: `https://example.com/${id}`,
})

const answer = (
  canManage: boolean,
  links = [link('b', 'Beta'), link('a', 'alpha'), link('c', 'Charlie')],
) =>
  mockGetLinks.mockReturnValue({
    currentData: { canManage, links },
    isFetching: false,
    error: undefined,
    refetch: vi.fn(),
  })

const turnOnEditMode = () =>
  userEvent.click(screen.getByRole('button', { name: 'Turn on edit mode' }))

const deleteAlpha = async () => {
  await turnOnEditMode()
  await userEvent.click(screen.getByRole('button', { name: 'Delete alpha' }))
  await userEvent.click(screen.getByRole('button', { name: 'Yes' }))
}

describe('LinksCard', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockDeleteLink.mockReturnValue({ unwrap: () => Promise.resolve() })
  })

  it("asks for the record's links by owner type and id", () => {
    // Arrange
    answer(false)

    // Act
    render(<LinksCard {...owner} />)

    // Assert
    expect(mockGetLinks).toHaveBeenCalledWith(owner, { skip: false })
  })

  it('lists the links by name, whatever their case, opening each address', () => {
    // Arrange
    answer(false)

    // Act
    render(<LinksCard {...owner} />)

    // Assert
    // A case-sensitive sort would put the capitals first: Beta, Charlie, alpha.
    const links = screen.getAllByRole('link')
    expect(links.map((l) => l.textContent)).toEqual([
      'alpha',
      'Beta',
      'Charlie',
    ])
    expect(links[0]).toHaveAttribute('href', 'https://example.com/a')
  })

  it.each(['javascript:alert(1)', '//evil.example/x', 'mailto:a@example.com'])(
    'shows a link to %p as text, not as a link',
    (url) => {
      // Arrange
      answer(false, [{ ...link('a', 'Legacy'), url }])

      // Act
      render(<LinksCard {...owner} />)

      // Assert
      expect(screen.getByText('Legacy')).toBeInTheDocument()
      expect(screen.queryByRole('link')).toBeNull()
    },
  )

  it('offers nothing to change when the server says the viewer cannot manage the links', () => {
    // Arrange
    answer(false)

    // Act
    render(<LinksCard {...owner} />)

    // Assert
    expect(
      screen.queryByRole('button', { name: 'Add new link' }),
    ).not.toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: /edit mode/ }),
    ).not.toBeInTheDocument()
  })

  it('lets a viewer who can manage the links add one', async () => {
    // Arrange
    answer(true)
    render(<LinksCard {...owner} />)

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Add new link' }))

    // Assert
    expect(screen.getByTestId('link-form')).toHaveTextContent('create')
  })

  it('shows edit and delete for each link only in edit mode', async () => {
    // Arrange
    answer(true)
    render(<LinksCard {...owner} />)
    expect(
      screen.queryByRole('button', { name: 'Edit alpha' }),
    ).not.toBeInTheDocument()

    // Act
    await turnOnEditMode()
    await userEvent.click(screen.getByRole('button', { name: 'Edit alpha' }))

    // Assert
    expect(screen.getByTestId('link-form')).toHaveTextContent('edit alpha')
    expect(
      screen.getByRole('button', { name: 'Delete Beta' }),
    ).toBeInTheDocument()
  })

  it('deletes a link from the record it is on, and says so', async () => {
    // Arrange
    answer(true, [link('a', 'alpha')])
    render(<LinksCard {...owner} />)

    // Act
    await deleteAlpha()

    // Assert
    expect(mockDeleteLink).toHaveBeenCalledWith({ ...owner, linkId: 'a' })
    expect(mockMessage.success).toHaveBeenCalledWith(
      'Successfully deleted Link.',
    )
    expect(mockMessage.error).not.toHaveBeenCalled()
  })

  it.each([
    [
      'a 400 shows its detail',
      refused({ status: 400, detail: 'The link is pinned.' }),
      'The link is pinned.',
    ],
    [
      'a 403 shows the fallback',
      refused({ status: 403, detail: 'Forbidden' }),
      'An unexpected error occurred while deleting the Link.',
    ],
    [
      'a 500 shows the fallback',
      refused({ status: 500, detail: 'NullReferenceException' }),
      'An unexpected error occurred while deleting the Link.',
    ],
  ])('says once why a delete failed: %s', async (_, error, shown) => {
    // Arrange
    answer(true, [link('a', 'alpha')])
    mockDeleteLink.mockReturnValue({ unwrap: () => Promise.reject(error) })
    render(<LinksCard {...owner} />)

    // Act
    await deleteAlpha()

    // Assert
    expect(mockMessage.error).toHaveBeenCalledWith(shown)
    expect(mockMessage.error).toHaveBeenCalledTimes(1)
    expect(mockMessage.success).not.toHaveBeenCalled()
  })

  it("shows a spinner, and none of another record's links, while the links load", () => {
    // Arrange
    mockGetLinks.mockReturnValue({
      currentData: undefined,
      isFetching: true,
      error: undefined,
      refetch: vi.fn(),
    })

    // Act
    const { container } = render(<LinksCard {...owner} />)

    // Assert
    expect(container.querySelector('.ant-spin')).toBeInTheDocument()
    expect(screen.queryByRole('link')).not.toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Add new link' }),
    ).not.toBeInTheDocument()
  })

  it('offers Retry when the links cannot be loaded', async () => {
    // Arrange
    const refetch = vi.fn()
    mockGetLinks.mockReturnValue({
      currentData: undefined,
      isFetching: false,
      error: refused({ status: 500 }),
      refetch,
    })
    render(<LinksCard {...owner} />)

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(screen.getByText('Failed to load links')).toBeInTheDocument()
    expect(refetch).toHaveBeenCalled()
  })

  it('keeps Retry up, spinning, while it runs', () => {
    // Arrange
    mockGetLinks.mockReturnValue({
      currentData: undefined,
      isFetching: true,
      error: refused({ status: 500 }),
      refetch: vi.fn(),
    })

    // Act
    render(<LinksCard {...owner} />)

    // Assert
    expect(screen.getByRole('button', { name: /Retry/ })).toHaveClass(
      'ant-btn-loading',
    )
  })

  it('leaves edit mode when the viewer can no longer manage the links', async () => {
    // Arrange
    answer(true)
    const { rerender } = render(<LinksCard {...owner} />)
    await turnOnEditMode()

    // Act
    answer(false)
    rerender(<LinksCard {...owner} />)

    // Assert
    expect(
      screen.queryByRole('button', { name: 'Edit alpha' }),
    ).not.toBeInTheDocument()
    expect(screen.getAllByRole('link')).toHaveLength(3)
  })

  it('is not already in edit mode for a link added after the last one was removed', async () => {
    // Arrange
    answer(true, [link('a', 'alpha')])
    const { rerender } = render(<LinksCard {...owner} />)
    await turnOnEditMode()

    // Act
    answer(true, [])
    rerender(<LinksCard {...owner} />)
    answer(true, [link('b', 'Beta')])
    rerender(<LinksCard {...owner} />)

    // Assert
    expect(
      screen.getByRole('button', { name: 'Turn on edit mode' }),
    ).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Edit Beta' }),
    ).not.toBeInTheDocument()
  })

  it('offers no edit mode when there is nothing to edit', () => {
    // Arrange
    answer(true, [])

    // Act
    render(<LinksCard {...owner} />)

    // Assert
    expect(screen.getByText('No links found')).toBeInTheDocument()
    expect(
      screen.getByRole('button', { name: 'Add new link' }),
    ).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: /edit mode/ }),
    ).not.toBeInTheDocument()
  })
})
