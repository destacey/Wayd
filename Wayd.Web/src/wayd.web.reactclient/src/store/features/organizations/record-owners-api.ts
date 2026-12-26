import {
  recordOwnersChange,
  recordOwnersCorrectPeriod,
  recordOwnersGet,
} from '@/src/services/api/record-owners'
import {
  ChangeRecordOwnerRequest,
  CorrectRecordOwnerPeriodRequest,
  RecordOwnerDetailsDto,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { fromApi, unlessRefused } from '../from-api'
import { QueryTags } from '../query-tags'

/** The kinds of record a business organization can own, as the server registers them. */
export const OwnershipSubjectTypes = {
  /** A team or a team of teams. */
  Team: 'organization.team',
} as const

export type OwnershipSubjectType =
  (typeof OwnershipSubjectTypes)[keyof typeof OwnershipSubjectTypes]

/** A record that a business organization can own. */
export interface OwnershipSubject {
  subjectType: OwnershipSubjectType
  subjectId: string
}

/**
 * Everything that shows a record's owner. Refreshed by type: an owner is
 * inherited, so one change can reach any record beneath.
 */
export const ownerDependentTags = [
  QueryTags.RecordOwner,
  QueryTags.Team,
  QueryTags.FunctionalOrganizationChart,
] as const

/**
 * What setting an owner refreshes. An organization that owns a record can no
 * longer be deleted, so the organizations are read again too.
 */
const ownerWriteTags = (subjectId: string) => [
  ...ownerDependentTags,
  QueryTags.BusinessOrganization,
  { type: QueryTags.ActivityLog, id: subjectId },
]

export const recordOwnersApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getRecordOwner: builder.query<RecordOwnerDetailsDto, OwnershipSubject>({
      queryFn: ({ subjectType, subjectId }) =>
        fromApi(() => recordOwnersGet(subjectType, subjectId)),
      providesTags: [QueryTags.RecordOwner],
    }),

    changeRecordOwner: builder.mutation<
      void,
      OwnershipSubject & { request: ChangeRecordOwnerRequest }
    >({
      queryFn: ({ subjectType, subjectId, request }) =>
        fromApi(() => recordOwnersChange(subjectType, subjectId, request)),
      invalidatesTags: unlessRefused((_result, { subjectId }) =>
        ownerWriteTags(subjectId),
      ),
    }),

    correctRecordOwnerPeriod: builder.mutation<
      void,
      OwnershipSubject & {
        periodId: string
        request: CorrectRecordOwnerPeriodRequest
      }
    >({
      queryFn: ({ subjectType, subjectId, periodId, request }) =>
        fromApi(() =>
          recordOwnersCorrectPeriod(subjectType, subjectId, periodId, request),
        ),
      invalidatesTags: unlessRefused((_result, { subjectId }) =>
        ownerWriteTags(subjectId),
      ),
    }),
  }),
})

export const {
  useGetRecordOwnerQuery,
  useChangeRecordOwnerMutation,
  useCorrectRecordOwnerPeriodMutation,
} = recordOwnersApi
