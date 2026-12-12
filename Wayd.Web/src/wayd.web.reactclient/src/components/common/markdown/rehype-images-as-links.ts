/** The parts of a hast node this plugin reads; the full types come from a transitive package. */
interface HastNode {
  type: string
  tagName?: string
  properties?: Record<string, unknown>
  children?: HastNode[]
  value?: string
}

const WEB_ADDRESS = /^https?:\/\//i

const textNode = (value: string): HastNode => ({ type: 'text', value })

const replacementFor = (image: HastNode, insideLink: boolean): HastNode => {
  const src = image.properties?.src
  const alt =
    typeof image.properties?.alt === 'string' ? image.properties.alt : ''

  // Inside a link, a second link would nest one anchor in another; the alt
  // text keeps the reader's place and the outer link still goes somewhere.
  if (insideLink || typeof src !== 'string' || !WEB_ADDRESS.test(src)) {
    return textNode(alt)
  }

  return {
    type: 'element',
    tagName: 'a',
    properties: { href: src },
    children: [textNode(alt || 'Image')],
  }
}

const rewrite = (node: HastNode, insideLink: boolean) => {
  if (!node.children) return
  const inLink = insideLink || node.tagName === 'a'
  node.children = node.children.map((child) => {
    if (child.type === 'element' && child.tagName === 'img') {
      return replacementFor(child, inLink)
    }
    rewrite(child, inLink)
    return child
  })
}

/**
 * Turns every image into a link to it, or into its alt text when it has no
 * web address or sits inside a link. For text synced from another system,
 * whose images live there behind its own sign-in: a browser loading one gets a
 * broken image and sends that system a request the reader never chose to make.
 *
 * Runs after sanitizing, on the tree that will render, so it sees images
 * written in any Markdown or HTML form.
 */
const rehypeImagesAsLinks = () => (tree: HastNode) => rewrite(tree, false)

export default rehypeImagesAsLinks
