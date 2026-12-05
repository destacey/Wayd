import {
  holidayCalendarsAddHoliday,
  holidayCalendarsChangeHoliday,
  holidayCalendarsCreate,
  holidayCalendarsDelete,
  holidayCalendarsGet,
  holidayCalendarsGetActivities,
  holidayCalendarsGetList,
  holidayCalendarsRemoveHoliday,
  holidayCalendarsUpdate,
} from '@/src/services/api/holiday-calendars'
import {
  CreateHolidayCalendarRequest,
  HolidayCalendarDetailsDto,
  HolidayCalendarListDto,
  HolidayRequest,
  ObjectIdAndKey,
  PagedResponseOfActivityLogDto,
  UpdateHolidayCalendarRequest,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'

export interface HolidayMutationArg {
  calendarId: string
  request: HolidayRequest
}

export const holidayCalendarsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getHolidayCalendars: builder.query<HolidayCalendarListDto[], void>({
      queryFn: () => fromApi(() => holidayCalendarsGetList()),
      providesTags: [{ type: QueryTags.HolidayCalendar, id: 'LIST' }],
    }),
    getHolidayCalendar: builder.query<HolidayCalendarDetailsDto, string>({
      queryFn: (idOrKey) => fromApi(() => holidayCalendarsGet(idOrKey)),
      providesTags: (result) => [
        { type: QueryTags.HolidayCalendar, id: result?.id ?? 'DETAIL' },
      ],
    }),
    getHolidayCalendarActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          holidayCalendarsGetActivities(String(idOrKey), {
            page: page,
            pageSize: pageSize,
          }),
        ),
      providesTags: (result, error, { idOrKey }) => [
        { type: QueryTags.ActivityLog, id: String(idOrKey) },
      ],
    }),
    createHolidayCalendar: builder.mutation<
      ObjectIdAndKey,
      CreateHolidayCalendarRequest
    >({
      queryFn: (request) => fromApi(() => holidayCalendarsCreate(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.HolidayCalendar, id: 'LIST' },
      ]),
    }),
    updateHolidayCalendar: builder.mutation<void, UpdateHolidayCalendarRequest>(
      {
        queryFn: (request) =>
          fromApi(() => holidayCalendarsUpdate(request.id, request)),
        invalidatesTags: unlessRefused((result, arg) => [
          { type: QueryTags.HolidayCalendar, id: 'LIST' },
          { type: QueryTags.HolidayCalendar, id: arg.id },
          { type: QueryTags.ActivityLog, id: arg.id },
        ]),
      },
    ),
    deleteHolidayCalendar: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => holidayCalendarsDelete(id)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.HolidayCalendar, id: 'LIST' },
      ]),
    }),
    addHoliday: builder.mutation<string, HolidayMutationArg>({
      queryFn: ({ calendarId, request }) =>
        fromApi(() => holidayCalendarsAddHoliday(calendarId, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.HolidayCalendar, id: 'LIST' },
        { type: QueryTags.HolidayCalendar, id: arg.calendarId },
        { type: QueryTags.ActivityLog, id: arg.calendarId },
      ]),
    }),
    changeHoliday: builder.mutation<
      void,
      HolidayMutationArg & { holidayId: string }
    >({
      queryFn: ({ calendarId, holidayId, request }) =>
        fromApi(() =>
          holidayCalendarsChangeHoliday(calendarId, holidayId, request),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.HolidayCalendar, id: arg.calendarId },
        { type: QueryTags.ActivityLog, id: arg.calendarId },
      ]),
    }),
    removeHoliday: builder.mutation<
      void,
      { calendarId: string; holidayId: string }
    >({
      queryFn: ({ calendarId, holidayId }) =>
        fromApi(() => holidayCalendarsRemoveHoliday(calendarId, holidayId)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.HolidayCalendar, id: 'LIST' },
        { type: QueryTags.HolidayCalendar, id: arg.calendarId },
        { type: QueryTags.ActivityLog, id: arg.calendarId },
      ]),
    }),
  }),
})

export const {
  useGetHolidayCalendarsQuery,
  useGetHolidayCalendarQuery,
  useGetHolidayCalendarActivitiesQuery,
  useLazyGetHolidayCalendarActivitiesQuery,
  useCreateHolidayCalendarMutation,
  useUpdateHolidayCalendarMutation,
  useDeleteHolidayCalendarMutation,
  useAddHolidayMutation,
  useChangeHolidayMutation,
  useRemoveHolidayMutation,
} = holidayCalendarsApi
