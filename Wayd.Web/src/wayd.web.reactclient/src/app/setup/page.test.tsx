import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { authGetSetupModules, authSetup } from '@/src/services/api/auth'
import type { ModuleDto } from '@/src/services/api/wayd.schemas'
import { refused } from '@/src/services/api-response-error-test-utils'
import SetupPage from './page'

vi.mock('next/navigation', () => ({ notFound: vi.fn() }))

vi.mock('@/src/utils/window-utils', () => ({
  navigateWithFullReload: vi.fn(),
}))

vi.mock(import('@/src/services/auth-storage'), async (importOriginal) => ({
  ...(await importOriginal()),
  setRememberMe: vi.fn(),
  storeAuth: vi.fn(),
}))

vi.mock(import('@/src/services/api/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  authSetup: vi.fn(),
  authGetSetupModules: vi.fn(),
}))

const moduleDto = (
  name: string,
  displayName: string,
  requiredModules: ModuleDto['requiredModules'] = [],
): ModuleDto => ({
  name,
  displayName,
  description: `${displayName} records.`,
  isEnabled: false,
  requiredModules,
  requiredPlatform: [],
  requiredBy: [],
})

const teams = moduleDto('teams', 'Teams')
const planning = moduleDto('planning', 'Planning', [
  { name: 'teams', displayName: 'Teams' },
])

/** Fills everything but the modules, and submits. */
const submit = async () => {
  await userEvent.type(
    screen.getByPlaceholderText('Setup token (from server logs)'),
    'token',
  )
  await userEvent.type(screen.getByPlaceholderText('First name'), 'Ada')
  await userEvent.type(screen.getByPlaceholderText('Last name'), 'Admin')
  await userEvent.type(
    screen.getByPlaceholderText('Email'),
    'first@acme.example',
  )
  await userEvent.type(screen.getByPlaceholderText('Password'), 'Password123!')
  await userEvent.type(
    screen.getByPlaceholderText('Confirm password'),
    'Password123!',
  )
  await userEvent.click(
    screen.getByRole('button', { name: 'Create admin account' }),
  )
}

describe('SetupPage modules', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    // The page's first call probes with an empty token, which is refused.
    vi.mocked(authSetup).mockRejectedValueOnce(refused({ status: 400 }))
    vi.mocked(authGetSetupModules).mockResolvedValue([teams, planning])
  })

  it('offers every module unticked, and one that requires another only with it', async () => {
    // Arrange / Act
    render(<SetupPage />)

    // Assert
    expect(
      await screen.findByRole('checkbox', { name: /^Teams/ }),
    ).not.toBeChecked()
    expect(screen.getByRole('checkbox', { name: /^Planning/ })).toBeDisabled()
  })

  it('sends the ticked modules', async () => {
    // Arrange
    vi.mocked(authSetup).mockResolvedValue({} as never)
    render(<SetupPage />)
    await userEvent.click(
      await screen.findByRole('checkbox', { name: /^Teams/ }),
    )

    // Act
    await submit()

    // Assert
    await waitFor(() =>
      expect(authSetup).toHaveBeenLastCalledWith(
        expect.objectContaining({ token: 'token', modules: ['teams'] }),
      ),
    )
  })

  it('unticks a module along with the one it requires', async () => {
    // Arrange
    render(<SetupPage />)
    const required = await screen.findByRole('checkbox', { name: /^Teams/ })
    const dependent = screen.getByRole('checkbox', { name: /^Planning/ })
    await userEvent.click(required)
    await userEvent.click(dependent)
    expect(dependent).toBeChecked()

    // Act
    await userEvent.click(required)

    // Assert
    expect(required).not.toBeChecked()
    expect(dependent).not.toBeChecked()
  })

  it('says so when the modules cannot be loaded, and still completes setup', async () => {
    // Arrange
    vi.mocked(authGetSetupModules).mockRejectedValue(refused({ status: 500 }))
    vi.mocked(authSetup).mockResolvedValue({} as never)

    // Act
    render(<SetupPage />)
    expect(await screen.findByRole('status')).toHaveTextContent(
      'The list of modules could not be loaded.',
    )
    await submit()

    // Assert
    await waitFor(() =>
      expect(authSetup).toHaveBeenLastCalledWith(
        expect.objectContaining({ token: 'token', modules: undefined }),
      ),
    )
  })
})
