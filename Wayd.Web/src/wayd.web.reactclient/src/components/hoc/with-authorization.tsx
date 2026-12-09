'use client'

import { ComponentType, FC } from 'react'
import NotAuthorized from '../common/not-authorized'
import useAuth from '../contexts/auth'

/**
 * Props the withAuthorization higher-order component adds to the wrapped component.
 */
export interface WithAuthorizationProps {
  /** The type of claim to check; overrides the HOC's default, else "Permission". */
  claimType?: string | never
  /** The value of the claim to check; overrides the HOC's default. */
  claimValue?: string | never
  /** What an unauthorized user sees: `NotAuthorized` (the default) renders the Not Authorized page, `DoNotRender` renders nothing. */
  notAuthorizedBehavior?: 'NotAuthorized' | 'DoNotRender'
}

/**
 * Wrapper for pages that require authorization.
 * Renders the Not Authorized page in place of the component (or nothing, per `notAuthorizedBehavior`)
 * when the user does not have the listed claim.
 * @param WrappedComponent - The component to wrap.
 * @param defaultClaimType - If claimType is not provided to the wrapped component, this will be used. Default is "Permission".
 * @param defaultClaimValue - If claimValue is not provided to the wrapped component, this will be used.
 */
const withAuthorization = <P extends object>(
  WrappedComponent: ComponentType<P>,
  defaultClaimType?: string,
  defaultClaimValue?: string,
): FC<P & WithAuthorizationProps> => {
  const wrappedComponentName =
    WrappedComponent.displayName || WrappedComponent.name || 'Component'

  const WithAuthorization: ComponentType<P & WithAuthorizationProps> = ({
    claimType,
    claimValue,
    notAuthorizedBehavior,
    ...props
  }) => {
    const { hasClaim } = useAuth()

    return hasClaim(
      claimType ?? defaultClaimType ?? 'Permission',
      (claimValue ?? defaultClaimValue ?? ''),
    ) ? (
      <WrappedComponent {...(props as P)} />
    ) : notAuthorizedBehavior === 'DoNotRender' ? (
      <></>
    ) : (
      <NotAuthorized />
    )
  }

  WithAuthorization.displayName = `withAuthorization(${wrappedComponentName})`

  return WithAuthorization
}

export default withAuthorization
