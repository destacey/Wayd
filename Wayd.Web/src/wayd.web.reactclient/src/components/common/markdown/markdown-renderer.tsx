'use client'

import React from 'react'
import ReactMarkdown, { type Options } from 'react-markdown'
import remarkGfm from 'remark-gfm'
import { useMarkdownComponents } from '.'
import rehypeRaw from 'rehype-raw'
import rehypeSanitize from 'rehype-sanitize'
import { sanitizeSchema } from './sanitize-schema'
import rehypeImagesAsLinks from './rehype-images-as-links'
import './markdown-renderer.css'

const remarkPlugins: Options['remarkPlugins'] = [remarkGfm]

// rehypeSanitize must stay after rehypeRaw — sanitizing first would leave the raw HTML unparsed and
// let it through untouched.
const rehypePlugins: Options['rehypePlugins'] = [
  rehypeRaw,
  [rehypeSanitize, sanitizeSchema],
]

const rehypePluginsWithImagesAsLinks: Options['rehypePlugins'] = [
  ...rehypePlugins,
  rehypeImagesAsLinks,
]

interface MarkdownRendererProps {
  markdown?: string | null
  /**
   * Show each image as a link to it rather than loading it. For text synced
   * from another system, whose images live there behind its own sign-in.
   */
  imagesAsLinks?: boolean
}

const MarkdownRenderer: React.FC<MarkdownRendererProps> = ({
  markdown,
  imagesAsLinks = false,
}) => {
  const markdownComponents = useMarkdownComponents()

  if (!markdown) return null
  return (
    <div className="wayd-markdown-renderer">
      <ReactMarkdown
        components={markdownComponents}
        remarkPlugins={remarkPlugins}
        rehypePlugins={
          imagesAsLinks ? rehypePluginsWithImagesAsLinks : rehypePlugins
        }
      >
        {markdown}
      </ReactMarkdown>
    </div>
  )
}

export default MarkdownRenderer
