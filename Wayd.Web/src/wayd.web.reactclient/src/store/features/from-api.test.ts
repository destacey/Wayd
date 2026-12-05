import { configureStore } from '@reduxjs/toolkit'
import { createApi, fakeBaseQuery } from '@reduxjs/toolkit/query'
import type { ApiResponseError } from '@/src/services/api-response-error'
import { markUnreachable } from '@/src/services/request-failures'
import { fromApi, isSerializableOrError, unlessRefused } from './from-api'

const refused = (status: number): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/things/1',
  headers: {},
  detail: 'The thing cannot be saved.',
})

const getThing = vi.fn<(id: string) => Promise<{ name: string }>>()
// Generated functions for a 204 are typed `Promise<void>`.
const saveThing = vi.fn<(id: string) => Promise<void>>()

const createTestApi = () =>
  createApi({
    reducerPath: 'test',
    baseQuery: fakeBaseQuery(),
    tagTypes: ['Thing'],
    endpoints: (builder) => ({
      getThing: builder.query<{ name: string }, string>({
        queryFn: (id) => fromApi(() => getThing(id)),
        providesTags: (result, error, id) => [{ type: 'Thing', id }],
      }),
      saveThing: builder.mutation<null, string>({
        queryFn: (id) => fromApi(() => saveThing(id)),
        invalidatesTags: unlessRefused((result, id) => [{ type: 'Thing', id }]),
      }),
      saveAnyThing: builder.mutation<void, string>({
        queryFn: (id) => fromApi(() => saveThing(id)),
        invalidatesTags: unlessRefused([{ type: 'Thing' as const, id: '1' }]),
      }),
    }),
  })

const createStore = (api: ReturnType<typeof createTestApi>) =>
  configureStore({
    reducer: { [api.reducerPath]: api.reducer },
    middleware: (getDefault) => getDefault().concat(api.middleware),
  })

/** Lets an invalidated query's refetch start. */
const settle = () => new Promise((resolve) => setTimeout(resolve, 20))

describe('fromApi', () => {
  it('returns what the call resolved as data', async () => {
    // Arrange
    const call = vi.fn().mockResolvedValue({ name: 'Widget' })

    // Act
    const result = await fromApi(call)

    // Assert
    expect(result).toEqual({ data: { name: 'Widget' } })
  })

  it('returns an empty result as null, which RTK Query accepts as data', async () => {
    // Arrange
    const call = vi.fn().mockResolvedValue(undefined)

    // Act
    const result = await fromApi(call)

    // Assert
    expect(result).toEqual({ data: null })
  })

  it('returns what the call threw as the error, unchanged', async () => {
    // Arrange
    const error = refused(400)
    const call = vi.fn().mockRejectedValue(error)

    // Act
    const result = await fromApi(call)

    // Assert
    expect(result.error).toBe(error)
  })

  it.each([null, undefined])(
    'returns an error when the call throws %s, which RTK Query would read as success',
    async (thrown) => {
      // Arrange
      const call = vi.fn().mockRejectedValue(thrown)

      // Act
      const result = await fromApi(call)

      // Assert
      expect(result.error).toBeInstanceOf(Error)
    },
  )

  it('logs nothing for a failure, which the transport has logged already', async () => {
    // Arrange
    const consoleError = vi.spyOn(console, 'error').mockImplementation(() => {})
    const consoleWarn = vi.spyOn(console, 'warn').mockImplementation(() => {})
    const call = vi.fn().mockRejectedValue(refused(404))

    // Act
    await fromApi(call)

    // Assert
    expect(consoleError).not.toHaveBeenCalled()
    expect(consoleWarn).not.toHaveBeenCalled()
  })

  it('gives a store endpoint the thrown error as its error', async () => {
    // Arrange
    const api = createTestApi()
    const store = createStore(api)
    const error = refused(404)
    getThing.mockRejectedValue(error)

    // Act
    const result = await store.dispatch(api.endpoints.getThing.initiate('1'))

    // Assert
    expect(result.error).toEqual(error)
  })

  it('gives a mutation over a void call null as its data', async () => {
    // Arrange
    const api = createTestApi()
    const store = createStore(api)
    saveThing.mockResolvedValue(undefined)

    // Act
    const result = await store.dispatch(api.endpoints.saveThing.initiate('1'))

    // Assert
    expect(result).toEqual({ data: null })
  })
})

