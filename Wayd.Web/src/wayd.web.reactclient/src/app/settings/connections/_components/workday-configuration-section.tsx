'use client'

import { connectionsGetWorkdayOrgsByType } from '@/src/services/api/connections'
import { apiErrorMessage } from '@/src/utils'
import {
  DiscoveredOrg,
  EmployeeMatchProperty,
  WorkdayConnectionDetailsDto,
  WorkdayWorkerKey,
} from '@/src/services/api/wayd.schemas'
import { CloseOutlined, PlusOutlined } from '@ant-design/icons'
import {
  AutoComplete,
  Button,
  Form,
  Input,
  Radio,
  Select,
  Spin,
  Switch,
  Typography,
} from 'antd'
import { useCallback, useState } from 'react'
import { ConfigSectionProps } from './azdo-configuration-section'
import { SecretFormItem } from './secret-form-item'

const { Item } = Form
const { Text } = Typography

/**
 * The headline and muted secondary text for an org row in the exclusion picker. The headline is
 * the first of Name, Reference_ID and WID; the secondary line lists the others that are present
 * and distinct, since some tenants set Reference_ID to the same string as Name.
 */
const buildOrgLabelParts = (o: {
  reference: string
  displayName?: string | null
  referenceId?: string | null
}): { primary: string; secondary: string } => {
  const primary = o.displayName ?? o.referenceId ?? o.reference
  const candidates = [o.displayName, o.referenceId, o.reference]
  const seen = new Set<string>([primary])
  const secondaryParts: string[] = []
  for (const c of candidates) {
    if (!c || seen.has(c)) continue
    seen.add(c)
    secondaryParts.push(c)
  }
  return { primary, secondary: secondaryParts.join(' • ') }
}

export const WorkdayConfigurationSection: React.FC<ConfigSectionProps> = ({
  connection,
  mode,
}) => {
  // Present only on edit, after a successful init probe. Without it the AutoComplete offers no
  // suggestions and the admin can still type any value.
  const workday = connection as WorkdayConnectionDetailsDto | undefined
  const discoveredOrgTypes = workday?.configuration?.discoveredOrgTypes ?? []

  // The value is the Organization_Type_ID the API expects; the label adds the type's display name
  // and org count so an admin can pick a type that actually has data in their tenant.
  const orgTypeOptions = discoveredOrgTypes.map((t) => ({
    value: t.typeId,
    label: `${t.typeId}${t.displayName ? ` — ${t.displayName}` : ''} (${t.count} org${t.count === 1 ? '' : 's'})`,
  }))

  return (
    <>
      <Item
        label="WSDL URL"
        name="wsdlUrl"
        rules={[{ required: true }]}
        extra="Paste the WSDL URL from Workday's 'View API Clients' screen — e.g. https://wd3-impl-services1.workday.com/ccx/service/acme_corp1/Staffing/v46.1?wsdl"
      >
        <Input
          maxLength={1024}
          placeholder="https://{host}/ccx/service/{tenant}/Staffing/v46.1"
        />
      </Item>

      <Item
        label="ISU Username"
        name="isuUsername"
        rules={[{ required: true }]}
        extra="Conventionally formatted as `{user}@{tenant}`."
      >
        <Input maxLength={256} placeholder="wayd_isu@acme_corp1" />
      </Item>

      <SecretFormItem
        label="ISU Password"
        name="isuPassword"
        maxLength={512}
        mode={mode}
        requiredAgainWhen="the WSDL URL's host or tenant, or the ISU username"
      />

      <Item
        label="Worker Key"
        name="workerKey"
        initialValue={WorkdayWorkerKey.EmployeeId}
        extra="Which Workday identifier maps onto Employee.EmployeeNumber. The Workday Worker ID (WID) is immutable but opaque; the Employee ID is human-readable."
      >
        <Radio.Group>
          <Radio.Button value={WorkdayWorkerKey.EmployeeId}>
            Employee ID
          </Radio.Button>
          <Radio.Button value={WorkdayWorkerKey.Wid}>
            Workday Worker ID
          </Radio.Button>
        </Radio.Group>
      </Item>

      <Item
        label="Match Employees By"
        name="matchBy"
        initialValue={EmployeeMatchProperty.Email}
        extra="Which uniquely-indexed Employee field the sync upsert matches on. Email is the cross-source-stable choice — keep it unless both connectors emit the same stable employee number."
      >
        <Radio.Group>
          <Radio.Button value={EmployeeMatchProperty.Email}>
            Email
          </Radio.Button>
          <Radio.Button value={EmployeeMatchProperty.EmployeeNumber}>
            Employee Number
          </Radio.Button>
        </Radio.Group>
      </Item>

      <Item
        label="Include Inactive Workers"
        name="includeInactive"
        valuePropName="checked"
        initialValue={false}
        extra="When enabled, terminated/inactive workers are also returned by the sync."
      >
        <Switch />
      </Item>

      <Item
        label="Use User_ID as Email Fallback"
        name="useUserIdAsEmailFallback"
        valuePropName="checked"
        initialValue={false}
        extra="When enabled, sync uses Workday's User_ID (the account login) as the work email if Contact_Data is missing — but only when it parses as a valid email. Use for tenants whose ISU is not granted 'Worker Data: Personal Contact Information'."
      >
        <Switch />
      </Item>

      <Item
        label="Use Preferred Name"
        name="usePreferredName"
        valuePropName="checked"
        initialValue={false}
        extra="When enabled, sync reads each worker's Preferred Name (first/middle/last) in preference to Legal Name, falling back to legal per-component when a preferred component is missing."
      >
        <Switch />
      </Item>

      <Item
        label="Normalize Name Casing"
        name="normalizeNameCasing"
        valuePropName="checked"
        initialValue={true}
        extra="When enabled, names from Workday that come back in all-caps (a common HRIS convention) are title-cased before storage. Mixed-case names are preserved untouched. Handles prefixes like O', Mc, Mac, and hyphenated names correctly."
      >
        <Switch />
      </Item>

      <Item
        label="Department Source"
        name="departmentOrganizationTypeId"
        initialValue="SUPERVISORY"
        extra={
          orgTypeOptions.length > 0
            ? 'Workday Organization_Type_ID that drives Employee.Department. Pick from the discovered catalog or type a custom type ID. Leave blank to skip Department sync.'
            : "Workday Organization_Type_ID that drives Employee.Department. Default 'SUPERVISORY' (Workday's reporting hierarchy — present in every tenant). After the first init probe runs, this field will suggest the types discovered in your tenant. Leave blank to skip Department sync."
        }
      >
        <AutoComplete
          options={orgTypeOptions}
          placeholder="SUPERVISORY"
          allowClear
          // Match on the type ID (the value), not the label with its count.
          showSearch={{
            filterOption: (input, option) =>
              (option?.value as string)
                ?.toLowerCase()
                .includes(input.toLowerCase()) ?? false,
          }}
          maxLength={128}
        />
      </Item>

      <ExclusionsSection
        connectionId={workday?.id}
        orgTypeOptions={orgTypeOptions}
      />
    </>
  )
}

