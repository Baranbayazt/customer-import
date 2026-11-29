import type { ReactNode } from 'react';
import './EmptyState.css';

interface EmptyStateProps {
  icon: ReactNode;
  title: string;
  children?: ReactNode;
  tone?: 'neutral' | 'success';
}

export function EmptyState({ icon, title, children, tone = 'neutral' }: EmptyStateProps) {
  return (
    <div className={`empty empty--${tone}`}>
      <div className="empty__icon" aria-hidden="true">
        {icon}
      </div>
      <p className="empty__title">{title}</p>
      {children && <div className="empty__body">{children}</div>}
    </div>
  );
}
