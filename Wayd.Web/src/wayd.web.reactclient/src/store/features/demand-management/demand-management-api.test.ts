import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { demandManagementApi } from './demand-management-api'
import {
  DiscussionChannelTypes,
  discussionsApi,
} from '../common/discussions-api'
import { refused } from '@/src/services/api-response-error-test-utils'

const getIntakeRequests = vi.fn()
const getIntakeRequest = vi.fn()
const update = vi.fn()
const addParticipant = vi.fn()
const reroute = vi.fn()
const create = vi.fn()
const getIntakeDesk = vi.fn()
const changeStatus = vi.fn()
const withdraw = vi.fn()
const getStatusHistory = vi.fn()
const getArrivalStatuses = vi.fn()
const changeWorkflow = vi.fn()
const getActivities = vi.fn()
const updateDesk = vi.fn()
const changeEstimationScale = vi.fn()
const mergeTag = vi.fn()
const deleteFreeTag = vi.fn()
const getChannels = vi.fn()
const reorderChannels = vi.fn()
const getTagCategories = vi.fn()
const reorderTagCategories = vi.fn()
const getDiscussion = vi.fn()
const score = vi.fn()
const deleteTagCategory = vi.fn()

vi.mock(import('@/src/services/api/discussions'), async (importOriginal) => ({
  ...(await importOriginal()),
  discussionsGetDiscussion: (...args: unknown[]) => getDiscussion(...args),
}))

vi.mock(
  import('@/src/services/api/intake-requests'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    intakeRequestsGetIntakeRequests: (...args: unknown[]) =>
      getIntakeRequests(...args),
    intakeRequestsGetIntakeRequest: (...args: unknown[]) =>
      getIntakeRequest(...args),
    intakeRequestsUpdate: (...args: unknown[]) => update(...args),
    intakeRequestsAddParticipant: (...args: unknown[]) =>
      addParticipant(...args),
    intakeRequestsReroute: (...args: unknown[]) => reroute(...args),
    intakeRequestsCreate: (...args: unknown[]) => create(...args),
    intakeRequestsChangeStatus: (...args: unknown[]) => changeStatus(...args),
    intakeRequestsWithdraw: (...args: unknown[]) => withdraw(...args),
    intakeRequestsScore: (...args: unknown[]) => score(...args),
    intakeRequestsGetStatusHistory: (...args: unknown[]) =>
      getStatusHistory(...args),
    intakeRequestsGetArrivalStatuses: (...args: unknown[]) =>
      getArrivalStatuses(...args),
    intakeRequestsGetActivities: (...args: unknown[]) => getActivities(...args),
  }),
)

vi.mock(import('@/src/services/api/intake-desks'), async (importOriginal) => ({
  ...(await importOriginal()),
  intakeDesksGetIntakeDesk: (...args: unknown[]) => getIntakeDesk(...args),
  intakeDesksChangeWorkflow: (...args: unknown[]) => changeWorkflow(...args),
  intakeDesksUpdate: (...args: unknown[]) => updateDesk(...args),
  intakeDesksChangeEstimationScale: (...args: unknown[]) =>
    changeEstimationScale(...args),
}))

vi.mock(
  import('@/src/services/api/intake-channels'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    intakeChannelsGetIntakeChannels: (...args: unknown[]) =>
      getChannels(...args),
    intakeChannelsReorder: (...args: unknown[]) => reorderChannels(...args),
  }),
)

vi.mock(
  import('@/src/services/api/intake-request-tag-categories'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    intakeRequestTagCategoriesGetIntakeRequestTagCategories: (
      ...args: unknown[]
    ) => getTagCategories(...args),
    intakeRequestTagCategoriesReorder: (...args: unknown[]) =>
      reorderTagCategories(...args),
    intakeRequestTagCategoriesDelete: (...args: unknown[]) =>
      deleteTagCategory(...args),
  }),
)

