import type { Tone } from './Badge';
import './ProgressBar.css';

interface ProgressBarProps {
  /** null renders the indeterminate state (work queued, amount unknown). */
  value: number | null;
  label: string;
  tone?: Tone;
  size?: 'md' | 'sm';
}

export function ProgressBar({ value, label, tone = 'accent', size = 'md' }: ProgressBarProps) {
  const clamped = value === null ? null : Math.min(100, Math.max(0, value));
  return (
    <div
      className={`progress progress--${tone} progress--${size}`}
      role="progressbar"
      aria-label={label}
      aria-valuemin={0}
      aria-valuemax={100}
      aria-valuenow={clamped === null ? undefined : Math.floor(clamped)}
    >
      <div
        className={clamped === null ? 'progress__bar progress__bar--indeterminate' : 'progress__bar'}
        style={clamped === null ? undefined : { width: `${clamped}%` }}
      />
    </div>
  );
}
