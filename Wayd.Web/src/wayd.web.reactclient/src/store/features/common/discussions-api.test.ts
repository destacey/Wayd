// @vitest-environment jsdom
import { configureStore } from '@reduxjs/toolkit'
import { waitFor } from '@testing-library/react'
import { DiscussionMessageKind } from '@/src/services/api/wayd.schemas'
import { refused } from '@/src/services/api-response-error-test-utils'
import { apiSlice } from '../apiSlice'
import { demandManagementApi } from '../demand-management/demand-management-api'
import { projectsApi } from '../ppm/projects-api'
import { DiscussionChannelTypes, discussionsApi } from './discussions-api'

const postMessage = vi.fn()
const getStatusOptions = vi.fn()
const getProject = vi.fn()

// The post call, whose outcome each test chooses.
vi.mock(import('@/src/services/api/discussions'), async (importOriginal) => ({
  ...(await importOriginal()),
  discussionsPostMessage: (...args: unknown[]) => postMessage(...args),
}))

// The request status options a post can invalidate, so a test can count its refetches.
vi.mock(
  import('@/src/services/api/intake-requests'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    intakeRequestsGetStatusOptions: (...args: unknown[]) =>
      getStatusOptions(...args),
  }),
)

// The project read a post can invalidate, so a test can count its refetches.
vi.mock(import('@/src/services/api/projects'), async (importOriginal) => ({
  ...(await importOriginal()),
  projectsGetProject: (...args: unknown[]) => getProject(...args),
}))

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

describe('discussionsApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    postMessage.mockResolvedValue('m-1')
    getStatusOptions.mockResolvedValue([])
    getProject.mockResolvedValue({ id: 'p-1', key: 'APOLLO' })
  })

  it('reloads the intake request after a post, since posting can add a participant', async () => {
    // Arrange — anything cached for the request, here its status options
    const store = createStore()
    const subscription = store.dispatch(
      demandManagementApi.endpoints.getIntakeRequestStatusOptions.initiate(
        'r-1',
      ),
    )
    await subscription
    expect(getStatusOptions).toHaveBeenCalledTimes(1)

    // Act
    await store.dispatch(
      discussionsApi.endpoints.postDiscussionMessage.initiate({
        channelType: DiscussionChannelTypes.IntakeRequest,
        ownerId: 'r-1',
        kind: DiscussionMessageKind.Public,
        body: 'Over to @[Dana Ortiz](employee:e-7)',
      }),
    )

    // Assert
    await waitFor(() => expect(getStatusOptions).toHaveBeenCalledTimes(2))
    subscription.unsubscribe()
  })

  it('leaves the project alone after a post, since posting changes nothing on it', async () => {
    // Arrange
    const store = createStore()
    const subscription = store.dispatch(
      projectsApi.endpoints.getProject.initiate('p-1'),
    )
    await subscription
    expect(getProject).toHaveBeenCalledTimes(1)

    // Act
    await store.dispatch(
      discussionsApi.endpoints.postDiscussionMessage.initiate({
        channelType: DiscussionChannelTypes.Project,
        ownerId: 'p-1',
        kind: DiscussionMessageKind.Public,
        body: 'Vendor contract signed',
      }),
    )

    // Assert
    expect(postMessage).toHaveBeenCalledWith('ppm.project', 'p-1', {
      kind: DiscussionMessageKind.Public,
      subject: undefined,
      body: 'Vendor contract signed',
    })
    await new Promise((resolve) => setTimeout(resolve, 0))
    expect(getProject).toHaveBeenCalledTimes(1)
    subscription.unsubscribe()
  })

  const postToRequest = (store: ReturnType<typeof createStore>) =>
    store.dispatch(
      discussionsApi.endpoints.postDiscussionMessage.initiate({
        channelType: DiscussionChannelTypes.IntakeRequest,
        ownerId: 'r-1',
        kind: DiscussionMessageKind.Public,
        body: 'Hello',
      }),
    )

  it.each([400, 403, 422])(
    'reloads nothing when a post is refused with a %i, and hands the error on',
    async (status) => {
      // Arrange
      const store = createStore()
      const subscription = store.dispatch(
        demandManagementApi.endpoints.getIntakeRequestStatusOptions.initiate(
          'r-1',
        ),
      )
      await subscription
      const error = refused({ status, detail: 'No.' })
      postMessage.mockRejectedValue(error)

      // Act
      const result = await postToRequest(store)
      await new Promise((resolve) => setTimeout(resolve, 0))

      // Assert
      expect(result).toEqual({ error })
      expect(getStatusOptions).toHaveBeenCalledTimes(1)
      subscription.unsubscribe()
    },
  )

  it('reloads after a server fault, since the post may have saved', async () => {
    // Arrange
    const store = createStore()
    const subscription = store.dispatch(
      demandManagementApi.endpoints.getIntakeRequestStatusOptions.initiate(
        'r-1',
      ),
    )
    await subscription
    postMessage.mockRejectedValue(refused({ status: 500 }))

    // Act
    await postToRequest(store)

    // Assert
    await waitFor(() => expect(getStatusOptions).toHaveBeenCalledTimes(2))
    subscription.unsubscribe()
  })
})
