import type { ApiResponseError } from '@/src/services/api-fetch'
import toFormErrors, {
  apiErrorMessage,
  errorDetail,
  errorsByField,
  formErrorFeedback,
  isApiError,
  rangeErrorsOn,
  toApiError,
  toApiResponseError,
  VALIDATION_FAILED_MESSAGE,
} from './problem-details'

const refused = (
  status: number,
  problem: Partial<ApiResponseError> = {},
): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/ppm/projects',
  headers: {},
  ...problem,
})

describe('isApiError', () => {
  it('returns true for object with status', () => {
    expect(isApiError({ status: 422 })).toBe(true)
  })

  it('returns true for object with detail', () => {
    expect(isApiError({ detail: 'Not found' })).toBe(true)
  })

  it('returns true for object with errors', () => {
    expect(isApiError({ errors: { Name: ['required'] } })).toBe(true)
  })

  it('returns true for fully populated ApiError', () => {
    expect(
      isApiError({
        status: 422,
        detail: 'Validation failed',
        errors: { Key: ['must be unique'] },
      }),
    ).toBe(true)
  })

  it('returns false for null', () => {
    expect(isApiError(null)).toBe(false)
  })

  it('returns false for undefined', () => {
    expect(isApiError(undefined)).toBe(false)
  })

  it('returns false for a string', () => {
    expect(isApiError('something went wrong')).toBe(false)
  })

  it('returns false for a number', () => {
    expect(isApiError(500)).toBe(false)
  })

  it('returns false for an object without recognized keys', () => {
    expect(isApiError({ message: 'oops', code: 1 })).toBe(false)
  })

  it('narrows the type so ApiError fields are accessible after the guard', () => {
    const error: unknown = { status: 404, detail: 'Not found' }
    if (isApiError(error)) {
      expect(error.status).toBe(404)
      expect(error.detail).toBe('Not found')
    } else {
      expect.unreachable('Expected isApiError to return true')
    }
  })
})

describe('toFormErrors', () => {
  it('should return correct form errors', () => {
    const problemDetails = {
      Name: ['Name is required'],
      Email: ['Email is required', 'Email is not valid'],
    }

    const result = toFormErrors(problemDetails)

    expect(result).toEqual(
      expect.arrayContaining([
        { name: 'Name', errors: ['Name is required'] },
        { name: 'name', errors: ['Name is required'] },
        {
          name: 'Email',
          errors: ['Email is required', 'Email is not valid'],
        },
        {
          name: 'email',
          errors: ['Email is required', 'Email is not valid'],
        },
      ]),
    )
  })

  it('should map dotted and jsonpath keys', () => {
    const problemDetails = {
      'request.Key': ['Key must be unique'],
      '$.key': ['Key must be 2-20 uppercase alphanumeric characters'],
    }

    const result = toFormErrors(problemDetails)

    expect(result).toEqual(
      expect.arrayContaining([
        { name: 'request.Key', errors: ['Key must be unique'] },
        { name: 'request.key', errors: ['Key must be unique'] },
        { name: 'Key', errors: ['Key must be unique'] },
        {
          name: 'key',
          errors: [
            'Key must be unique',
            'Key must be 2-20 uppercase alphanumeric characters',
          ],
        },
        {
          name: '$.key',
          errors: ['Key must be 2-20 uppercase alphanumeric characters'],
        },
      ]),
    )
  })

  it('should handle empty problem details', () => {
    const problemDetails = {}

    const result = toFormErrors(problemDetails)

    expect(result).toEqual([])
  })

  it('should handle null problem details', () => {
    const problemDetails = null

    const result = toFormErrors(problemDetails as any)

    expect(result).toEqual([])
  })

  it('should handle undefined problem details', () => {
    const problemDetails = undefined

    const result = toFormErrors(problemDetails as any)

    expect(result).toEqual([])
  })

  it('places an error only on the field the form maps its key to', () => {
    // Arrange
    const problemDetails = {
      '$.Start': ['Start is required'],
      Name: ['Name is required'],
    }

    // Act
    const result = toFormErrors(problemDetails, {
      fieldFor: (key) => (key === 'start' ? ['dates'] : undefined),
    })

    // Assert
    expect(result).toEqual([
      { name: ['dates'], errors: ['Start is required'] },
      { name: 'Name', errors: ['Name is required'] },
      { name: 'name', errors: ['Name is required'] },
    ])
  })
})

