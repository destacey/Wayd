import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import LoadFailedAlert, { loadFailed } from './load-failed-alert'
import { refused } from '@/src/services/api-response-error-test-utils'

describe('loadFailed', () => {
  it.each([
    ['a load that failed', refused({ status: 500 }), true],
    ['a load with no error', undefined, false],
  ])('is %s', (_, error, expected) => {
    // Arrange / Act
    const failed = loadFailed({ error })

    // Assert
    expect(failed).toBe(expected)
  })
})

describe('LoadFailedAlert', () => {
  it('says what failed and retries the load', async () => {
    // Arrange
    const refetch = vi.fn()
    render(
      <LoadFailedAlert
        query={{ error: refused({ status: 500 }), isFetching: false, refetch }}
        title="Failed to load the settings."
      />,
    )

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(screen.getByText('Failed to load the settings.')).toBeInTheDocument()
    expect(refetch).toHaveBeenCalledTimes(1)
  })

  it('spins its Retry while the load runs again', () => {
    // Arrange / Act
    render(
      <LoadFailedAlert
        query={{
          error: refused({ status: 500 }),
          isFetching: true,
          refetch: vi.fn(),
        }}
        title="Failed to load the settings."
      />,
    )

    // Assert
    expect(screen.getByRole('button', { name: /Retry/ })).toHaveClass(
      'ant-btn-loading',
    )
  })
})
