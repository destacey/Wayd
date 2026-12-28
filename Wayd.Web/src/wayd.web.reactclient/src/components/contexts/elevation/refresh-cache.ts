import type { ElevationArea } from '@/src/services/api/wayd.schemas'
import type { AppDispatch, RootState } from '@/src/store'
import { apiSlice } from '@/src/store/features/apiSlice'
import { DiscussionChannelTypes } from '@/src/store/features/common/discussion-tags'
import { QueryTags } from '@/src/store/features/query-tags'

type QueryCacheKey = keyof RootState['api']['provided']['keys']

/** What a response showing an area's private records is tagged with. */
const TAGS_BY_AREA: Record<ElevationArea, QueryTags[]> = {
  Roadmaps: [
    QueryTags.Roadmap,
    QueryTags.RoadmapItem,
    QueryTags.RoadmapActivity,
    QueryTags.DeadLetterMessage,
  ],
  StoryMaps: [
    QueryTags.StoryMap,
    QueryTags.StoryMapList,
    QueryTags.StoryMapEditorTeamMembers,
  ],
  PlanningPoker: [QueryTags.PokerSession, QueryTags.PokerSessionRound],
  // A desk's poker sessions are open to whoever runs the desk.
  DemandManagement: [
    QueryTags.IntakeRequest,
    QueryTags.IntakeDesk,
    QueryTags.IntakeRequestTagCategory,
    QueryTags.IntakeRequestScore,
    QueryTags.IntakeRequestEstimate,
    QueryTags.PokerSession,
    QueryTags.PokerSessionRound,
    QueryTags.DeadLetterMessage,
  ],
  // Only in the history of admin access: it opens nothing.
  TimeAway: [],
}

/**
 * The conversations on intake requests, which hold notes for a desk's agents
 * alone. Conversations on other records share the tag and stay.
 */
const intakeDiscussionTags = ({ api }: RootState) =>
  Object.keys(api.provided.tags[QueryTags.Discussion] ?? {})
    .filter((id) => id.startsWith(`${DiscussionChannelTypes.IntakeRequest}:`))
    .map((id) => ({ type: QueryTags.Discussion, id }))

const EVERY_OTHER_TAG = Object.values(QueryTags).filter(
  (tag) => tag !== QueryTags.AccessElevation,
)

/**
 * Brings every cached response in step with the areas now elevated.
 *
 * A response keeps its data until the new one arrives, because a record page
 * without data shows its skeleton, and that discards whatever is typed into a
 * form on it. The exception is a response of an area that ended, which goes at
 * once: a refused reload would otherwise leave the private record on screen.
 */
export const refreshCache =
  (ended: ElevationArea[]) =>
  (dispatch: AppDispatch, getState: () => RootState) => {
    if (ended.length > 0) {
      const { queries, provided } = getState().api
      const hidden = apiSlice.util.selectInvalidatedBy(getState(), [
        QueryTags.GlobalSearch,
        ...ended.flatMap((area) => TAGS_BY_AREA[area]),
        ...(ended.includes('DemandManagement')
          ? intakeDiscussionTags(getState())
          : []),
      ])
      // An untagged response could be of any area.
      const untagged = Object.keys(queries).filter(
        (key) => !provided.keys[key as QueryCacheKey]?.length,
      )

      // A mounted query whose entry is removed loads again by itself.
      const removed = new Set([
        ...hidden.map(({ queryCacheKey }) => queryCacheKey),
        ...untagged,
      ])
      for (const key of removed) {
        dispatch(
          apiSlice.internalActions.removeQueryResult({
            queryCacheKey: key as QueryCacheKey,
          }),
        )
      }
    }

    dispatch(apiSlice.util.invalidateTags(EVERY_OTHER_TAG))
  }