describe('errorsByField', () => {
  it('keeps only the keys the form maps, under its names', () => {
    // Arrange
    const problemDetails = {
      'Ratings[1].Value': ['Value is required'],
      'Ratings[1].RatingLevelId': ['Pick a level'],
      Id: ['Id is required'],
    }

    // Act
    const result = errorsByField(problemDetails, (key) =>
      key.startsWith('ratings[1].') ? 'criterion-2' : undefined,
    )

    // Assert
    expect(result).toEqual({
      'criterion-2': ['Value is required', 'Pick a level'],
    })
  })
})

describe('toApiError', () => {
  it('reads a failed response as its problem details with its status', () => {
    // Arrange — what the generated client throws for any failed response
    const failure: ApiResponseError = {
      kind: 'api-response',
      status: 422,
      url: '/api/ppm/projects',
      headers: {},
      errors: { End: ['End is required'] },
    }

    // Act
    const result = toApiError(failure)

    // Assert
    expect(result).toMatchObject({
      status: 422,
      errors: { End: ['End is required'] },
    })
  })

  it('passes documented problem details through', () => {
    // Arrange
    const problem = { status: 422, errors: { Name: ['Name is required'] } }

    // Act / Assert
    expect(toApiError(problem)).toBe(problem)
  })

  it('reads anything else as no error response', () => {
    // Arrange / Act / Assert
    expect(toApiError(new Error('Network Error'))).toEqual({})
  })
})

describe('errorDetail', () => {
  it.each([
    ['the problem details', { status: 400, detail: 'Raw.' }, 'Raw.'],
    [
      'an RTK error carrying them in data',
      { status: 400, data: { status: 400, detail: 'Wrapped.' } },
      'Wrapped.',
    ],
    ['an error with no detail', { status: 500 }, undefined],
    ['nothing', undefined, undefined],
  ])('reads %s', (_case, error, expected) => {
    // Arrange — the error a failed call threw
    // Act
    const detail = errorDetail(error)

    // Assert
    expect(detail).toBe(expected)
  })
})

describe('toApiResponseError', () => {
  it('returns a failed response the client threw', () => {
    // Arrange
    const failure = refused(400, { detail: 'No.' })

    // Act / Assert
    expect(toApiResponseError(failure)).toBe(failure)
  })

  it('returns a failed response a slice wrapped as status and data', () => {
    // Arrange
    const failure = refused(400, { detail: 'No.' })

    // Act / Assert
    expect(toApiResponseError({ status: 400, data: failure })).toBe(failure)
  })

  it.each([
    ['a network failure', new TypeError('Failed to fetch')],
    [
      'an object that only looks like problem details',
      { status: 400, detail: 'No.' },
    ],
    ['nothing', undefined],
  ])('returns undefined for %s', (_case, error) => {
    // Arrange / Act / Assert
    expect(toApiResponseError(error)).toBeUndefined()
  })
})

describe('apiErrorMessage', () => {
  it.each([
    ['a 400, a broken business rule', 400],
    ['a 409, a conflict with the record', 409],
  ])('shows the detail of %s, written for the user', (_case, status) => {
    // Arrange
    const error = refused(status, {
      detail: 'The end date must be after the start date.',
    })

    // Act
    const message = apiErrorMessage(error, 'Failed to save the project.')

    // Assert
    expect(message).toBe('The end date must be after the start date.')
  })

  it.each([
    ['a 400 with no detail', refused(400)],
    ['a 409 with no detail', refused(409)],
    ['a 403', refused(403, { detail: 'Forbidden.' })],
    ['a 404', refused(404, { detail: 'Project 7 not found.' })],
    [
      'a 422',
      refused(422, { detail: 'One or more validation errors occurred.' }),
    ],
    ['a 500', refused(500, { detail: 'Object reference not set.' })],
    ['a network failure', new TypeError('Failed to fetch')],
  ])('shows the fallback for %s', (_case, error) => {
    // Arrange / Act
    const message = apiErrorMessage(error, 'Failed to save the project.')

    // Assert
    expect(message).toBe('Failed to save the project.')
  })
})

