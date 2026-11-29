import type { FormEvent } from 'react';
import { useMutation } from '@tanstack/react-query';
import { Navigate, useLocation, useNavigate } from 'react-router';
import { Alert } from '../../components/ui/Alert';
import { Button } from '../../components/ui/Button';
import { Card } from '../../components/ui/Card';
import { ApiError, postJson } from '../../lib/api';
import { session, useSession } from '../../lib/auth';
import { BrandMark } from '../../app/BrandMark';
import './LoginPage.css';

interface Credentials {
  username: string;
  password: string;
}

interface LoginResponse {
  accessToken: string;
  tokenType: string;
  expiresIn: number;
}

function loginErrorMessage(error: Error) {
  if (error instanceof ApiError && error.status === 401) return 'Kullanıcı adı ya da parola hatalı.';
  if (error instanceof ApiError && error.status === 0) return 'Sunucuya ulaşılamadı. Bağlantınızı kontrol edip yeniden deneyin.';
  return 'Giriş şu an yapılamıyor. Biraz sonra yeniden deneyin.';
}

export function LoginPage() {
  const current = useSession();
  const navigate = useNavigate();
  const from = (useLocation().state as { from?: string } | null)?.from ?? '/';
  const login = useMutation({
    mutationFn: (credentials: Credentials) => postJson<LoginResponse>('/auth/login', credentials),
    onSuccess: (response, { username }) => {
      session.start({ token: response.accessToken, username });
      navigate(from, { replace: true });
    },
  });

  if (current) return <Navigate to="/" replace />;

  function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    login.mutate({ username: String(form.get('username')).trim(), password: String(form.get('password')) });
  }

  return (
    <main className="login">
      <Card className="login__card">
        <header className="login__header">
          <BrandMark />
          <h1>Customer Import</h1>
          <p className="muted">CSV müşteri aktarım paneli</p>
        </header>

        {session.isExpired() && !login.isError && (
          <Alert tone="info">Oturumunuzun süresi doldu. Devam etmek için yeniden giriş yapın.</Alert>
        )}

        <form className="login__form" onSubmit={onSubmit}>
          <div className="field">
            <label htmlFor="username">Kullanıcı adı</label>
            <input id="username" name="username" className="input" autoComplete="username" required autoFocus />
          </div>
          <div className="field">
            <label htmlFor="password">Parola</label>
            <input id="password" name="password" type="password" className="input" autoComplete="current-password" required />
          </div>
          {login.isError && <Alert tone="danger">{loginErrorMessage(login.error)}</Alert>}
          <Button type="submit" variant="primary" className="login__submit" disabled={login.isPending}>
            {login.isPending ? 'Giriş yapılıyor…' : 'Giriş yap'}
          </Button>
        </form>
      </Card>
    </main>
  );
}
