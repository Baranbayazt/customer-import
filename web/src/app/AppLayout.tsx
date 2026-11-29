import { LogOut, UserRound } from 'lucide-react';
import { Link, Navigate, Outlet, useLocation } from 'react-router';
import { Button } from '../components/ui/Button';
import { session, useSession } from '../lib/auth';
import { BrandMark } from './BrandMark';
import './AppLayout.css';

export function AppLayout() {
  const current = useSession();
  const location = useLocation();

  if (!current) return <Navigate to="/login" replace state={{ from: location.pathname + location.search }} />;

  return (
    <div className="shell">
      <header className="topbar">
        <div className="topbar__inner">
          <Link to="/" className="brand">
            <BrandMark />
            Customer Import
          </Link>
          <div className="topbar__user">
            <span className="topbar__name">
              <UserRound aria-hidden="true" />
              {current.username}
            </span>
            <Button variant="ghost" size="sm" onClick={() => session.end()}>
              <LogOut aria-hidden="true" />
              Çıkış
            </Button>
          </div>
        </div>
      </header>
      <main className="content">
        <Outlet />
      </main>
    </div>
  );
}
