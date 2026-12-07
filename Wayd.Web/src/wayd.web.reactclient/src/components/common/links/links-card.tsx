'use client'

import { Button, Card, Flex, Spin } from 'antd'
import { EditOutlined, EditTwoTone, PlusOutlined } from '@ant-design/icons'
import { useState } from 'react'
import LinkForm from './link-form'
import LinkItem from './link-item'
import WaydEmpty from '../wayd-empty'
import LoadFailedAlert, {
  loadFailed,
  type RetryableQuery,
} from '../load-failed-alert'
import {
  LinkOwner,
  LinkOwnerType,
  useGetLinksQuery,
} from '@/src/store/features/common/links-api'
import { LinkDto } from '@/src/services/api/wayd.schemas'
import { caseInsensitiveCompare } from '../wayd-grid'

export interface LinksCardProps {
  /** The kind of record the links are on, from `LinkOwnerTypes`. */
  ownerType: LinkOwnerType
  /** The record's id. */
  ownerId: string
  width?: number | string
}

const EditModeButton = ({
  editModeEnabled,
  setEditModeEnabled,
}: {
  editModeEnabled: boolean
  setEditModeEnabled: (enabled: boolean) => void
}) => (
  <Button
    type="text"
    title={`Click to turn ${editModeEnabled ? 'off' : 'on'} Edit mode`}
    aria-label={`Turn ${editModeEnabled ? 'off' : 'on'} edit mode`}
    icon={editModeEnabled ? <EditTwoTone /> : <EditOutlined />}
    onClick={() => setEditModeEnabled(!editModeEnabled)}
  />
)

interface LinksContentProps {
  owner: LinkOwner
  isLoading: boolean
  links: LinkDto[]
  editModeEnabled: boolean
  /** The links' query when it failed with nothing to show, for its Retry. */
  failedQuery?: RetryableQuery
}

const LinksContent = ({
  owner,
  isLoading,
  links,
  editModeEnabled,
  failedQuery,
}: LinksContentProps) => {
  if (failedQuery) {
    return <LoadFailedAlert query={failedQuery} title="Failed to load links" />
  }

  if (isLoading) {
    return <Spin size="small" />
  }

  if (links.length === 0) {
    return <WaydEmpty message="No links found" />
  }

  const sortedLinks = [...links].sort((a, b) =>
    caseInsensitiveCompare(a.name, b.name),
  )

  return (
    <Flex vertical gap="small" style={{ width: '100%' }} role="list">
      {sortedLinks.map((item) => (
        <LinkItem
          key={item.id}
          owner={owner}
          link={item}
          editModeEnabled={editModeEnabled}
        />
      ))}
    </Flex>
  )
}

/**
 * A record's links. Whether the viewer may add, change and remove them is the
 * server's answer for this record (`canManage`), the same rule that lets them
 * edit the record itself.
 */
const LinksCard = ({ ownerType, ownerId, width = 300 }: LinksCardProps) => {
  const [openCreateLinkForm, setOpenCreateLinkForm] = useState<boolean>(false)
  const [editModeEnabled, setEditModeEnabled] = useState<boolean>(false)

  const owner: LinkOwner = { ownerType, ownerId }

  // currentData, not data: while a drawer moves to another record, data still holds the previous record's links and
  // its canManage.
  const linksQuery = useGetLinksQuery(owner, { skip: !ownerId })
  const { currentData, isFetching } = linksQuery

  const links = currentData?.links ?? []
  const canManage = currentData?.canManage ?? false
  const isLoading = isFetching && !currentData

  // Edit mode ends when there is nothing left to edit, so a link added afterwards is not shown already in it.
  if (editModeEnabled && !isLoading && (!canManage || links.length === 0)) {
    setEditModeEnabled(false)
  }

  const editing = editModeEnabled && canManage && links.length > 0

  return (
    <>
      <Card
        size="small"
        title="Links"
        style={{ width }}
        extra={
          canManage && (
            <>
              <Button
                type="text"
                aria-label="Add new link"
                icon={<PlusOutlined />}
                onClick={() => setOpenCreateLinkForm(true)}
              />
              {links.length > 0 && (
                <EditModeButton
                  editModeEnabled={editing}
                  setEditModeEnabled={setEditModeEnabled}
                />
              )}
            </>
          )
        }
      >
        <LinksContent
          owner={owner}
          isLoading={isLoading}
          links={links}
          editModeEnabled={editing}
          failedQuery={
            !currentData && loadFailed(linksQuery) ? linksQuery : undefined
          }
        />
      </Card>
      {openCreateLinkForm && (
        <LinkForm
          owner={owner}
          onFormComplete={() => setOpenCreateLinkForm(false)}
          onFormCancel={() => setOpenCreateLinkForm(false)}
        />
      )}
    </>
  )
}

export default LinksCard
