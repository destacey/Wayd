import { productTypesGetProductTypes } from '@/src/services/api/product-types'
import { apiSlice } from '../apiSlice'
import { ProductTypeDto } from '@/src/services/api/wayd.schemas'
import { QueryTags } from '../query-tags'
import { fromApi } from '../from-api'

export const productTypesApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    /**
     * The product type catalog.
     *
     * @param isActive narrows to active or inactive types; undefined returns both. A picker passes
     * true, since an inactive type cannot be assigned to a new product.
     */
    getProductTypes: builder.query<ProductTypeDto[], boolean | undefined>({
      queryFn: (isActive = undefined) =>
        fromApi(() => productTypesGetProductTypes({ isActive: isActive })),
      providesTags: () => [{ type: QueryTags.ProductType, id: 'LIST' }],
    }),
  }),
})

export const { useGetProductTypesQuery } = productTypesApi
