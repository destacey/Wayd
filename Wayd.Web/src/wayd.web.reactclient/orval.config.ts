import { defineConfig } from 'orval'

const mutator = (name: string) => ({
  mutator: { path: 'src/services/api-fetch.ts', name },
})

type Schema = {
  allOf?: unknown[]
  oneOf?: Schema[]
  properties?: object
  additionalProperties?: unknown
  type?: string | string[]
  items?: Schema
}

type Parameter = { in?: string; schema?: Schema; explode?: boolean }

type Spec = {
  components?: { schemas?: Record<string, unknown> }
  paths?: Record<string, Record<string, unknown>>
}

/**
 * Removes the `{ type: 'object', additionalProperties: false }` member the API
 * adds to a derived schema's `allOf`. It declares no properties, yet Orval
 * renders it as `{ [key: string]: unknown }`, an index signature that no
 * interface satisfies, so a DTO could not be passed where its base type is
 * expected.
 */
function dropEmptyClosedAllOfMembers(spec: Spec): void {
  for (const schema of Object.values(spec.components?.schemas ?? {})) {
    const s = schema as Schema
    if (!s.allOf) continue
    s.allOf = s.allOf.filter((member) => {
      const m = member as Schema
      return !(m.additionalProperties === false && !m.properties && !m.allOf)
    })
  }
}

/**
 * Removes null from what a schema allows: from a `type` list
 * (`["string", "null"]`), and the `{ type: "null" }` member a nullable
 * reference's `oneOf` carries.
 */
function dropNull(schema: Schema): void {
  if (Array.isArray(schema.type)) {
    const types = schema.type.filter((t) => t !== 'null')
    schema.type = types.length === 1 ? types[0] : types
  }
  if (schema.oneOf) {
    schema.oneOf = schema.oneOf.filter((member) => member.type !== 'null')
  }
}

/**
 * Adapts each query parameter to how a URL carries it.
 *
 * - An array is exploded (`status=A&status=B`), the OpenAPI default for a
 *   query and what ASP.NET binds. Orval explodes only a parameter that says
 *   so, and otherwise joins the values with commas, which the API refuses.
 * - Nothing is nullable: a query string has no null, only a parameter left
 *   out, and Orval would send the text `null`. A C# `Guid?` or `DateTime?`
 *   parameter is published nullable, so callers pass `undefined` instead.
 */
function adaptQueryParameters(spec: Spec): void {
  for (const item of Object.values(spec.paths ?? {})) {
    for (const operation of Object.values(item)) {
      const parameters = (operation as { parameters?: Parameter[] })?.parameters
      for (const parameter of parameters ?? []) {
        if (parameter.in !== 'query' || !parameter.schema) continue
        dropNull(parameter.schema)
        if (parameter.schema.items) dropNull(parameter.schema.items)
        if (parameter.schema.type === 'array') parameter.explode ??= true
      }
    }
  }
}

function adaptSpec<T>(spec: T): T {
  dropEmptyClosedAllOfMembers(spec as Spec)
  adaptQueryParameters(spec as Spec)
  return spec
}

// Generates the typed fetch client in src/services/api from the OpenAPI
// document a Debug build of Wayd.Web.Api writes. Run `npm run generate:api`.
export default defineConfig({
  wayd: {
    input: {
      target: '../Wayd.Web.Api/wwwroot/api/v1/specification.json',
      override: { transformer: adaptSpec },
    },
    output: {
      client: 'fetch',
      mode: 'tags',
      // One file per tag, and every model in one shared wayd.schemas.ts.
      target: 'src/services/api/wayd.ts',
      clean: true,
      // No barrel: callers import the tag file they use, so a page compiles only those endpoints.
      indexFiles: false,
      // A path parameter goes through encodeURIComponent, so a value holding
      // `/` cannot climb out of its segment and send the session's token to
      // another endpoint. A value that is all dots (`..`) is left as it is, and
      // fetch would resolve it, so apiFetch refuses such a path.
      urlEncodeParameters: true,
      override: {
        ...mutator('apiFetch'),
        fetch: {
          // Return the body itself, as callers expect; a failed status throws.
          includeHttpResponseReturnType: false,
        },
        // Dates stay the strings the API sends, so the store holds plain data
        // (RTK Query's structural sharing and CSV export depend on it), but each
        // kind gets its own branded type so the compiler keeps them apart. These
        // must match `Instant` (src/utils/instant.ts) and `CalendarDate`
        // (src/utils/calendar-date.ts) exactly; Orval writes them inline because
        // it drops a custom type's import from a single schemas file.
        formatType: {
          'date-time': { type: "string & { readonly __brand: 'Instant' }" },
          date: { type: "string & { readonly __brand: 'CalendarDate' }" },
        },
        // The session pipeline's refresh and 401 sign-out must stay off these:
        // they send no token, or (logout) must send the stored one untouched.
        operations: {
          Auth_Login: mutator('anonymousApiFetch'),
          Auth_RefreshToken: mutator('anonymousApiFetch'),
          Auth_Exchange: mutator('anonymousApiFetch'),
          Auth_GetProviders: mutator('anonymousApiFetch'),
          Auth_Setup: mutator('anonymousApiFetch'),
          Auth_GetSetupModules: mutator('anonymousApiFetch'),
          Auth_Logout: mutator('logoutApiFetch'),
        },
      },
    },
  },
})
