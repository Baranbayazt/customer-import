import type { ReactNode, Ref } from 'react';
import { CircleAlert, CircleCheck, Info } from 'lucide-react';
import './Alert.css';

interface AlertProps {
  tone: 'info' | 'success' | 'danger';
  title?: ReactNode;
  action?: ReactNode;
  children?: ReactNode;
  /** Set with tabIndex={-1} to move focus to the alert when it replaces the focused control. */
  ref?: Ref<HTMLDivElement>;
  tabIndex?: number;
}

const ICONS = { info: Info, success: CircleCheck, danger: CircleAlert };

export function Alert({ tone, title, action, children, ref, tabIndex }: AlertProps) {
  const Icon = ICONS[tone];
  return (
    <div ref={ref} tabIndex={tabIndex} className={`alert alert--${tone}`} role={tone === 'danger' ? 'alert' : 'status'}>
      <Icon className="alert__icon" aria-hidden="true" />
      <div className="alert__body">
        {title && <p className="alert__title">{title}</p>}
        {children}
      </div>
      {action && <div className="alert__action">{action}</div>}
    </div>
  );
}
