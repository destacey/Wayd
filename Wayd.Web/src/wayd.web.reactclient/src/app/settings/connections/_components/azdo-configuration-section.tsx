'use client'

import {
  ConnectionDetailsDto,
  TestAzureDevOpsConnectionRequest,
} from '@/src/services/api/wayd.schemas'
import { useTestAzdoConfigurationMutation } from '@/src/store/features/app-integration/azdo-integration-api'
import { Button, Form, FormInstance, Input, Typography } from 'antd'
import { useState } from 'react'
import { apiErrorMessage } from '@/src/utils'
import { SecretFormItem } from './secret-form-item'

const { Item } = Form
const { Text } = Typography

export interface ConfigSectionProps {
  form: FormInstance
  mode: 'create' | 'edit'
  /**
   * The existing connection being edited. Undefined on the create form. Sections that need to
   * read connection-derived state (e.g. Workday's discovered org-types catalog populated by the
   * init probe) consume this; sections that don't can ignore it.
   */
  connection?: ConnectionDetailsDto
  /** Microsoft Teams create form: last verify failure for the current credentials. */
  teamsVerifyError?: string | null
}

export const AzureDevOpsConfigurationSection: React.FC<ConfigSectionProps> = ({
  form,
  mode,
}) => {
  const [testConfigurationResult, setTestConfigurationResult] =
    useState<string>()
  const [isTestingConfiguration, setTestingConfiguration] = useState(false)

  const [testConfig] = useTestAzdoConfigurationMutation()

  const organization = Form.useWatch('organization', form)
  const personalAccessToken = Form.useWatch('personalAccessToken', form)

  const testConnectionConfiguration = async (
    configuration: TestAzureDevOpsConnectionRequest,
  ) => {
    try {
      await testConfig(configuration).unwrap()
      setTestConfigurationResult('Successfully tested configuration.')
    } catch (error) {
      // Azure DevOps's own reason for refusing the token comes back as a 400.
      setTestConfigurationResult(
        apiErrorMessage(error, 'Failed to test configuration.'),
      )
    } finally {
      setTestingConfiguration(false)
    }
  }

  return (
    <>
      <Item
        label="Organization"
        name="organization"
        rules={[{ required: true }]}
      >
        <Input showCount maxLength={128} />
      </Item>
      <SecretFormItem
        label="Personal Access Token"
        name="personalAccessToken"
        maxLength={128}
        mode={mode}
        requiredAgainWhen="the organization"
        extra="Testing the configuration requires a token — the stored one is never sent back to the browser."
      />

      <Item>
        <Button
          type="primary"
          disabled={!organization || !personalAccessToken}
          loading={isTestingConfiguration}
          onClick={() => {
            setTestingConfiguration(true)
            testConnectionConfiguration({ organization, personalAccessToken })
          }}
        >
          Test Configuration
        </Button>
        <Text type="secondary" style={{ marginLeft: '10px' }}>
          {testConfigurationResult}
        </Text>
      </Item>
    </>
  )
}
