import type { ElevationArea } from '@/src/services/api/wayd.schemas'
import type { AppDispatch, RootState } from '@/src/store'
import { apiSlice } from '@/src/store/features/apiSlice'
import { QueryTags } from '@/src/store/features/query-tags'

type QueryCacheKey = keyof RootState['api']['provided']['keys']

/** What a response showing an area's private records is tagged with. */
const TAGS_BY_AREA: Record<ElevationArea, QueryTags[]> = {
  Roadmaps: [
    QueryTags.Roadmap,
    QueryTags.RoadmapItem,
    QueryTags.RoadmapActivity,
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
  ],
  TimeAway: [QueryTags.EmployeeTimeAway],
}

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
      const hidden = apiSlice.util.selectInvalidatedBy(
        getState(),
        ended.flatMap((area) => TAGS_BY_AREA[area]),
      )
      // An untagged response, such as a search result, could be of any area.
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