vi.mock(
  import('@/src/services/api/intake-request-tags'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    intakeRequestTagsMerge: (...args: unknown[]) => mergeTag(...args),
    intakeRequestTagsDeleteFreeTag: (...args: unknown[]) =>
      deleteFreeTag(...args),
  }),
)

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

/** Lets an invalidation's refetch start before the test counts calls. */
const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

const details = (id: string) => ({
  summary: { id, key: 7, title: 'An ask' },
  substance: null,
  canEdit: false,
  canRemoveParticipants: false,
  canDelete: false,
  canAddParticipants: false,
})

describe('demandManagementApi', () => {
  beforeEach(() => {
    vi.resetAllMocks()
  })

  describe('getIntakeRequests', () => {
    it('asks the server for my requests rather than filtering the summaries', async () => {
      // Arrange
      getIntakeRequests.mockResolvedValue([])
      const store = createStore()

      // Act
      await store.dispatch(
        demandManagementApi.endpoints.getIntakeRequests.initiate({
          mine: true,
        }),
      )

      // Assert
      expect(getIntakeRequests).toHaveBeenCalledWith({
        deskId: undefined,
        mine: true,
        openOnly: undefined,
        assignedToMe: undefined,
        participating: undefined,
        closedSince: undefined,
      })
    })

    it('asks the server for open requests only, rather than filtering the summaries', async () => {
      // Arrange
      getIntakeRequests.mockResolvedValue([])
      const store = createStore()

      // Act
      await store.dispatch(
        demandManagementApi.endpoints.getIntakeRequests.initiate({
          openOnly: true,
        }),
      )

      // Assert
      expect(getIntakeRequests).toHaveBeenCalledWith({
        deskId: undefined,
        mine: undefined,
        openOnly: true,
        assignedToMe: undefined,
        participating: undefined,
        closedSince: undefined,
      })
    })

    it('passes the assignee, participant and closed-since filters to the server', async () => {
      // Arrange
      getIntakeRequests.mockResolvedValue([])
      const store = createStore()

      // Act
      await store.dispatch(
        demandManagementApi.endpoints.getIntakeRequests.initiate({
          assignedToMe: true,
          participating: true,
          closedSince: '2026-10-11T00:00:00.000Z',
        }),
      )

      // Assert
      expect(getIntakeRequests).toHaveBeenCalledWith({
        deskId: undefined,
        mine: undefined,
        openOnly: undefined,
        assignedToMe: true,
        participating: true,
        closedSince: '2026-10-11T00:00:00.000Z',
      })
    })
  })

  describe('getIntakeRequest', () => {
    it('reports a request the reader cannot see as a 404', async () => {
      // Arrange
      const failure = refused({ status: 404 })
      getIntakeRequest.mockRejectedValue(failure)
      const store = createStore()

      // Act
      const result = await store.dispatch(
        demandManagementApi.endpoints.getIntakeRequest.initiate('7'),
      )

      // Assert
      expect(result.data).toBeUndefined()
      expect(result.error).toEqual(failure)
    })

    it.each([
      ['refetches nothing after a 400', refused({ status: 400 }), 0],
      ['refetches nothing after a 422', refused({ status: 422 }), 0],
      ['refetches after a server failure', refused({ status: 500 }), 1],
    ])('%s', async (_, failure, refetches) => {
      // Arrange — the page reads the request by key; the change names its id.
      getIntakeRequest.mockResolvedValue(details('r-1'))
      addParticipant.mockRejectedValue(failure)
      const store = createStore()
      const subscription = store.dispatch(
        demandManagementApi.endpoints.getIntakeRequest.initiate('7'),
      )
      await subscription
      getIntakeRequest.mockClear()

      // Act
      await store.dispatch(
        demandManagementApi.endpoints.addIntakeRequestParticipant.initiate({
          requestId: 'r-1',
          employeeId: 'e-1',
        }),
      )
      await flush()

      // Assert
      expect(addParticipant).toHaveBeenCalledTimes(1)
      expect(getIntakeRequest).toHaveBeenCalledTimes(refetches)
      subscription.unsubscribe()
    })

    it('refetches a request opened by key when a change is made by its id', async () => {
      // Arrange
      getIntakeRequest.mockResolvedValue(details('r-1'))
      // The generated client resolves a 204 as null.
      addParticipant.mockResolvedValue(null)
      const store = createStore()
      const subscription = store.dispatch(
        demandManagementApi.endpoints.getIntakeRequest.initiate('7'),
      )
      await subscription

      // Act
      await store.dispatch(
        demandManagementApi.endpoints.addIntakeRequestParticipant.initiate({
          requestId: 'r-1',
          employeeId: 'e-1',
        }),
      )
      await new Promise((resolve) => setTimeout(resolve, 0))

      // Assert
      expect(addParticipant).toHaveBeenCalledWith('r-1', { employeeId: 'e-1' })
      expect(getIntakeRequest).toHaveBeenCalledTimes(2)
      subscription.unsubscribe()
    })
  })

  describe('a change to where requests are', () => {
    it.each([
      [
        'moving a request',
        (store: ReturnType<typeof createStore>) =>
          store.dispatch(
            demandManagementApi.endpoints.rerouteIntakeRequest.initiate({
              requestId: 'r-1',
              deskId: 'd-2',
              confirmWiderVisibility: false,
            }),
          ),
      ],
      [
        'submitting a request',
        (store: ReturnType<typeof createStore>) =>
          store.dispatch(
            demandManagementApi.endpoints.createIntakeRequest.initiate({
              title: 'An ask',
              description: 'Something',
              deskId: 'd-1',
              channelId: 'c-1',
            }),
          ),
      ],
      [
        'changing the status of a request',
        (store: ReturnType<typeof createStore>) =>
          store.dispatch(
            demandManagementApi.endpoints.changeIntakeRequestStatus.initiate({
              requestId: 'r-1',
              statusId: 's-2',
              reason: 'Budget went elsewhere',
            }),
          ),
      ],
      [
        'withdrawing a request',
        (store: ReturnType<typeof createStore>) =>
          store.dispatch(
            demandManagementApi.endpoints.withdrawIntakeRequest.initiate({
              requestId: 'r-1',
            }),
          ),
      ],
    ])(
      'refreshes a desk page already open after %s, whose waiting count and delete flag move',
      async (_change, dispatchChange) => {
        // Arrange
        getIntakeDesk.mockResolvedValue({ id: 'd-1', key: 1 })
        reroute.mockResolvedValue(null)
        changeStatus.mockResolvedValue(null)
        withdraw.mockResolvedValue(null)
        create.mockResolvedValue({ id: 'r-2', key: 8 })
        const store = createStore()
        const subscription = store.dispatch(
          demandManagementApi.endpoints.getIntakeDesk.initiate('1'),
        )
        await subscription

        // Act
        await dispatchChange(store)
        await new Promise((resolve) => setTimeout(resolve, 0))

        // Assert
        expect(getIntakeDesk).toHaveBeenCalledTimes(2)
        subscription.unsubscribe()
      },
    )
  })

  describe('getIntakeRequestStatusHistory', () => {
    it('refetches the history once the request moves to another status', async () => {
      // Arrange
      getStatusHistory.mockResolvedValue([])
      changeStatus.mockResolvedValue(null)
      const store = createStore()
      const subscription = store.dispatch(
        demandManagementApi.endpoints.getIntakeRequestStatusHistory.initiate(
          'r-1',
        ),
      )
      await subscription

      // Act
      await store.dispatch(
        demandManagementApi.endpoints.changeIntakeRequestStatus.initiate({
          requestId: 'r-1',
          statusId: 's-2',
        }),
      )
      await new Promise((resolve) => setTimeout(resolve, 0))

      // Assert
      expect(changeStatus).toHaveBeenCalledWith('r-1', { statusId: 's-2' })
      expect(getStatusHistory).toHaveBeenCalledTimes(2)
      subscription.unsubscribe()
    })
  })

  describe('changeIntakeDeskWorkflow', () => {
    it('refetches the statuses a request can arrive in on that desk', async () => {
      // Arrange
      getArrivalStatuses.mockResolvedValue({ statuses: [] })
      changeWorkflow.mockResolvedValue(null)
      const store = createStore()
      const subscription = store.dispatch(
        demandManagementApi.endpoints.getIntakeRequestArrivalStatuses.initiate({
          requestId: 'r-1',
          deskId: 'd-2',
        }),
      )
      await subscription

      // Act
      await store.dispatch(
        demandManagementApi.endpoints.changeIntakeDeskWorkflow.initiate({
          deskId: 'd-2',
          workflowId: 'w-2',
          decisions: [],
        }),
      )
      await new Promise((resolve) => setTimeout(resolve, 0))

      // Assert
      expect(changeWorkflow).toHaveBeenCalledWith('d-2', {
        workflowId: 'w-2',
        decisions: [],
      })
      expect(getArrivalStatuses).toHaveBeenCalledTimes(2)
      subscription.unsubscribe()
    })

    it('refetches the status history of a request already open, which the change moved', async () => {
      // Arrange
      getStatusHistory.mockResolvedValue([])
      changeWorkflow.mockResolvedValue(1)
      const store = createStore()
      const subscription = store.dispatch(
        demandManagementApi.endpoints.getIntakeRequestStatusHistory.initiate(
          'r-1',
        ),
      )
      await subscription

      // Act
      await store.dispatch(
        demandManagementApi.endpoints.changeIntakeDeskWorkflow.initiate({
          deskId: 'd-2',
          workflowId: 'w-2',
          decisions: [],
        }),
      )
      await new Promise((resolve) => setTimeout(resolve, 0))

      // Assert
      expect(getStatusHistory).toHaveBeenCalledTimes(2)
      subscription.unsubscribe()
    })
  })

  describe('updateIntakeRequest', () => {
    it('returns a validation failure as the client threw it, for the form to mark its fields', async () => {
      // Arrange
      const problem = refused({
        status: 422,
        errors: { Title: ['Title is required.'] },
      })
      update.mockRejectedValue(problem)
      const store = createStore()

      // Act
      const result = await store.dispatch(
        demandManagementApi.endpoints.updateIntakeRequest.initiate({
          id: 'r-1',
          title: '',
          description: 'Something',
          channelId: 'c-1',
        }),
      )

      // Assert
      expect(result.error).toEqual(problem)
    })
  })
  describe("requests' Activity after a change across many requests", () => {
    const change = {
      'a desk update, which unassigns a removed member': (
        store: ReturnType<typeof createStore>,
      ) => {
        updateDesk.mockResolvedValue(null)
        return store.dispatch(
          demandManagementApi.endpoints.updateIntakeDesk.initiate({
            id: 'd-1',
          } as never),
        )
      },
      'clearing the estimates on a scale change': (
        store: ReturnType<typeof createStore>,
      ) => {
        changeEstimationScale.mockResolvedValue(null)
        return store.dispatch(
          demandManagementApi.endpoints.changeIntakeDeskEstimationScale.initiate(
            { deskId: 'd-1', openEstimates: 'Clear' },
          ),
        )
      },
      'a desk workflow change': (store: ReturnType<typeof createStore>) => {
        changeWorkflow.mockResolvedValue(1)
        return store.dispatch(
          demandManagementApi.endpoints.changeIntakeDeskWorkflow.initiate({
            deskId: 'd-1',
            workflowId: 'w-2',
            decisions: [],
          }),
        )
      },
      'a free tag merge': (store: ReturnType<typeof createStore>) => {
        mergeTag.mockResolvedValue(null)
        return store.dispatch(
          demandManagementApi.endpoints.mergeIntakeRequestTag.initiate({
            id: 't-1',
            targetTagId: 't-2',
          }),
        )
      },
      'a free tag delete': (store: ReturnType<typeof createStore>) => {
        deleteFreeTag.mockResolvedValue(null)
        return store.dispatch(
          demandManagementApi.endpoints.deleteFreeIntakeRequestTag.initiate(
            't-1',
          ),
        )
      },
    }

    it.each(Object.keys(change) as (keyof typeof change)[])(
      'refetches after %s',
      async (name) => {
        // Arrange — the request page reads its Activity by the request's id, which none of these name.
        getActivities.mockResolvedValue({ items: [], totalCount: 0 })
        const store = createStore()
        const subscription = store.dispatch(
          demandManagementApi.endpoints.getIntakeRequestActivities.initiate({
            idOrKey: 'r-1',
            page: 1,
            pageSize: 20,
          }),
        )
        await subscription
        getActivities.mockClear()

        // Act
        await change[name](store)
        await flush()

        // Assert
        expect(getActivities).toHaveBeenCalledTimes(1)
        subscription.unsubscribe()
      },
    )

    it('refetches no Activity when the change is refused', async () => {
      // Arrange
      getActivities.mockResolvedValue({ items: [], totalCount: 0 })
      changeEstimationScale.mockRejectedValue(refused({ status: 400 }))
      const store = createStore()
      const subscription = store.dispatch(
        demandManagementApi.endpoints.getIntakeRequestActivities.initiate({
          idOrKey: 'r-1',
          page: 1,
          pageSize: 20,
        }),
      )
      await subscription
      getActivities.mockClear()

      // Act
      await store.dispatch(
        demandManagementApi.endpoints.changeIntakeDeskEstimationScale.initiate({
          deskId: 'd-1',
          openEstimates: 'Clear',
        }),
      )
      await flush()

      // Assert
      expect(changeEstimationScale).toHaveBeenCalledTimes(1)
      expect(getActivities).not.toHaveBeenCalled()
      subscription.unsubscribe()
    })
  })

  describe("a request's conversation", () => {
    /** Subscribes to the request page's conversation, keyed by the request's id. */
    const watchDiscussion = async (store: ReturnType<typeof createStore>) => {
      getDiscussion.mockResolvedValue({})
      const subscription = store.dispatch(
        discussionsApi.endpoints.getDiscussion.initiate({
          channelType: DiscussionChannelTypes.IntakeRequest,
          ownerId: 'r-1',
        }),
      )
      await subscription
      getDiscussion.mockClear()
      // Wrapped: returned bare, the async function would await the subscription itself.
      return { subscription }
    }

    it.each([
      [
        'a change to the request, which the conversation shows between its messages',
        (store: ReturnType<typeof createStore>) => {
          withdraw.mockResolvedValue(null)
          return store.dispatch(
            demandManagementApi.endpoints.withdrawIntakeRequest.initiate({
              requestId: 'r-1',
            }),
          )
        },
      ],
      [
        'a score, which the conversation shows as an entry',
        (store: ReturnType<typeof createStore>) => {
          score.mockResolvedValue('s-1')
          return store.dispatch(
            demandManagementApi.endpoints.scoreIntakeRequest.initiate({
              requestId: 'r-1',
              ratings: [],
            }),
          )
        },
      ],
      [
        'a change across many requests that names none of them',
        (store: ReturnType<typeof createStore>) => {
          deleteFreeTag.mockResolvedValue(null)
          return store.dispatch(
            demandManagementApi.endpoints.deleteFreeIntakeRequestTag.initiate(
              't-1',
            ),
          )
        },
      ],
    ])('refetches after %s', async (_, act) => {
      // Arrange
      const store = createStore()
      const { subscription } = await watchDiscussion(store)

      // Act
      await act(store)
      await flush()

      // Assert
      expect(getDiscussion).toHaveBeenCalledTimes(1)
      subscription.unsubscribe()
    })

    it('refetches nothing when the change is refused', async () => {
      // Arrange
      withdraw.mockRejectedValue(refused({ status: 400 }))
      const store = createStore()
      const { subscription } = await watchDiscussion(store)

      // Act
      await store.dispatch(
        demandManagementApi.endpoints.withdrawIntakeRequest.initiate({
          requestId: 'r-1',
        }),
      )
      await flush()

      // Assert
      expect(withdraw).toHaveBeenCalledTimes(1)
      expect(getDiscussion).not.toHaveBeenCalled()
      subscription.unsubscribe()
    })
  })

  it('refetches an open desk when a tag category it offered is deleted', async () => {
    // Arrange — the delete takes the category off every desk that offered it.
    getIntakeDesk.mockResolvedValue({ id: 'd-1', key: 1 })
    deleteTagCategory.mockResolvedValue(null)
    const store = createStore()
    const subscription = store.dispatch(
      demandManagementApi.endpoints.getIntakeDesk.initiate('1'),
    )
    await subscription
    getIntakeDesk.mockClear()

    // Act
    await store.dispatch(
      demandManagementApi.endpoints.deleteIntakeRequestTagCategory.initiate(
        'c-1',
      ),
    )
    await flush()

    // Assert
    expect(getIntakeDesk).toHaveBeenCalledTimes(1)
    subscription.unsubscribe()
  })

  describe('reordering', () => {
    it.each([
      ['after a reorder', undefined],
      [
        'after a refused reorder, whose list was out of date',
        refused({ status: 400 }),
      ],
    ])('refetches the channels %s', async (_, failure) => {
      // Arrange
      getChannels.mockResolvedValue([])
      if (failure) reorderChannels.mockRejectedValue(failure)
      else reorderChannels.mockResolvedValue(null)
      const store = createStore()
      const subscription = store.dispatch(
        demandManagementApi.endpoints.getIntakeChannels.initiate({
          includeArchived: true,
        }),
      )
      await subscription
      getChannels.mockClear()

      // Act
      await store.dispatch(
        demandManagementApi.endpoints.reorderIntakeChannels.initiate({
          orderedChannelIds: ['c-2', 'c-1'],
        }),
      )
      await flush()

      // Assert
      expect(getChannels).toHaveBeenCalledTimes(1)
      subscription.unsubscribe()
    })

    it.each([
      ['after a reorder', undefined, 1],
      ['but not the requests after a refused one', refused({ status: 400 }), 0],
    ])(
      'refetches the tag categories %s',
      async (_, failure, requestRefetches) => {
        // Arrange — requests list their tags in category order.
        getTagCategories.mockResolvedValue([])
        getIntakeRequest.mockResolvedValue(details('r-1'))
        if (failure) reorderTagCategories.mockRejectedValue(failure)
        else reorderTagCategories.mockResolvedValue(null)
        const store = createStore()
        const categories = store.dispatch(
          demandManagementApi.endpoints.getIntakeRequestTagCategories.initiate({
            includeInactive: true,
          }),
        )
        const request = store.dispatch(
          demandManagementApi.endpoints.getIntakeRequest.initiate('7'),
        )
        await Promise.all([categories, request])
        getTagCategories.mockClear()
        getIntakeRequest.mockClear()

        // Act
        await store.dispatch(
          demandManagementApi.endpoints.reorderIntakeRequestTagCategories.initiate(
            { orderedCategoryIds: ['a-2', 'a-1'] },
          ),
        )
        await flush()

        // Assert
        expect(getTagCategories).toHaveBeenCalledTimes(1)
        expect(getIntakeRequest).toHaveBeenCalledTimes(requestRefetches)
        categories.unsubscribe()
        request.unsubscribe()
      },
    )
  })
})
