import { toInstant } from '@/src/utils/instant'
import {
  meGetHomeContext,
  meGetIncidents,
  meGetDoneWorkItemCount,
  meGetTeamsSummary,
  meGetUpcomingReleases,
  meGetWorkItems,
} from '@/src/services/api/me'
import {
  HomeContextResponse,
  MyTeamsSummaryResponse,
  StatusCategory,
  TeamProductIncidentDto,
  TeamProductReleasesDto,
  WorkItemListDto,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi } from '../from-api'

/** Which of the caller's work items to fetch from `api/me/work-items`. */
export interface MyWorkItemsArgs {
  statusCategories?: StatusCategory[]
}

/**
 * Which of the caller's teams and teams of teams `api/me/teams/summary`
 * summarises; either left out or empty means all of them.
 */
export interface MyTeamsSummaryArgs {
  teamIds?: string[]
  teamOfTeamsIds?: string[]
}

/** The caller's own records, from `api/me`. */
export const meApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getHomeContext: builder.query<HomeContextResponse, void>({
      queryFn: () => fromApi(() => meGetHomeContext()),
    }),
    getMyTeamsSummary: builder.query<
      MyTeamsSummaryResponse,
      MyTeamsSummaryArgs | void
    >({
      queryFn: (args) =>
        fromApi(() =>
          meGetTeamsSummary({
            teamIds: args?.teamIds?.length ? args.teamIds : undefined,
            teamOfTeamsIds: args?.teamOfTeamsIds?.length
              ? args.teamOfTeamsIds
              : undefined,
          }),
        ),
    }),
    getMyWorkItems: builder.query<WorkItemListDto[], MyWorkItemsArgs>({
      queryFn: ({ statusCategories }) =>
        fromApi(() => meGetWorkItems({ statusCategories })),
      providesTags: () => [QueryTags.EmployeeWorkItems],
    }),
    /** How many work items the caller finished at or after `doneFrom`, an ISO 8601 instant. */
    getMyDoneWorkItemCount: builder.query<number, string>({
      queryFn: (doneFrom) =>
        fromApi(
          async () =>
            (
              await meGetDoneWorkItemCount({
                doneFrom: toInstant(new Date(doneFrom)),
              })
            ).count,
        ),
      providesTags: () => [QueryTags.EmployeeWorkItems],
    }),
    getMyIncidents: builder.query<TeamProductIncidentDto[], void>({
      queryFn: () => fromApi(() => meGetIncidents()),
      // An incident change, a team linked to or unlinked from a product, or a product's status leaving or
      // entering Proposed and Active, can move one in or out of the list.
      providesTags: [
        { type: QueryTags.Incident, id: 'LIST' },
        { type: QueryTags.ProductTeamLink, id: 'LIST' },
        { type: QueryTags.Product, id: 'LIST' },
      ],
    }),
    getMyUpcomingReleases: builder.query<TeamProductReleasesDto, number>({
      queryFn: (days) => fromApi(() => meGetUpcomingReleases({ days })),
      // A release, a version or a package's manifest changing, a team linked to or unlinked from a product, or a
      // product's status leaving or entering Proposed and Active, can move one in or out of the list.
      providesTags: [
        { type: QueryTags.Release, id: 'LIST' },
        { type: QueryTags.Version, id: 'LIST' },
        { type: QueryTags.ReleasePackage, id: 'LIST' },
        { type: QueryTags.ProductTeamLink, id: 'LIST' },
        { type: QueryTags.Product, id: 'LIST' },
      ],
    }),
  }),
})

export const {
  useGetHomeContextQuery,
  useGetMyIncidentsQuery,
  useGetMyDoneWorkItemCountQuery,
  useGetMyTeamsSummaryQuery,
  useGetMyUpcomingReleasesQuery,
  useGetMyWorkItemsQuery,
} = meApi
