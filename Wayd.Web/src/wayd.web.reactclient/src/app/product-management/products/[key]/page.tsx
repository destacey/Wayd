'use client'

import { PageActions } from '@/src/components/common'
import { RecordLayout } from '@/src/components/common/record'
import { compareTags, TagList } from '@/src/components/common/tags'
import { StatusHistoryTag } from '@/src/components/common/status-workflows'
import type { RecordSection } from '@/src/components/common/record'
import useAuth from '@/src/components/contexts/auth'
import { authorizePage, requireFeatureFlag } from '@/src/components/hoc'
import { useDocumentTitle } from '@/src/hooks'
import {
  useGetProductActivitiesQuery,
  useGetProductDependenciesQuery,
  useGetProductTeamsQuery,
  useGetProductQuery,
  useGetProductsQuery,
  useLazyGetProductActivitiesQuery,
} from '@/src/store/features/product-management/products-api'
import {
  ACTIVITY_LOG_PAGE_SIZE,
  ActivityLogExportButton,
  ActivityLogTimeline,
  useActivityLog,
} from '@/src/components/common/activities'
import { useGetVersionsQuery } from '@/src/store/features/product-management/versions-api'
import { useGetReleasesQuery } from '@/src/store/features/product-management/releases-api'
import { toApiResponseError } from '@/src/utils'
import { Alert, Button, Flex, MenuProps, Result } from 'antd'
import type { ItemType } from 'antd/es/menu/interface'
import { notFound, useRouter, useSearchParams } from 'next/navigation'
import { use, useState } from 'react'
// Imported directly rather than through the barrel: the barrel also pulls in the
// create form, and with it the markdown editor's ESM-only dependencies, which this
// page never renders.
import AddProductDependencyForm from '../_components/add-product-dependency-form'
import ChangeProductStatusForm from '../_components/change-product-status-form'
import CreateProductForm from '../_components/create-product-form'
import DeleteProductForm from '../_components/delete-product-form'
import EditProductForm from '../_components/edit-product-form'
import LinkProductExternallyForm from '../_components/link-product-externally-form'
import ManageProductTeamsForm from '../_components/manage-product-teams-form'
import ManageProductTagsForm from '../_components/manage-product-tags-form'
import ProductTeams, { productTeamCount } from '../_components/product-teams'
import ReparentProductForm from '../_components/reparent-product-form'
import RetypeProductForm from '../_components/retype-product-form'
import PlanReleaseForm from '@/src/app/product-management/releases/_components/plan-release-form'
import PlanVersionForm from '@/src/app/product-management/versions/_components/plan-version-form'
import ProductsGrid from '../_components/products-grid'
import ProductDependencies from './_components/product-dependencies'
import ProductFacts from './_components/product-facts'
import ProductOverview from './_components/product-overview'
import ProductReleases from './_components/product-releases'
import ProductVersions from './_components/product-versions'
import ProductStatusHistory from './_components/product-status-history'
import ProductDetailsLoading from './loading'

enum ProductSections {
  Overview = 'overview',
  // "products", not "components": a child is a Product like any other, and its
  // type decides what kind — an Application can sit under an Application. Naming
  // the section after one type would mislabel the rest.
  Products = 'products',
  Dependencies = 'dependencies',
  Teams = 'teams',
  Releases = 'releases',
  Versions = 'versions',
  StatusHistory = 'status-history',
  Activities = 'activities',
}