describe('unlessRefused', () => {
  beforeEach(() => {
    getThing.mockReset()
    saveThing.mockReset()
    getThing.mockResolvedValue({ name: 'Widget' })
  })

  /** Loads the tagged query, runs the save, and counts the query's fetches. */
  const fetchesAfterSave = async (
    endpoint: 'saveThing' | 'saveAnyThing' = 'saveThing',
  ) => {
    const api = createTestApi()
    const store = createStore(api)
    store.dispatch(api.endpoints.getThing.initiate('1'))
    await settle()
    if (endpoint === 'saveThing') {
      await store.dispatch(api.endpoints.saveThing.initiate('1'))
    } else {
      await store.dispatch(api.endpoints.saveAnyThing.initiate('1'))
    }
    await settle()
    return getThing.mock.calls.length
  }

  it('refetches the tagged query after a mutation succeeds', async () => {
    // Arrange
    saveThing.mockResolvedValue(undefined)

    // Act
    const fetches = await fetchesAfterSave()

    // Assert
    expect(fetches).toBe(2)
  })

  it.each([400, 401, 403, 422, 429])(
    'leaves the cache alone when the server refuses the mutation with %i',
    async (status) => {
      // Arrange
      saveThing.mockRejectedValue(refused(status))

      // Act
      const fetches = await fetchesAfterSave()

      // Assert
      expect(fetches).toBe(1)
    },
  )

  it.each([
    ['a 404, the record gone', refused(404)],
    ['a 409, the record changed', refused(409)],
    ['a 500, which says nothing about what was saved', refused(500)],
    [
      'a network failure, the request perhaps committed',
      markUnreachable(new TypeError('Failed to fetch')),
    ],
    [
      'a refusal a slice wrapped as status and data',
      { status: 404, data: refused(404) },
    ],
  ])('refetches after %s', async (_case, error) => {
    // Arrange
    saveThing.mockRejectedValue(error)

    // Act
    const fetches = await fetchesAfterSave()

    // Assert
    expect(fetches).toBe(2)
  })

  it('reads a refusal a slice wrapped as status and data', async () => {
    // Arrange
    saveThing.mockRejectedValue({ status: 422, data: refused(422) })

    // Act
    const fetches = await fetchesAfterSave()

    // Assert
    expect(fetches).toBe(1)
  })

  it.each([
    ['succeeds', undefined, 2],
    ['is refused', refused(422), 1],
  ])(
    'takes a fixed list of tags as well as a function, when the mutation %s',
    async (_case, error, expected) => {
      // Arrange
      if (error) saveThing.mockRejectedValue(error)
      else saveThing.mockResolvedValue(undefined)

      // Act
      const fetches = await fetchesAfterSave('saveAnyThing')

      // Assert
      expect(fetches).toBe(expected)
    },
  )

  it('passes the result and argument to the tag function', () => {
    // Arrange
    const tags = vi.fn().mockReturnValue([{ type: 'Thing', id: 'x' }])
    const describeTags = unlessRefused<{ id: string }, string, unknown>(tags)

    // Act
    const result = describeTags({ id: 'x' }, undefined, 'arg')

    // Assert
    expect(result).toEqual([{ type: 'Thing', id: 'x' }])
    expect(tags).toHaveBeenCalledWith({ id: 'x' }, 'arg')
  })

  it('does not call the tag function when the server refused the mutation', () => {
    // Arrange
    const tags = vi.fn().mockReturnValue([{ type: 'Thing', id: 'x' }])
    const describeTags = unlessRefused<{ id: string }, string, unknown>(tags)

    // Act
    const result = describeTags(undefined, refused(422), 'arg')

    // Assert
    expect(result).toEqual([])
    expect(tags).not.toHaveBeenCalled()
  })
})

describe('isSerializableOrError', () => {
  it.each([
    ['plain data', { status: 400, detail: 'No.' }, true],
    ['an Error', new TypeError('Failed to fetch'), true],
    ['a class instance', new Map(), false],
    ['a function', () => {}, false],
  ])('judges %s', (_, value, accepted) => {
    // Act
    const result = isSerializableOrError(value)

    // Assert
    expect(result).toBe(accepted)
  })
})