describe('formErrorFeedback', () => {
  it('marks the fields a 422 names, with the validation toast', () => {
    // Arrange
    const error = refused(422, {
      detail: 'One or more validation errors occurred.',
      errors: { Name: ['Name is required.'] },
    })

    // Act
    const feedback = formErrorFeedback(error, 'Failed to save the project.')

    // Assert
    expect(feedback.message).toBe(VALIDATION_FAILED_MESSAGE)
    expect(feedback.fields).toContainEqual({
      name: 'name',
      errors: ['Name is required.'],
    })
  })

  it('places a field named differently from its request property through fieldFor', () => {
    // Arrange
    const error = refused(422, { errors: { End: ['End must follow Start.'] } })

    // Act
    const feedback = formErrorFeedback(error, 'Failed.', {
      fieldFor: rangeErrorsOn('dates'),
    })

    // Assert
    expect(feedback.fields).toEqual([
      { name: 'dates', errors: ['End must follow Start.'] },
    ])
  })

  it("shows a 400's detail and marks no field", () => {
    // Arrange
    const error = refused(400, { detail: 'The project is closed.' })

    // Act
    const feedback = formErrorFeedback(error, 'Failed to save the project.')

    // Assert
    expect(feedback).toEqual({ fields: [], message: 'The project is closed.' })
  })

  it("marks only the fields the form has, when given the form's field names", () => {
    // Arrange
    const error = refused(422, {
      errors: { Name: ['Name is required.'], Id: ['Id is invalid.'] },
    })

    // Act
    const feedback = formErrorFeedback(error, 'Failed.', {
      fieldNames: [['name'], ['description']],
    })

    // Assert
    expect(feedback).toEqual({
      fields: [{ name: 'name', errors: ['Name is required.'] }],
      message: VALIDATION_FAILED_MESSAGE,
    })
  })

  it('matches a list-row field by its name path', () => {
    // Arrange
    const error = refused(422, {
      errors: { 'Iterations[1].End': ['End must follow Start.'] },
    })

    // Act
    const feedback = formErrorFeedback(error, 'Failed.', {
      fieldFor: () => ['iterations', 1, 'dates'],
      fieldNames: [['iterations', 1, 'dates']],
    })

    // Assert
    expect(feedback.fields).toEqual([
      { name: ['iterations', 1, 'dates'], errors: ['End must follow Start.'] },
    ])
  })

  it("shows a 422's own messages when it names none of the form's fields", () => {
    // Arrange
    const error = refused(422, {
      errors: {
        Id: ['The id does not match the route.'],
        ProjectId: ['The id does not match the route.', 'Project is closed.'],
      },
    })

    // Act
    const feedback = formErrorFeedback(error, 'Failed.', {
      fieldNames: [['name']],
    })

    // Assert
    expect(feedback).toEqual({
      fields: [],
      message: 'The id does not match the route. Project is closed.',
    })
  })

  it.each([
    ['a 422 naming no field', refused(422, { errors: {} })],
    ['a 500', refused(500, { detail: 'Boom.' })],
    ['a network failure', new TypeError('Failed to fetch')],
  ])('shows the fallback and marks no field for %s', (_case, error) => {
    // Arrange / Act
    const feedback = formErrorFeedback(error, 'Failed to save the project.')

    // Assert
    expect(feedback).toEqual({
      fields: [],
      message: 'Failed to save the project.',
    })
  })
})
