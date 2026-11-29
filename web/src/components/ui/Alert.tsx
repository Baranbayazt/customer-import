import type { ReactNode } from 'react';
import { CircleAlert, CircleCheck, Info } from 'lucide-react';
import './Alert.css';

interface AlertProps {
  tone: 'info' | 'success' | 'danger';
  title?: ReactNode;
  action?: ReactNode;
  children?: ReactNode;
}

const ICONS = { info: Info, success: CircleCheck, danger: CircleAlert };

export function Alert({ tone, title, action, children }: AlertProps) {
  const Icon = ICONS[tone];
  return (
    <div className={`alert alert--${tone}`} role={tone === 'danger' ? 'alert' : 'status'}>
      <Icon className="alert__icon" aria-hidden="true" />
      <div className="alert__body">
        {title && <p className="alert__title">{title}</p>}
        {children}
      </div>
      {action && <div className="alert__action">{action}</div>}
    </div>
  );
}
