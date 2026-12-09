import { Form, Input } from 'antd'

const { Item } = Form

export interface SecretFormItemProps {
  label: string
  name: string
  maxLength: number
  mode: 'create' | 'edit'
  /** Extra guidance appended after the edit-mode "leave blank" note. */
  extra?: string
  /**
   * On edit, the fields whose change needs the secret entered again, because the API only sends a stored
   * secret where it was entered for — e.g. "the organization".
   */
  requiredAgainWhen?: string
}

/**
 * A connector secret input. On edit it starts blank and is optional: the API never returns the
 * stored credential, a blank submission keeps it, and an admin changing an unrelated field may not
 * have the secret to hand.
 */
export const SecretFormItem: React.FC<SecretFormItemProps> = ({
  label,
  name,
  maxLength,
  mode,
  extra,
  requiredAgainWhen,
}) => {
  const isEdit = mode === 'edit'
  const keepNote = requiredAgainWhen
    ? `Leave blank to keep the current value, unless you change ${requiredAgainWhen}.`
    : 'Leave blank to keep the current value.'

  return (
    <Item
      label={label}
      name={name}
      rules={[{ required: !isEdit }]}
      extra={isEdit ? [keepNote, extra].filter(Boolean).join(' ') : extra}
    >
      <Input.Password
        maxLength={maxLength}
        autoComplete="new-password"
        placeholder={isEdit ? 'Unchanged' : undefined}
      />
    </Item>
  )
}
