import type { TableHTMLAttributes } from 'react';
import './Table.css';

/** The wrapper scrolls horizontally so narrow screens keep every column readable. */
export function Table({ className = '', ...props }: TableHTMLAttributes<HTMLTableElement>) {
  return (
    <div className="table-scroll">
      <table className={`table ${className}`} {...props} />
    </div>
  );
}
