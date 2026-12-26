import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  BusinessOrganizationTreeDto,
  BusinessOrganizationTreeNodeDto,
} from '@/src/services/api/wayd.schemas'
import { asCalendarDate } from '@/src/utils/calendar-date'
import BusinessOrganizationTreeSelect, {
  BusinessOrganizationTreeSelectProps,
} from './business-organization-tree-select'

const mockTreeQuery = vi.fn()
vi.mock(
  '@/src/store/features/organizations/business-organizations-api',
  () => ({
    useGetBusinessOrganizationTreeQuery: (asAt: unknown) => mockTreeQuery(asAt),
  }),
)

const node = (
  id: string,
  level: number,
  parentId?: string,
): BusinessOrganizationTreeNodeDto => ({
  id,
  key: level,
  code: id.toUpperCase(),
  name: id,
  parentId,
  level,
})

const showTree = (organizations: BusinessOrganizationTreeNodeDto[]) =>
  mockTreeQuery.mockReturnValue({
    currentData: {
      asAt: asCalendarDate('2027-01-01'),
      maxLevels: 3,
      organizations,
    } satisfies BusinessOrganizationTreeDto,
    isFetching: false,
    refetch: vi.fn(),
  })

const open = async (props: BusinessOrganizationTreeSelectProps = {}) => {
  await act(async () => {
    render(<BusinessOrganizationTreeSelect {...props} />)
  })
  await userEvent.click(screen.getByRole('combobox'))
}

describe('BusinessOrganizationTreeSelect', () => {
  beforeEach(() => {
    mockTreeQuery.mockReset()
    showTree([
      node('company', 1),
      node('retail', 2, 'company'),
      node('stores', 3, 'retail'),
      node('wholesale', 2, 'company'),
    ])
  })

  it('reads the tree of the day it is given', async () => {
    // Act
    await open({ asAt: asCalendarDate('2027-01-01') })

    // Assert
    expect(mockTreeQuery).toHaveBeenCalledWith('2027-01-01')
  })

  it('refuses a parent at the deepest level for a new organization', async () => {
    // Arrange
    const onChange = vi.fn()
    await open({ onChange })

    // Act
    await userEvent.click(
      screen.getByText('stores (STORES) · no level left beneath'),
    )
    await userEvent.click(screen.getByText('retail (RETAIL)'))

    // Assert
    expect(onChange).toHaveBeenCalledTimes(1)
    expect(onChange.mock.calls[0][0]).toBe('retail')
  })

  it('leaves out the organization being moved with everything beneath it, and parents too deep for its branch', async () => {
    // Act
    await open({ placing: 'retail' })

    // Assert
    expect(screen.queryByText(/^retail/)).not.toBeInTheDocument()
    expect(screen.queryByText(/^stores/)).not.toBeInTheDocument()
    expect(screen.getByText('company (COMPANY)')).toBeInTheDocument()
    expect(
      screen.getByText('wholesale (WHOLESALE) · no level left beneath'),
    ).toBeInTheDocument()
  })

  it('offers an owner at any level, leaving out the one being replaced', async () => {
    // Arrange
    const onChange = vi.fn()
    await open({ asOwner: true, placing: 'wholesale', onChange })

    // Act
    await userEvent.click(screen.getByText('stores (STORES)'))

    // Assert
    expect(onChange.mock.calls[0][0]).toBe('stores')
    expect(screen.queryByText(/^wholesale/)).not.toBeInTheDocument()
  })

  it('clears a choice that is not in the tree on the day', async () => {
    // Arrange
    const onChange = vi.fn()

    // Act
    await act(async () => {
      render(
        <BusinessOrganizationTreeSelect value="closed" onChange={onChange} />,
      )
    })

    // Assert
    expect(onChange).toHaveBeenCalledWith(undefined)
  })

  it('clears a choice that sits beneath the organization being moved on the day', async () => {
    // Arrange
    const onChange = vi.fn()

    // Act
    await act(async () => {
      render(
        <BusinessOrganizationTreeSelect
          value="stores"
          placing="retail"
          onChange={onChange}
        />,
      )
    })

    // Assert
    expect(onChange).toHaveBeenCalledWith(undefined)
  })

  it.each([
    ['a new organization', 'stores', undefined],
    ['the branch being moved', 'wholesale', 'retail'],
  ])(
    'clears a choice with no level left beneath it for %s',
    async (_, value, placing) => {
      // Arrange
      const onChange = vi.fn()

      // Act
      await act(async () => {
        render(
          <BusinessOrganizationTreeSelect
            value={value}
            placing={placing}
            onChange={onChange}
          />,
        )
      })

      // Assert
      expect(onChange).toHaveBeenCalledWith(undefined)
    },
  )

  it('keeps a choice that can be made on the day', async () => {
    // Arrange
    const onChange = vi.fn()

    // Act
    await act(async () => {
      render(
        <BusinessOrganizationTreeSelect value="retail" onChange={onChange} />,
      )
    })

    // Assert
    expect(onChange).not.toHaveBeenCalled()
    expect(screen.getByText('retail (RETAIL)')).toBeInTheDocument()
  })

  it('keeps the choice while another day loads', async () => {
    // Arrange
    mockTreeQuery.mockReturnValue({ currentData: undefined, isFetching: true })
    const onChange = vi.fn()

    // Act
    await act(async () => {
      render(
        <BusinessOrganizationTreeSelect value="retail" onChange={onChange} />,
      )
    })

    // Assert
    expect(onChange).not.toHaveBeenCalled()
    expect(screen.queryByText('retail')).not.toBeInTheDocument()
  })

  it('says so when the tree cannot be loaded', async () => {
    // Arrange
    mockTreeQuery.mockReturnValue({
      error: new Error('offline'),
      isFetching: false,
      refetch: vi.fn(),
    })

    // Act
    await act(async () => {
      render(<BusinessOrganizationTreeSelect />)
    })

    // Assert
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument()
  })
})
