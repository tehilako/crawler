import { useState } from 'react';
import type { PageTreeNode as PageTreeNodeType } from '../types';

function PageTreeNode({ node }: { node: PageTreeNodeType }) {
  const [expanded, setExpanded] = useState(true);
  const hasChildren = node.children.length > 0;
  const ratioPct = (node.domainLinkRatio * 100).toFixed(1);

  return (
    <li className="tree-node">
      <div className="tree-row">
        {hasChildren ? (
          <button
            type="button"
            className="tree-toggle"
            onClick={() => setExpanded((e) => !e)}
            aria-expanded={expanded}
          >
            {expanded ? '−' : '+'}
          </button>
        ) : (
          <span className="tree-toggle-spacer" />
        )}
        <a href={node.url} target="_blank" rel="noreferrer">
          {node.url}
        </a>
        <span className="meta">{ratioPct}% same-domain</span>
      </div>
      {expanded && hasChildren && (
        <ul className="tree">
          {node.children.map((child) => (
            <PageTreeNode key={child.id} node={child} />
          ))}
        </ul>
      )}
    </li>
  );
}

export function PageTree({ nodes }: { nodes: PageTreeNodeType[] }) {
  if (nodes.length === 0)
    return null;

  return (
    <ul className="tree">
      {nodes.map((node) => (
        <PageTreeNode key={node.id} node={node} />
      ))}
    </ul>
  );
}