/**
 * Repeatable list of "exclude workers in org X" rules, each a (type, org) pair. The type picker
 * offers the same discovered catalog as the Department Source; the org picker loads a type's orgs
 * only when opened, since a tenant can have thousands of supervisory orgs.
 *
 * On create there is no connection id to load orgs through, so the org picker stays disabled and
 * says to save the connection first.
 */
const ExclusionsSection = ({
  connectionId,
  orgTypeOptions,
}: {
  connectionId: string | undefined
  orgTypeOptions: { value: string; label: string }[]
}) => {
  return (
    <Form.List name="orgExclusions">
      {(fields, { add, remove }) => (
        <div style={{ marginTop: 24 }}>
          <Text strong>Exclude Workers In</Text>
          <div
            style={{
              fontSize: 13,
              color: 'var(--ant-color-text-secondary)',
              marginBottom: 8,
            }}
          >
            Workers belonging to any org listed here are dropped from the sync.
            Useful for excluding contractors, holding companies, or
            sandbox/training orgs. Each rule names an Organization Type and a
            specific org of that type.
            {!connectionId && (
              <>
                {' '}
                <strong>
                  Save the connection first to enable the org picker.
                </strong>
              </>
            )}
          </div>

          {fields.map((field) => (
            <ExclusionRow
              key={field.key}
              fieldName={field.name}
              connectionId={connectionId}
              orgTypeOptions={orgTypeOptions}
              onRemove={() => remove(field.name)}
            />
          ))}

          <Button
            type="dashed"
            onClick={() =>
              add({
                organizationTypeId: undefined,
                organizationReference: undefined,
                displayName: undefined,
              })
            }
            block
            icon={<PlusOutlined />}
            style={{ marginTop: 8 }}
          >
            Add Exclusion
          </Button>
        </div>
      )}
    </Form.List>
  )
}

