import {
  productsAddDependency,
  productsChangeDependencyTerms,
  productsChangeStatus,
  productsCreate,
  productsDelete,
  productsEndDependency,
  productsGetActivities,
  productsGetDependencies,
  productsGetProduct,
  productsGetProducts,
  productsGetStatusHistory,
  productsGetStatusOptions,
  productsGetStatusWorkflow,
  productsGetTeamProducts,
  productsGetTeams,
  productsLinkExternally,
  productsRemoveDependency,
  productsReparent,
  productsRetype,
  productsSetTeamProducts,
  productsSetTeams,
  productsTag,
  productsTagByName,
  productsUnlinkTeam,
  productsUntag,
  productsUpdate,
  productsUpdateDependency,
} from '@/src/services/api/products'
import { apiSlice } from '../apiSlice'
import {
  AddProductDependencyRequest,
  ChangeProductDependencyTermsRequest,
  ChangeProductStatusRequest,
  EndProductDependencyRequest,
  ProductTeamLinkDto,
  ProductDependenciesDto,
  RemoveProductDependencyRequest,
  UpdateProductDependencyRequest,
  CreateProductRequest,
  ObjectIdAndKey,
  ProductDto,
  ReparentProductRequest,
  StatusOptionDto,
  StatusTransitionDto,
  StatusWorkflowDetailsDto,
  LinkProductExternallyRequest,
  RetypeProductRequest,
  UpdateProductRequest,
  PagedResponseOfActivityLogDto,
  StatusCategory,
} from '@/src/services/api/wayd.schemas'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'

export interface GetProductsRequest {
  parentId?: string
  productTypeId?: string
  statusCategory?: StatusCategory[]
  tagId?: string[]
}

export interface ProductDependencyMutationArgs<TRequest> {
  /** The product that has the dependency. */
  productId: string
  dependencyId: string
  /** The product depended on, whose Activity lists the change too. */
  dependsOnProductId: string
  request: TRequest
}

/**
 * Every dependency list, and the Activity of both products — each lists a change to the link between them.
 * Activity is tagged by whatever the page fetched it with, which for a product page is its id.
 */
const dependencyChangeTags = (
  productId: string,
  dependsOnProductId: string,
) => [
  { type: QueryTags.ProductDependency, id: 'LIST' },
  { type: QueryTags.ActivityLog, id: productId },
  { type: QueryTags.ActivityLog, id: dependsOnProductId },
]

/**
 * What renaming or moving a product can change.
 *
 * Every dependency row carries both ends' names and ancestry, and is rolled up onto every ancestor of
 * either end, so a product's name or place in the tree reaches dependency lists the mutation cannot name
 * — including those of products the reader expanded on a map. A move also changes which links roll up
 * where, and which fall inside a subtree and drop out of it.
 */
export const productIdentityTags = (productId: string) => [
  { type: QueryTags.Product, id: 'LIST' },
  { type: QueryTags.Product, id: productId },
  { type: QueryTags.ProductDependency, id: 'LIST' },
  { type: QueryTags.ProductTeamLink, id: 'LIST' },
]

/**
 * Every record that prints a product's name: versions, releases, package components and incidents. None
 * is tagged with the product, so each is refreshed whole when one might have been renamed.
 */
export const productNameHolderTags = [
  QueryTags.Version,
  QueryTags.Release,
  QueryTags.ReleasePackage,
  QueryTags.Incident,
]

export interface ProductTeamLinkMutationArgs {
  /** The product the link is on, which on a rolled-up row is a descendant of the page's product. */
  productId: string
  teamId: string
}

/**
 * Every team link list — a product's, each ancestor's rolled-up view, and the team's own — the product lists
 * and record, which carry each product's teams, and the product's Activity.
 */
export const teamLinkChangeTags = (productId: string) => [
  { type: QueryTags.ProductTeamLink, id: 'LIST' },
  { type: QueryTags.Product, id: 'LIST' },
  { type: QueryTags.Product, id: productId },
  { type: QueryTags.ActivityLog, id: productId },
]

