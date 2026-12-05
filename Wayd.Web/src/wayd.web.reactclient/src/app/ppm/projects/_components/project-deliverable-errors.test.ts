import type { ApiResponseError } from '@/src/services/api-fetch'
import { staleDeliverableMessage } from './project-deliverable-errors'

const failed = (status: number, detail: string): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/ppm/projects/p-1/deliverables/d-1',
  headers: {},
  detail,
})

describe('staleDeliverableMessage', () => {
  it('says to reload when another change to the project saved first', () => {
    // Arrange
    const error = failed(409, 'Revision mismatch.')

    // Act
    const message = staleDeliverableMessage(error)

    // Assert
    expect(message).toBe(
      'The project changed since you opened it. Reload it and try again.',
    )
  })

  it('says the deliverable is gone when it was not found', () => {
    // Arrange
    const error = failed(404, 'Not found.')

    // Act
    const message = staleDeliverableMessage(error)

    // Assert
    expect(message).toBe(
      'This deliverable no longer exists. Reload the project.',
    )
  })

  it.each([400, 422, 500])('leaves a %i to the caller', (status) => {
    // Arrange
    const error = failed(status, 'The project is closed.')

    // Act
    const message = staleDeliverableMessage(error)

    // Assert
    expect(message).toBeUndefined()
  })
})
