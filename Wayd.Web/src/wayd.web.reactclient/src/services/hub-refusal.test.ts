import { isHubRefusal } from './hub-refusal'

describe('isHubRefusal', () => {
  it('recognises a HubException the hub threw', () => {
    // Arrange
    const error = new Error(
      "An unexpected error occurred invoking 'JoinMap' on the server. HubException: Story map not found.",
    )

    // Act
    const result = isHubRefusal(error)

    // Assert
    expect(result).toBe(true)
  })

  it.each([
    ["An unexpected error occurred invoking 'JoinMap' on the server."],
    // With detailed errors on, any exception's type reaches the client too.
    [
      "An unexpected error occurred invoking 'JoinMap' on the server. InvalidOperationException: Boom.",
    ],
    ['Invocation canceled due to the underlying connection being closed.'],
  ])('does not take "%s" for a refusal', (message) => {
    // Arrange
    const error = new Error(message)

    // Act
    const result = isHubRefusal(error)

    // Assert
    expect(result).toBe(false)
  })

  it('does not take a value that is not an Error for a refusal', () => {
    // Arrange
    const error = 'HubException: Story map not found.'

    // Act
    const result = isHubRefusal(error)

    // Assert
    expect(result).toBe(false)
  })
})