export const productsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getProducts: builder.query<ProductDto[], GetProductsRequest | undefined>({
      queryFn: (request = {}) =>
        fromApi(() =>
          productsGetProducts({
            parentId: request.parentId,
            productTypeId: request.productTypeId,
            statusCategory: request.statusCategory,
            tagId: request.tagId,
          }),
        ),
      providesTags: () => [{ type: QueryTags.Product, id: 'LIST' }],
    }),
    getProduct: builder.query<ProductDto, string>({
      queryFn: (id) => fromApi(() => productsGetProduct(id)),
      // Tag by both the resolved GUID id and the original arg (key). The detail page fetches by key,
      // while every mutation invalidates by id — without the id tag those would never refetch, and
      // the page would sit on stale data until something forced a manual refetch.
      providesTags: (result, error, arg) => [
        ...(result ? [{ type: QueryTags.Product, id: result.id }] : []),
        { type: QueryTags.Product, id: arg },
      ],
    }),
    /**
     * The statuses a product can be moved to.
     *
     * Statuses are configurable, so a picker cannot hold a fixed list — and the
     * API refuses a status belonging to another workflow. Given a product's id,
     * only the moves its workflow allows from its current status; tagged with
     * that id, so changing the product's status refreshes them.
     */
    getProductStatusOptions: builder.query<StatusOptionDto[], string | void>({
      queryFn: (productId) =>
        fromApi(() =>
          productsGetStatusOptions({
            productId: productId || undefined,
          }),
        ),
      providesTags: (result, error, productId) => [
        { type: QueryTags.Product, id: 'STATUS_OPTIONS' },
        ...(productId ? [{ type: QueryTags.Product, id: productId }] : []),
      ],
    }),
    /**
     * A product's status history, newest first.
     *
     * Takes the product's id rather than its key, even though the endpoint accepts either. The
     * response is a list with no id of its own, so the tag can only be the argument — and a status
     * mutation knows the id alone, so a page that fetched by key would hold a tag no mutation could
     * name and keep showing the history from before the change.
     */
    getProductStatusHistory: builder.query<StatusTransitionDto[], string>({
      queryFn: (productId) =>
        fromApi(() => productsGetStatusHistory(productId)),
      providesTags: (result, error, arg) => [
        { type: QueryTags.StatusHistory, id: arg },
      ],
    }),
    /**
     * The workflow the product moves through, to draw its history on. Tagged with the history too: a
     * reassignment records a transition, which is what moves the product onto another workflow.
     */
    getProductStatusWorkflow: builder.query<StatusWorkflowDetailsDto, string>({
      queryFn: (productId) =>
        fromApi(() => productsGetStatusWorkflow(productId)),
      providesTags: (result, error, arg) => [
        ...(result ? [{ type: QueryTags.StatusWorkflow, id: result.id }] : []),
        { type: QueryTags.StatusHistory, id: arg },
      ],
    }),
    createProduct: builder.mutation<ObjectIdAndKey, CreateProductRequest>({
      queryFn: (request) => fromApi(() => productsCreate(request)),
      // The list only has the rows if the run finished within the wait; one still running refreshes it
      // from its import page when it lands.
      invalidatesTags: unlessRefused([
        { type: QueryTags.Product, id: 'LIST' },
        QueryTags.ImportProcess,
      ]),
    }),
    updateProduct: builder.mutation<
      void,
      { id: string; request: UpdateProductRequest }
    >({
      queryFn: ({ id, request }) => fromApi(() => productsUpdate(id, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        ...productIdentityTags(arg.id),
        ...productNameHolderTags,
        { type: QueryTags.ActivityLog, id: arg.id },
      ]),
    }),
    reparentProduct: builder.mutation<
      void,
      { id: string; request: ReparentProductRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => productsReparent(id, request)),
      // The whole list: moving a node changes the parent shown on it, and can change what a
      // parent-filtered list contains on either side of the move. Every Activity, too: the move is listed
      // on the product and on both parents, and the old parent is not in the request.
      invalidatesTags: unlessRefused((result, arg) => [
        ...productIdentityTags(arg.id),
        QueryTags.ActivityLog,
      ]),
    }),
    linkProductExternally: builder.mutation<
      void,
      { id: string; request: LinkProductExternallyRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => productsLinkExternally(id, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.Product, id: 'LIST' },
        { type: QueryTags.Product, id: arg.id },
        { type: QueryTags.ActivityLog, id: arg.id },
      ]),
    }),
    retypeProduct: builder.mutation<
      void,
      { id: string; request: RetypeProductRequest }
    >({
      queryFn: ({ id, request }) => fromApi(() => productsRetype(id, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.Product, id: 'LIST' },
        { type: QueryTags.Product, id: arg.id },
        { type: QueryTags.ActivityLog, id: arg.id },
      ]),
    }),
    changeProductStatus: builder.mutation<
      void,
      { id: string; request: ChangeProductStatusRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => productsChangeStatus(id, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.Product, id: 'LIST' },
        { type: QueryTags.Product, id: arg.id },
        { type: QueryTags.ActivityLog, id: arg.id },
        // The change this mutation just made is the newest entry in the history.
        { type: QueryTags.StatusHistory, id: arg.id },
      ]),
    }),
    tagProduct: builder.mutation<void, { id: string; tagId: string }>({
      queryFn: ({ id, tagId }) => fromApi(() => productsTag(id, tagId)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.Product, id: 'LIST' },
        { type: QueryTags.Product, id: arg.id },
        { type: QueryTags.ActivityLog, id: arg.id },
        // Product counts on every tag list.
        { type: QueryTags.ProductTag, id: 'LIST' },
        { type: QueryTags.ProductTagCategory, id: 'LIST' },
      ]),
    }),
    /**
     * Tags a product by a typed name: the tag in a category with that name when
     * exactly one has it, otherwise the free tag, created when none has it yet.
     * Returns the id of the tag applied.
     */
    tagProductByName: builder.mutation<string, { id: string; name: string }>({
      queryFn: ({ id, name }) => fromApi(() => productsTagByName(id, { name })),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.Product, id: 'LIST' },
        { type: QueryTags.Product, id: arg.id },
        { type: QueryTags.ActivityLog, id: arg.id },
        // A new free tag appears in the free tag list; any tag's count changes.
        { type: QueryTags.ProductTag, id: 'LIST' },
        { type: QueryTags.ProductTagCategory, id: 'LIST' },
      ]),
    }),
    untagProduct: builder.mutation<void, { id: string; tagId: string }>({
      queryFn: ({ id, tagId }) => fromApi(() => productsUntag(id, tagId)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.Product, id: 'LIST' },
        { type: QueryTags.Product, id: arg.id },
        { type: QueryTags.ActivityLog, id: arg.id },
        // Counts change, and a free tag nothing carries any more is deleted.
        { type: QueryTags.ProductTag, id: 'LIST' },
        { type: QueryTags.ProductTagCategory, id: 'LIST' },
      ]),
    }),
    deleteProduct: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => productsDelete(id)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.Product, id: 'LIST' },
        // Deleting a product deletes the free tags only it carried, and changes
        // the product count on every tag it carried.
        { type: QueryTags.ProductTag, id: 'LIST' },
        { type: QueryTags.ProductTagCategory, id: 'LIST' },
        // And its team links, which the team's list and every ancestor's rolled-up list show.
        { type: QueryTags.ProductTeamLink, id: 'LIST' },
      ]),
    }),

    /**
     * What a product depends on and what depends on it, rolled up across its subtree.
     *
     * Every dependency list shares one tag: a link between two products also appears, rolled up, on every
     * ancestor of either, so a mutation cannot name the lists it changes.
     */
    getProductDependencies: builder.query<
      ProductDependenciesDto,
      { idOrKey: string; includeEnded?: boolean }
    >({
      queryFn: ({ idOrKey, includeEnded }) =>
        fromApi(() =>
          productsGetDependencies(idOrKey, {
            includeEnded: includeEnded,
          }),
        ),
      providesTags: () => [{ type: QueryTags.ProductDependency, id: 'LIST' }],
    }),
    addProductDependency: builder.mutation<
      string,
      { productId: string; request: AddProductDependencyRequest }
    >({
      queryFn: ({ productId, request }) =>
        fromApi(() => productsAddDependency(productId, request)),
      invalidatesTags: unlessRefused((result, arg) =>
        dependencyChangeTags(arg.productId, arg.request.dependsOnProductId),
      ),
    }),
    updateProductDependency: builder.mutation<
      void,
      ProductDependencyMutationArgs<UpdateProductDependencyRequest>
    >({
      queryFn: ({ productId, dependencyId, request }) =>
        fromApi(() =>
          productsUpdateDependency(productId, dependencyId, request),
        ),
      invalidatesTags: unlessRefused((result, arg) =>
        dependencyChangeTags(arg.productId, arg.dependsOnProductId),
      ),
    }),
    endProductDependency: builder.mutation<
      void,
      ProductDependencyMutationArgs<EndProductDependencyRequest>
    >({
      queryFn: ({ productId, dependencyId, request }) =>
        fromApi(() => productsEndDependency(productId, dependencyId, request)),
      invalidatesTags: unlessRefused((result, arg) =>
        dependencyChangeTags(arg.productId, arg.dependsOnProductId),
      ),
    }),
    changeProductDependencyTerms: builder.mutation<
      string,
      ProductDependencyMutationArgs<ChangeProductDependencyTermsRequest>
    >({
      queryFn: ({ productId, dependencyId, request }) =>
        fromApi(() =>
          productsChangeDependencyTerms(productId, dependencyId, request),
        ),
      invalidatesTags: unlessRefused((result, arg) =>
        dependencyChangeTags(arg.productId, arg.dependsOnProductId),
      ),
    }),
    removeProductDependency: builder.mutation<
      void,
      ProductDependencyMutationArgs<RemoveProductDependencyRequest>
    >({
      queryFn: ({ productId, dependencyId, request }) =>
        fromApi(() =>
          productsRemoveDependency(productId, dependencyId, request),
        ),
      invalidatesTags: unlessRefused((result, arg) =>
        dependencyChangeTags(arg.productId, arg.dependsOnProductId),
      ),
    }),

    /**
     * The teams on a product, rolled up from everything beneath it. Shares one tag with the team's own list,
     * since a link appears on the product, every ancestor of it, and the team.
     */
    getProductTeams: builder.query<ProductTeamLinkDto[], string>({
      queryFn: (idOrKey) => fromApi(() => productsGetTeams(idOrKey)),
      providesTags: () => [{ type: QueryTags.ProductTeamLink, id: 'LIST' }],
    }),
    /** The products a team or team of teams is linked to. */
    getTeamProducts: builder.query<ProductTeamLinkDto[], string>({
      queryFn: (teamId) => fromApi(() => productsGetTeamProducts(teamId)),
      providesTags: () => [{ type: QueryTags.ProductTeamLink, id: 'LIST' }],
    }),
    /** Sets a product's own teams as a whole, linking and unlinking in one change. */
    setProductTeams: builder.mutation<
      void,
      { productId: string; teamIds: string[] }
    >({
      queryFn: ({ productId, teamIds }) =>
        fromApi(() =>
          productsSetTeams(productId, {
            teamIds,
          }),
        ),
      invalidatesTags: unlessRefused((result, arg) =>
        teamLinkChangeTags(arg.productId),
      ),
    }),
    unlinkProductTeam: builder.mutation<void, ProductTeamLinkMutationArgs>({
      queryFn: ({ productId, teamId }) =>
        fromApi(() => productsUnlinkTeam(productId, teamId)),
      invalidatesTags: unlessRefused((result, arg) =>
        teamLinkChangeTags(arg.productId),
      ),
    }),

    /**
     * Sets the products a team is linked to as a whole. It can touch any product, so it refreshes every product,
     * team link list and Activity rather than naming each one.
     */
    setTeamProducts: builder.mutation<
      void,
      { teamId: string; productIds: string[] }
    >({
      queryFn: ({ teamId, productIds }) =>
        fromApi(() =>
          productsSetTeamProducts(teamId, {
            productIds,
          }),
        ),
      invalidatesTags: unlessRefused([
        QueryTags.ProductTeamLink,
        QueryTags.Product,
        QueryTags.ActivityLog,
      ]),
    }),

    getProductActivities: builder.query<
      PagedResponseOfActivityLogDto,
      { idOrKey: string | number; page?: number; pageSize?: number }
    >({
      queryFn: ({ idOrKey, page, pageSize }) =>
        fromApi(() =>
          productsGetActivities(String(idOrKey), {
            page: page,
            pageSize: pageSize,
          }),
        ),
      providesTags: (result, error, { idOrKey }) => [
        { type: QueryTags.ActivityLog, id: String(idOrKey) },
      ],
    }),
  }),
})

export const {
  useGetProductsQuery,
  useGetProductQuery,
  useGetProductStatusOptionsQuery,
  useGetProductStatusHistoryQuery,
  useGetProductStatusWorkflowQuery,
  useCreateProductMutation,
  useUpdateProductMutation,
  useReparentProductMutation,
  useLinkProductExternallyMutation,
  useRetypeProductMutation,
  useChangeProductStatusMutation,
  useTagProductMutation,
  useUntagProductMutation,
  useTagProductByNameMutation,
  useDeleteProductMutation,
  useGetProductDependenciesQuery,
  useAddProductDependencyMutation,
  useUpdateProductDependencyMutation,
  useEndProductDependencyMutation,
  useChangeProductDependencyTermsMutation,
  useRemoveProductDependencyMutation,
  useGetProductTeamsQuery,
  useGetTeamProductsQuery,
  useSetProductTeamsMutation,
  useUnlinkProductTeamMutation,
  useSetTeamProductsMutation,
  useGetProductActivitiesQuery,
  useLazyGetProductActivitiesQuery,
} = productsApi
