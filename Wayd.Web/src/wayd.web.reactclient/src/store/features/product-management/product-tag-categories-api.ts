import {
  productTagCategoriesAddTag,
  productTagCategoriesCreate,
  productTagCategoriesDelete,
  productTagCategoriesDeleteTag,
  productTagCategoriesGetProductTagCategories,
  productTagCategoriesRenameTag,
  productTagCategoriesReorder,
  productTagCategoriesSetActive,
  productTagCategoriesSetTagActive,
  productTagCategoriesUpdate,
} from '@/src/services/api/product-tag-categories'
import { apiSlice } from '../apiSlice'
import {
  AddProductTagRequest,
  CreateProductTagCategoryRequest,
  ObjectIdAndKey,
  ProductTagCategoryDto,
  RenameProductTagRequest,
  ReorderProductTagCategoriesRequest,
  SetProductTagCategoryActiveRequest,
  UpdateProductTagCategoryRequest,
} from '@/src/services/api/wayd.schemas'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'

/** Adds a tag to one category. The category owns the tag, so its id travels with the request. */
export interface AddProductTagArgs extends AddProductTagRequest {
  categoryId: string
}

/** Renames a tag in one category. */
export interface RenameProductTagArgs extends RenameProductTagRequest {
  categoryId: string
  tagId: string
}

/** Retires a tag from new use, or puts it back. */
export interface SetProductTagActiveArgs {
  categoryId: string
  tagId: string
  isActive: boolean
}

/** Deletes a tag no product carries. */
export interface DeleteProductTagArgs {
  categoryId: string
  tagId: string
}

export const productTagCategoriesApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    /**
     * The product tag catalog, each category carrying its own tag options.
     *
     * @param isActive narrows to active or inactive categories; undefined returns both. A picker
     * passes true, since an inactive category cannot be tagged against.
     */
    getProductTagCategories: builder.query<
      ProductTagCategoryDto[],
      boolean | undefined
    >({
      queryFn: (isActive = undefined) =>
        fromApi(() =>
          productTagCategoriesGetProductTagCategories({
            isActive: isActive,
          }),
        ),
      providesTags: () => [{ type: QueryTags.ProductTagCategory, id: 'LIST' }],
    }),
    createProductTagCategory: builder.mutation<
      ObjectIdAndKey,
      CreateProductTagCategoryRequest
    >({
      queryFn: (request) => fromApi(() => productTagCategoriesCreate(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.ProductTagCategory, id: 'LIST' },
        // The tag search lists every tag in every category, with counts.
        { type: QueryTags.ProductTag, id: 'LIST' },
      ]),
    }),
    updateProductTagCategory: builder.mutation<
      void,
      UpdateProductTagCategoryRequest
    >({
      queryFn: (request) =>
        fromApi(() => productTagCategoriesUpdate(request.id, request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.ProductTagCategory, id: 'LIST' },
        // The tag search lists every tag in every category, with counts.
        { type: QueryTags.ProductTag, id: 'LIST' },
        // Every product's tags carry their category's name.
        QueryTags.Product,
      ]),
    }),
    setProductTagCategoryActive: builder.mutation<
      void,
      SetProductTagCategoryActiveRequest
    >({
      queryFn: (request) =>
        fromApi(() => productTagCategoriesSetActive(request.id, request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.ProductTagCategory, id: 'LIST' },
        // The tag search lists every tag in every category, with counts.
        { type: QueryTags.ProductTag, id: 'LIST' },
      ]),
    }),
    // Takes every category, not the moved one: position is relative, so the API
    // refuses a partial list rather than silently renumbering half the set.
    reorderProductTagCategories: builder.mutation<
      void,
      ReorderProductTagCategoriesRequest
    >({
      queryFn: (request) => fromApi(() => productTagCategoriesReorder(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.ProductTagCategory, id: 'LIST' },
        // The tag search lists every tag in every category, with counts.
        { type: QueryTags.ProductTag, id: 'LIST' },
      ]),
    }),
    deleteProductTagCategory: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => productTagCategoriesDelete(id)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.ProductTagCategory, id: 'LIST' },
        // The tag search lists every tag in every category, with counts.
        { type: QueryTags.ProductTag, id: 'LIST' },
      ]),
    }),
    // The tag endpoints hang off their category, and the list query is the only
    // read of either — so every one of them invalidates that single LIST tag
    // rather than a tag of its own.
    addProductTag: builder.mutation<string, AddProductTagArgs>({
      queryFn: ({ categoryId, ...request }) =>
        fromApi(() => productTagCategoriesAddTag(categoryId, request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.ProductTagCategory, id: 'LIST' },
        // The tag search lists every tag in every category, with counts.
        { type: QueryTags.ProductTag, id: 'LIST' },
      ]),
    }),
    renameProductTag: builder.mutation<void, RenameProductTagArgs>({
      queryFn: ({ categoryId, tagId, ...request }) =>
        fromApi(() =>
          productTagCategoriesRenameTag(categoryId, tagId, request),
        ),
      invalidatesTags: unlessRefused([
        { type: QueryTags.ProductTagCategory, id: 'LIST' },
        // The tag search lists every tag in every category, with counts.
        { type: QueryTags.ProductTag, id: 'LIST' },
        // Every product carrying the tag shows its name.
        QueryTags.Product,
      ]),
    }),
    setProductTagActive: builder.mutation<void, SetProductTagActiveArgs>({
      queryFn: ({ categoryId, tagId, isActive }) =>
        fromApi(() =>
          productTagCategoriesSetTagActive(categoryId, tagId, { isActive }),
        ),
      invalidatesTags: unlessRefused([
        { type: QueryTags.ProductTagCategory, id: 'LIST' },
        // The tag search lists every tag in every category, with counts.
        { type: QueryTags.ProductTag, id: 'LIST' },
      ]),
    }),
    deleteProductTag: builder.mutation<void, DeleteProductTagArgs>({
      queryFn: ({ categoryId, tagId }) =>
        fromApi(() => productTagCategoriesDeleteTag(categoryId, tagId)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.ProductTagCategory, id: 'LIST' },
        // The tag search lists every tag in every category, with counts.
        { type: QueryTags.ProductTag, id: 'LIST' },
      ]),
    }),
  }),
})

export const {
  useGetProductTagCategoriesQuery,
  useCreateProductTagCategoryMutation,
  useUpdateProductTagCategoryMutation,
  useSetProductTagCategoryActiveMutation,
  useDeleteProductTagCategoryMutation,
  useReorderProductTagCategoriesMutation,
  useAddProductTagMutation,
  useRenameProductTagMutation,
  useSetProductTagActiveMutation,
  useDeleteProductTagMutation,
} = productTagCategoriesApi
