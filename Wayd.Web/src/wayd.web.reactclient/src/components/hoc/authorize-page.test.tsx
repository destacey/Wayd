import React from 'react'
import { render, screen } from '@testing-library/react'
import authorizePage from './authorize-page'

const DummyPage: React.FC = () => <div>Dummy Page</div>
DummyPage.displayName = 'DummyPage'

vi.mock('../common/not-authorized', () => {
  return { default: () => <div>Not Authorized</div> }
})

const mockHasClaim = vi.fn()
vi.mock('../contexts/auth', () => ({
  default: () => ({
    hasClaim: mockHasClaim,
  }),
}))

describe('authorizePage HOC', () => {
  beforeEach(() => {
    mockHasClaim.mockReset()
  })

  test('renders wrapped page when authorized', () => {
    mockHasClaim.mockReturnValue(true)

    const AuthorizedPage = authorizePage(DummyPage, 'Permission', 'test-value')
    render(<AuthorizedPage />)

    expect(screen.getByText('Dummy Page')).toBeInTheDocument()
    expect(screen.queryByText('Not Authorized')).toBeNull()
  })

  test('renders NotAuthorized when unauthorized', () => {
    mockHasClaim.mockReturnValue(false)

    const AuthorizedPage = authorizePage(DummyPage, 'Permission', 'test-value')
    render(<AuthorizedPage />)

    expect(screen.getByText('Not Authorized')).toBeInTheDocument()
    expect(screen.queryByText('Dummy Page')).toBeNull()
  })

  test('sets displayName correctly', () => {
    const AuthorizedPage = authorizePage(DummyPage, 'Permission', 'test-value')
    expect(AuthorizedPage.displayName).toBe('authorizedPage(DummyPage)')
  })
})
