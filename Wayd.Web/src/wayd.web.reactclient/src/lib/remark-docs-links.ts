/**
 * Remark plugin that rewrites relative links in MDX docs to absolute /docs/ paths.
 *
 * MDX files link by file system location (e.g., `../planning/risks`). Docusaurus
 * resolves those, but in the Next.js app the browser resolves them against the URL,
 * not the file path. This plugin runs at serialize time and resolves each against
 * the source file's slug, so `../planning/risks` in a file at
 * `user-guide/work-management/work-items` becomes `/docs/user-guide/planning/risks`.
 *
 * Options:
 *   - slug: string[] — The slug segments of the current doc
 *       For index pages: ['user-guide', 'planning', 'index']
 *       For leaf pages:  ['user-guide', 'planning', 'risks']
 *   - basePath: string — The base URL path for docs (default: '/docs')
 */
import { visit } from 'unist-util-visit'
import path from 'path'

interface RemarkDocsLinksOptions {
  slug?: string[]
  basePath?: string
}

export default function remarkDocsLinks(options: RemarkDocsLinksOptions = {}) {
  const { slug = [], basePath = '/docs' } = options

  // The source file's directory: the slug without its last segment, which is the
  // file name or 'index' (['user-guide', 'planning', 'index'] -> 'user-guide/planning').
  const sourceDir = slug.length > 1 ? slug.slice(0, -1).join('/') : ''

  return (tree: any) => {
    visit(tree, 'link', (node: any) => {
      const href = node.url
      if (!href) return

      // Skip external links, anchors, and already-absolute paths
      if (
        href.startsWith('http://') ||
        href.startsWith('https://') ||
        href.startsWith('#') ||
        href.startsWith('/')
      ) {
        return
      }

      const hashIndex = href.indexOf('#')
      const hrefPath = hashIndex >= 0 ? href.substring(0, hashIndex) : href
      const hash = hashIndex >= 0 ? href.substring(hashIndex) : ''

      if (!hrefPath.startsWith('./') && !hrefPath.startsWith('../')) {
        return
      }

      const resolved = path.posix.normalize(
        path.posix.join(sourceDir, hrefPath),
      )

      // Strip file extensions (.mdx, .md) and trailing /index
      const cleaned = resolved.replace(/\.mdx?$/, '').replace(/\/index$/, '')

      node.url = `${basePath}/${cleaned}${hash}`
    })
  }
}