const ProductDetailsPage = (props: { params: Promise<{ key: string }> }) => {
  const { key } = use(props.params)

  const [isEditOpen, setIsEditOpen] = useState<boolean>(false)
  const [isDeleteOpen, setIsDeleteOpen] = useState<boolean>(false)
  const [isCreateChildOpen, setIsCreateChildOpen] = useState<boolean>(false)
  const [isChangeStatusOpen, setIsChangeStatusOpen] = useState<boolean>(false)
  const [isRetypeOpen, setIsRetypeOpen] = useState<boolean>(false)
  const [isReparentOpen, setIsReparentOpen] = useState<boolean>(false)
  const [isManageTagsOpen, setIsManageTagsOpen] = useState<boolean>(false)
  const [isLinkExternallyOpen, setIsLinkExternallyOpen] =
    useState<boolean>(false)
  const [isPlanVersionOpen, setIsPlanVersionOpen] = useState<boolean>(false)
  const [isPlanReleaseOpen, setIsPlanReleaseOpen] = useState<boolean>(false)
  const [isAddDependencyOpen, setIsAddDependencyOpen] = useState<boolean>(false)
  const [includeEndedDependencies, setIncludeEndedDependencies] =
    useState<boolean>(false)
  const [isManageTeamsOpen, setIsManageTeamsOpen] = useState<boolean>(false)
  const router = useRouter()

  // The active section lives in the URL (?section=), owned by RecordLayout. Read
  // here because sectionActions renders for whichever section is open, so an
  // unconditional action would appear on every one of them.
  const searchParams = useSearchParams()
  const activeSection = searchParams.get('section') ?? ProductSections.Overview

  const { hasPermissionClaim } = useAuth()
  const canUpdateProduct = hasPermissionClaim('Permissions.Products.Update')
  const canDeleteProduct = hasPermissionClaim('Permissions.Products.Delete')
  // The team picker lists teams through the Teams endpoints, which need their own permission.
  const canManageTeams =
    canUpdateProduct && hasPermissionClaim('Permissions.Teams.View')
  const canCreateProduct = hasPermissionClaim('Permissions.Products.Create')
  const canCreateVersion = hasPermissionClaim('Permissions.Delivery.Create')
  // Releases carry their own claim rather than riding Delivery's: the audience differs, so someone
  // who can see the engineering records need not be able to see the announcements.
  const canViewReleases = hasPermissionClaim('Permissions.Releases.View')
  const canCreateRelease = hasPermissionClaim('Permissions.Releases.Create')

  const {
    data: product,
    error,
    isLoading,
    isFetching,
    refetch,
  } = useGetProductQuery(key)

  useDocumentTitle(product ? `${product.name} - Product` : 'Product')

  const activitiesQuery = useGetProductActivitiesQuery(
    { idOrKey: product?.id ?? '', page: 1, pageSize: ACTIVITY_LOG_PAGE_SIZE },
    { skip: !product?.id || activeSection !== ProductSections.Activities },
  )
  const [fetchActivityLogPage] = useLazyGetProductActivitiesQuery()

  const activityLog = useActivityLog({
    idOrKey: product?.id,
    query: activitiesQuery,
    fetchPage: fetchActivityLogPage,
    exportFilename: `product-${product?.key ?? key}-activity`,
  })

  // The children of this node, for the Components section. Filtered server-side
  // so the page does not pull the whole catalogue to find them. Its own refetch
  // is kept: the section's Refresh must reload the children, not this record.
  const {
    data: components,
    isLoading: componentsLoading,
    refetch: refetchComponents,
  } = useGetProductsQuery({ parentId: product?.id }, { skip: !product?.id })

  // Loaded here rather than inside the section, so the overview tile and the section it links to
  // cannot disagree about the count. Skipped for a node whose type cannot carry versions: the
  // section is hidden for those, and the request would only ever return nothing.
  const {
    data: versions,
    isLoading: versionsLoading,
    isError: versionsFailed,
    isFetching: versionsFetching,
    refetch: refetchVersions,
  } = useGetVersionsQuery(
    { productId: product?.id },
    { skip: !product?.id || !product?.isReleasable },
  )

  // Not gated on isReleasable, unlike versions. That gate asks whether an artifact can be cut against
  // a node, which is a version's question — a release is announced under any node, and typically
  // under a product line, which is usually not releasable.
  //
  // Skipped without the claim: the section is not offered, so the request would only ever 403.
  const {
    data: releases,
    isLoading: releasesLoading,
    isError: releasesFailed,
    isFetching: releasesFetching,
    refetch: refetchReleases,
  } = useGetReleasesQuery(
    { productId: product?.id },
    { skip: !product?.id || !canViewReleases },
  )

  // Loaded here rather than inside the section, so the tab's count is there before the section is opened.
  const {
    data: dependencies,
    isLoading: dependenciesLoading,
    refetch: refetchDependencies,
  } = useGetProductDependenciesQuery(
    { idOrKey: product?.id ?? '', includeEnded: includeEndedDependencies },
    { skip: !product?.id },
  )

  // Loaded here for the same reason: the tab's count, which includes the teams on products beneath.
  const { data: teamLinks, isLoading: teamLinksLoading } =
    useGetProductTeamsQuery(product?.id ?? '', { skip: !product?.id })

  if (toApiResponseError(error)?.status === 404) {
    notFound()
  }

  // Checked before the error: a Retry keeps the error until it settles, and
  // the skeleton is what shows it is under way.
  if (isLoading) {
    return <ProductDetailsLoading />
  }

  // Any other failure — a 500, an expired session, a dropped connection —
  // leaves no product to show. A failed refetch counts too: Manage Teams and
  // Manage Tags save from the product they open on, so dialogs opened on the
  // copy from before the failure would undo whatever the refetch was for.
  if (error) {
    if (isFetching) return <ProductDetailsLoading />
    return (
      <Result
        status="error"
        title="Failed to load the product"
        subTitle="Something went wrong fetching this product."
        extra={
          <Button type="primary" onClick={() => refetch()}>
            Retry
          </Button>
        }
      />
    )
  }

  if (!product) {
    return <ProductDetailsLoading />
  }

  // Grouped by what a change means: the record itself, then the three guarded
  // changes, then its labels. Dividers are pushed between non-empty groups only,
  // so a permission that hides a whole group cannot leave one stranded at an edge.
  const actionsMenuItems: MenuProps['items'] = (() => {
    const groups: ItemType[][] = []

    if (canUpdateProduct) {
      groups.push([
        { key: 'edit', label: 'Edit', onClick: () => setIsEditOpen(true) },
      ])
    }

    if (canDeleteProduct) {
      const record = groups[0] ?? []
      record.push({
        key: 'delete',
        label: 'Delete',
        danger: true,
        onClick: () => setIsDeleteOpen(true),
      })
      if (groups.length === 0) groups.push(record)
    }

    if (canUpdateProduct) {
      // Each is its own action rather than a field on Edit: every one carries a
      // rule the API enforces, and a blanket save would hide which one refused.
      groups.push([
        {
          key: 'change-status',
          label: 'Change Status',
          onClick: () => setIsChangeStatusOpen(true),
        },
        {
          key: 'retype',
          label: 'Change Type',
          onClick: () => setIsRetypeOpen(true),
        },
        {
          key: 'reparent',
          label: 'Move',
          onClick: () => setIsReparentOpen(true),
        },
      ])

      // Grouped together: both attach context to a product rather than changing
      // what it is.
      groups.push([
        {
          key: 'manage-tags',
          label: 'Manage Tags',
          onClick: () => setIsManageTagsOpen(true),
        },
        {
          key: 'link-externally',
          label: 'Link Externally',
          onClick: () => setIsLinkExternallyOpen(true),
        },
      ])
    }

    return groups
      .filter((group) => group.length > 0)
      .flatMap((group, index) =>
        index === 0
          ? group
          : [{ type: 'divider' as const, key: `divider-${index}` }, ...group],
      )
  })()

  const sections: RecordSection[] = [
    { id: ProductSections.Overview, label: 'Overview' },
    {
      id: ProductSections.Products,
      label: 'Products',
      // The count belongs on the tab: whether a product has parts is the first
      // thing a reader wants, and opening an empty section to find out is worse.
      count: components?.length || undefined,
    },
    {
      id: ProductSections.Dependencies,
      label: 'Dependencies',
      // Both directions: a product others rely on is as much a dependency story as one that relies on others.
      count:
        (dependencies?.dependsOn.length ?? 0) +
          (dependencies?.usedBy.length ?? 0) || undefined,
    },
    {
      id: ProductSections.Teams,
      label: 'Teams',
      count: product
        ? productTeamCount(product.teams, teamLinks) || undefined
        : undefined,
    },
    // Announcements before artifacts, as in the nav: what customers were told about this product is
    // the product-side question, and versions are the engineering record beneath it.
    ...(canViewReleases
      ? [
          {
            id: ProductSections.Releases,
            label: 'Releases',
            count: releases?.length || undefined,
          },
        ]
      : []),
    // Only where the type allows a version. On a node that cannot carry one the section could only
    // ever be empty, which reads as "none yet" rather than "not possible here".
    ...(product.isReleasable
      ? [{ id: ProductSections.Versions, label: 'Versions' }]
      : []),
    { id: ProductSections.StatusHistory, label: 'Status History' },
    { id: ProductSections.Activities, label: 'Activity' },
  ]

  const renderSection = (section: string) => {
    if (section === ProductSections.StatusHistory) {
      return <ProductStatusHistory productId={product.id} />
    }

    if (section === ProductSections.Activities) {
      return (
        <ActivityLogTimeline
          {...activityLog.timelineProps}
          raisedOnHref={(record) =>
            `/product-management/products/${record.key}`
          }
        />
      )
    }

    if (section === ProductSections.Dependencies) {
      return (
        <ProductDependencies
          productId={product.id}
          dependencies={dependencies}
          isLoading={dependenciesLoading}
          refetch={refetchDependencies}
          includeEnded={includeEndedDependencies}
          onIncludeEndedChange={setIncludeEndedDependencies}
        />
      )
    }

    if (section === ProductSections.Teams) {
      return (
        <ProductTeams
          productId={product.id}
          teams={product.teams}
          links={teamLinks}
          isLoading={teamLinksLoading}
        />
      )
    }

    // A failed list says so: the section's empty state would claim there are none.
    const loadFailed = (title: string, retry: () => void) => (
      <Alert
        type="error"
        showIcon
        title={title}
        action={
          <Button size="small" onClick={() => retry()}>
            Retry
          </Button>
        }
      />
    )

    if (section === ProductSections.Releases) {
      if (releasesFailed && !releasesFetching) {
        return loadFailed('The releases could not be loaded.', refetchReleases)
      }
      return (
        <ProductReleases
          releases={releases ?? []}
          isLoading={releasesLoading}
          refetch={refetchReleases}
        />
      )
    }

    if (section === ProductSections.Versions) {
      if (versionsFailed && !versionsFetching) {
        return loadFailed('The versions could not be loaded.', refetchVersions)
      }
      return (
        <ProductVersions
          versions={versions ?? []}
          isLoading={versionsLoading}
          refetch={refetchVersions}
        />
      )
    }

    if (section === ProductSections.Products) {
      return (
        <ProductsGrid
          products={components ?? []}
          isLoading={componentsLoading}
          refetch={refetchComponents}
          // Flat: every row here already shares this product as its parent, so
          // the tree would add a level that says nothing.
          asTree={false}
          persistStateKey="product-management-product-children"
        />
      )
    }

    return (
      <ProductOverview
        product={product}
        childProducts={components ?? []}
        childProductsLoading={componentsLoading}
        onNavigateToSection={(sectionId) =>
          router.replace(`?section=${sectionId}`, { scroll: false })
        }
        productsSectionId={ProductSections.Products}
        versions={versions}
        versionsLoading={versionsLoading}
        versionsSectionId={ProductSections.Versions}
        dependencies={dependencies}
        dependenciesLoading={dependenciesLoading}
        dependenciesSectionId={ProductSections.Dependencies}
      />
    )
  }

  return (
    <>
      <RecordLayout
        sections={sections}
        defaultSection={ProductSections.Overview}
        record={{
          name: product.name,
          subtitle: 'Product Details',
          // Outermost first: the list always, then the parent when there is one,
          // so a nested product shows where it sits without losing the way back.
          parent: [
            { label: 'Products', href: '/product-management/products' },
            ...(product.parent
              ? [
                  {
                    label: product.parent.name,
                    href: `/product-management/products/${product.parent.key}`,
                  },
                ]
              : []),
          ],
          recordKey: String(product.key),
          // Shown where they are read, not only behind a menu. The manage button
          // is omitted without permission, so the chips stay visible to everyone.
          tags: (
            // Status leads: it is the qualifier a reader wants first, and the tags beside it
            // already collapse past three rather than competing for the row.
            <Flex gap="small" align="center" wrap>
              <StatusHistoryTag
                status={product.status}
                onOpenHistory={() =>
                  router.replace(`?section=${ProductSections.StatusHistory}`, {
                    scroll: false,
                  })
                }
              />
              <TagList
                // The category rides on the chip as its qualifier: a bare "gold" does
                // not say whether it is a tier, a platform or a compliance scope.
                tags={[...(product.tags ?? [])]
                  // By category, then by tag, with free tags after the categories — the same
                  // order the details panel uses. Tag assignments come back
                  // unordered.
                  .sort((a, b) =>
                    compareTags(
                      { name: a.tagName, categoryName: a.categoryName },
                      { name: b.tagName, categoryName: b.categoryName },
                    ),
                  )
                  .map((tag) => ({
                    id: tag.tagId,
                    label: tag.tagName,
                    qualifier: tag.categoryName,
                  }))}
                // The header shares its row with the name, key and actions, so a
                // heavily tagged product collapses rather than crowding them out.
                maxVisible={3}
                onManage={
                  canUpdateProduct ? () => setIsManageTagsOpen(true) : undefined
                }
              />
            </Flex>
          ),
          actions:
            actionsMenuItems.length > 0 ? (
              <PageActions actionItems={actionsMenuItems} />
            ) : undefined,
        }}
        sectionActions={
          canCreateProduct && activeSection === ProductSections.Products ? (
            <Button onClick={() => setIsCreateChildOpen(true)}>
              Add Product
            </Button>
          ) : canUpdateProduct &&
            activeSection === ProductSections.Dependencies ? (
            <Button onClick={() => setIsAddDependencyOpen(true)}>
              Add Dependency
            </Button>
          ) : canManageTeams && activeSection === ProductSections.Teams ? (
            <Button onClick={() => setIsManageTeamsOpen(true)}>
              Manage Teams
            </Button>
          ) : canCreateVersion && activeSection === ProductSections.Versions ? (
            <Button onClick={() => setIsPlanVersionOpen(true)}>
              Add Version
            </Button>
          ) : canCreateRelease && activeSection === ProductSections.Releases ? (
            <Button onClick={() => setIsPlanReleaseOpen(true)}>
              Add Release
            </Button>
          ) : activeSection === ProductSections.Activities ? (
            <ActivityLogExportButton activityLog={activityLog} />
          ) : undefined
        }
        facts={<ProductFacts product={product} />}
      >
        {(section) => renderSection(section)}
      </RecordLayout>

      {isEditOpen && (
        <EditProductForm
          product={product}
          onFormComplete={() => {
            setIsEditOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsEditOpen(false)}
        />
      )}

      {isCreateChildOpen && (
        <CreateProductForm
          // Preselected, so adding a part from within a product does not ask the
          // reader to find the product they are already looking at.
          defaultParentId={product.id}
          onFormComplete={() => {
            setIsCreateChildOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsCreateChildOpen(false)}
        />
      )}

      {isChangeStatusOpen && (
        <ChangeProductStatusForm
          product={product}
          onFormComplete={() => {
            setIsChangeStatusOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsChangeStatusOpen(false)}
        />
      )}

      {isRetypeOpen && (
        <RetypeProductForm
          product={product}
          onFormComplete={() => {
            setIsRetypeOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsRetypeOpen(false)}
        />
      )}

      {isReparentOpen && (
        <ReparentProductForm
          product={product}
          onFormComplete={() => {
            setIsReparentOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsReparentOpen(false)}
        />
      )}

      {isManageTagsOpen && (
        <ManageProductTagsForm
          product={product}
          onFormComplete={() => {
            setIsManageTagsOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsManageTagsOpen(false)}
        />
      )}

      {isLinkExternallyOpen && (
        <LinkProductExternallyForm
          product={product}
          onFormComplete={() => {
            setIsLinkExternallyOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsLinkExternallyOpen(false)}
        />
      )}

      {isAddDependencyOpen && (
        <AddProductDependencyForm
          product={product}
          onFormComplete={() => setIsAddDependencyOpen(false)}
          onFormCancel={() => setIsAddDependencyOpen(false)}
        />
      )}

      {isManageTeamsOpen && (
        <ManageProductTeamsForm
          product={product}
          onFormComplete={() => setIsManageTeamsOpen(false)}
          onFormCancel={() => setIsManageTeamsOpen(false)}
        />
      )}

      {isPlanVersionOpen && (
        <PlanVersionForm
          defaultProductId={product.id}
          onFormComplete={() => setIsPlanVersionOpen(false)}
          onFormCancel={() => setIsPlanVersionOpen(false)}
        />
      )}

      {isPlanReleaseOpen && (
        <PlanReleaseForm
          defaultProductId={product.id}
          onFormComplete={() => {
            setIsPlanReleaseOpen(false)
            // The count sits on the section tab, so it would otherwise disagree with the list until
            // the next navigation.
            refetchReleases()
          }}
          onFormCancel={() => setIsPlanReleaseOpen(false)}
        />
      )}

      {isDeleteOpen && (
        <DeleteProductForm
          product={product}
          onFormComplete={() => {
            setIsDeleteOpen(false)
            // The record no longer exists, so returning to the list is the only valid destination.
            router.push('/product-management/products')
          }}
          onFormCancel={() => setIsDeleteOpen(false)}
        />
      )}
    </>
  )
}

const ProductDetailsPageWithAuthorization = requireFeatureFlag(
  authorizePage(ProductDetailsPage, 'Permission', 'Permissions.Products.View'),
  'product-management',
)

export default ProductDetailsPageWithAuthorization