const ExclusionRow = ({
  fieldName,
  connectionId,
  orgTypeOptions,
  onRemove,
}: {
  fieldName: number
  connectionId: string | undefined
  orgTypeOptions: { value: string; label: string }[]
  onRemove: () => void
}) => {
  const form = Form.useFormInstance()
  // This row's type, so the org picker reloads when it changes.
  const selectedType = Form.useWatch(
    ['orgExclusions', fieldName, 'organizationTypeId'],
    form,
  )

  const [orgs, setOrgs] = useState<DiscoveredOrg[]>([])
  const [orgsLoading, setOrgsLoading] = useState(false)
  const [orgsError, setOrgsError] = useState<string | null>(null)
  const [loadedForType, setLoadedForType] = useState<string | null>(null)

  // Loaded when the dropdown opens, not on render, so a form with several rows does not fire one
  // SOAP-backed request per row on mount.
  const ensureOrgsLoaded = useCallback(async () => {
    if (!connectionId || !selectedType) return
    if (loadedForType === selectedType) return
    setOrgsLoading(true)
    setOrgsError(null)
    try {
      const result = await connectionsGetWorkdayOrgsByType(connectionId, {
        typeId: selectedType,
      })
      setOrgs(result ?? [])
      setLoadedForType(selectedType)
    } catch (error) {
      setOrgsError(
        apiErrorMessage(
          error,
          'Could not load orgs for this type. Try Test Connection on the detail page.',
        ),
      )
    } finally {
      setOrgsLoading(false)
    }
  }, [connectionId, selectedType, loadedForType])

  // On a narrow viewport the org picker wraps onto its own line, and the remove button follows it.
  return (
    <div
      style={{
        marginBottom: 8,
        display: 'flex',
        flexWrap: 'wrap',
        gap: 8,
        alignItems: 'flex-start',
      }}
    >
      <Item
        name={[fieldName, 'organizationTypeId']}
        rules={[{ required: true, message: 'Type required' }]}
        style={{ flex: '1 1 140px', marginBottom: 0, minWidth: 0 }}
      >
        <Select
          placeholder="Type"
          options={orgTypeOptions}
          allowClear
          // Match on the type ID (the value).
          showSearch={{
            filterOption: (input, option) =>
              (option?.value as string)
                ?.toLowerCase()
                .includes(input.toLowerCase()) ?? false,
          }}
          // Wider than the trigger so a type ID with its display name and org count is not
          // truncated; capped at 90vw so it never overflows a phone's viewport.
          popupMatchSelectWidth={false}
          popupRender={(menu) => (
            <div style={{ minWidth: 'min(320px, 90vw)', maxWidth: '90vw' }}>
              {menu}
            </div>
          )}
          // A new type clears the row's org, which belongs to the old type.
          onChange={() => {
            form.setFields([
              {
                name: ['orgExclusions', fieldName, 'organizationReference'],
                value: undefined,
              },
              {
                name: ['orgExclusions', fieldName, 'displayName'],
                value: undefined,
              },
            ])
            setOrgs([])
            setLoadedForType(null)
          }}
        />
      </Item>
      <Item
        name={[fieldName, 'organizationReference']}
        rules={[{ required: true, message: 'Org required' }]}
        style={{ flex: '2 1 200px', marginBottom: 0, minWidth: 0 }}
      >
        <Select
          placeholder={
            !connectionId
              ? 'Save the connection first'
              : !selectedType
                ? 'Pick a type first'
                : orgsLoading
                  ? 'Loading…'
                  : orgsError
                    ? orgsError
                    : 'Pick an org'
          }
          disabled={!connectionId || !selectedType}
          // Wider than the trigger so long org names are not truncated; capped at 90vw.
          popupMatchSelectWidth={false}
          popupRender={(menu) => (
            <div style={{ minWidth: 'min(360px, 90vw)', maxWidth: '90vw' }}>
              {menu}
            </div>
          )}
          onOpenChange={(open) => {
            if (open) void ensureOrgsLoaded()
          }}
          onChange={(value, option) => {
            // Cached with the reference so the sync log and detail page can name the org without
            // asking Workday. Taken from the plain name, not the rendered label.
            const picked = Array.isArray(option) ? undefined : option
            const cached =
              (picked?.['data-name'] as string | undefined) ??
              (picked?.['data-reference-id'] as string | undefined) ??
              (value as string)
            form.setFieldValue(
              ['orgExclusions', fieldName, 'displayName'],
              cached,
            )
          }}
          options={orgs.map((o) => {
            const { primary, secondary } = buildOrgLabelParts(o)
            return {
              value: o.reference,
              // A string: the search matches it, and the trigger shows it once selected (an
              // optionRender element is not shown there).
              label: secondary ? `${primary} ${secondary}` : primary,
              // Read by onChange to cache the plain name.
              'data-name': o.displayName ?? undefined,
              'data-reference-id': o.referenceId ?? undefined,
            }
          })}
          optionRender={(option) => {
            const o = orgs.find((x) => x.reference === option.value)
            if (!o) return option.label
            const { primary, secondary } = buildOrgLabelParts(o)
            return (
              <div style={{ lineHeight: 1.3, padding: '2px 0' }}>
                <div>{primary}</div>
                {secondary && (
                  <div
                    style={{
                      fontSize: 12,
                      color: 'var(--ant-color-text-tertiary)',
                    }}
                  >
                    {secondary}
                  </div>
                )}
              </div>
            )
          }}
          notFoundContent={orgsLoading ? <Spin size="small" /> : undefined}
          // Match the label, so an org can be found by its name, Reference_ID or WID.
          showSearch={{
            filterOption: (input, option) =>
              String(option?.label ?? option?.value)
                .toLowerCase()
                .includes(input.toLowerCase()),
          }}
        />
      </Item>
      {/* Hidden carrier for the cached display name. Form.List submits this row as a single object,
          and the org-picker onChange above writes the label here so it round-trips on save. */}
      <Item name={[fieldName, 'displayName']} hidden noStyle>
        <Input type="hidden" />
      </Item>
      <Button
        type="text"
        danger
        icon={<CloseOutlined />}
        onClick={onRemove}
        aria-label="Remove exclusion"
      />
    </div>
  )
}
