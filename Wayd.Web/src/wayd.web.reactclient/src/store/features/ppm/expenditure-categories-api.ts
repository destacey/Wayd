import {
  expenditureCategoriesActivate,
  expenditureCategoriesArchive,
  expenditureCategoriesCreate,
  expenditureCategoriesDelete,
  expenditureCategoriesGetExpenditureCategories,
  expenditureCategoriesGetExpenditureCategory,
  expenditureCategoriesGetExpenditureCategoryOptions,
  expenditureCategoriesUpdate,
} from '@/src/services/api/expenditure-categories'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import {
  CreateExpenditureCategoryRequest,
  ExpenditureCategoryDetailsDto,
  ExpenditureCategoryListDto,
  UpdateExpenditureCategoryRequest,
} from '@/src/services/api/wayd.schemas'
import type { BaseOptionType } from 'antd/es/select'

export const expenditureCategoriesApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getExpenditureCategories: builder.query<ExpenditureCategoryListDto[], void>(
      {
        queryFn: () =>
          fromApi(() => expenditureCategoriesGetExpenditureCategories()),
        providesTags: () => [
          { type: QueryTags.ExpenditureCategory, id: 'LIST' },
        ],
      },
    ),
    getExpenditureCategory: builder.query<
      ExpenditureCategoryDetailsDto,
      number
    >({
      queryFn: (id) =>
        fromApi(() => expenditureCategoriesGetExpenditureCategory(id)),
      providesTags: (result, error, arg) => [
        { type: QueryTags.ExpenditureCategory, id: arg },
      ],
    }),
    createExpenditureCategory: builder.mutation<
      number,
      CreateExpenditureCategoryRequest
    >({
      queryFn: (request) => fromApi(() => expenditureCategoriesCreate(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.ExpenditureCategory, id: 'LIST' },
      ]),
    }),
    updateExpenditureCategory: builder.mutation<
      void,
      UpdateExpenditureCategoryRequest
    >({
      queryFn: (request) =>
        fromApi(() => expenditureCategoriesUpdate(request.id, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ExpenditureCategory, id: 'LIST' },
        { type: QueryTags.ExpenditureCategory, id: arg.id },
      ]),
    }),
    activateExpenditureCategory: builder.mutation<void, number>({
      queryFn: (id) => fromApi(() => expenditureCategoriesActivate(id)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ExpenditureCategory, id: 'LIST' },
        { type: QueryTags.ExpenditureCategory, id: arg },
      ]),
    }),
    archiveExpenditureCategory: builder.mutation<void, number>({
      queryFn: (id) => fromApi(() => expenditureCategoriesArchive(id)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.ExpenditureCategory, id: 'LIST' },
        { type: QueryTags.ExpenditureCategory, id: arg },
      ]),
    }),
    deleteExpenditureCategory: builder.mutation<void, number>({
      queryFn: (id) => fromApi(() => expenditureCategoriesDelete(id)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.ExpenditureCategory, id: 'LIST' },
      ]),
    }),
    getExpenditureCategoryOptions: builder.query<
      BaseOptionType[],
      boolean | undefined
    >({
      queryFn: (includeArchived = false) =>
        fromApi(async () => {
          const categories =
            await expenditureCategoriesGetExpenditureCategoryOptions({
              includeArchived: includeArchived,
            })

          const data: BaseOptionType[] = categories
            .sort((a, b) => a.name.localeCompare(b.name))
            .map((category) => ({
              label: category.name,
              value: category.id,
            }))
          return data
        }),
    }),
  }),
})

export const {
  useGetExpenditureCategoriesQuery,
  useGetExpenditureCategoryQuery,
  useCreateExpenditureCategoryMutation,
  useUpdateExpenditureCategoryMutation,
  useActivateExpenditureCategoryMutation,
  useArchiveExpenditureCategoryMutation,
  useDeleteExpenditureCategoryMutation,
  useGetExpenditureCategoryOptionsQuery,
} = expenditureCategoriesApi
