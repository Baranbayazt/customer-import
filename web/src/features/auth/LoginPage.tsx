import { useState, type FormEvent } from 'react';
import { useMutation } from '@tanstack/react-query';
import { Navigate, useLocation } from 'react-router';
import { Alert } from '../../components/ui/Alert';
import { Button } from '../../components/ui/Button';
import { Card } from '../../components/ui/Card';
import { ApiError, postJson } from '../../lib/api';
import { session, useSession } from '../../lib/auth';
import { BrandMark } from '../../app/BrandMark';
import { DEMO_ACCOUNTS } from './demoAccounts';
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
  if (error instanceof ApiError && error.code === 'ACCOUNT_DISABLED') return 'Hesabınız pasif durumda. Yöneticinize başvurun.';
  if (error instanceof ApiError && error.status === 401) return 'Kullanıcı adı ya da parola hatalı.';
  if (error instanceof ApiError && error.status === 0) return 'Sunucuya ulaşılamadı. Bağlantınızı kontrol edip yeniden deneyin.';
  return 'Giriş şu an yapılamıyor. Biraz sonra yeniden deneyin.';
}

export function LoginPage() {
  const current = useSession();
  const from = (useLocation().state as { from?: string } | null)?.from ?? '/';
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const login = useMutation({
    mutationFn: (credentials: Credentials) => postJson<LoginResponse>('/auth/login', credentials),
    // Starting the session re-renders this page, and the redirect below takes the user back to
    // where they were sent away from; a separate navigate() here would race with it.
    onSuccess: (response, { username }) => session.start({ token: response.accessToken, username }),
  });

  if (current) {
    // Someone else signing in after an expiry must not land on the previous user's page.
    const previous = session.expiredUser();
    return <Navigate to={!previous || previous === current.username ? from : '/'} replace />;
  }

  function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    login.mutate({ username: username.trim(), password });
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
            <input
              id="username"
              name="username"
              className="input"
              autoComplete="username"
              required
              autoFocus
              value={username}
              onChange={(event) => setUsername(event.target.value)}
            />
          </div>
          <div className="field">
            <label htmlFor="password">Parola</label>
            <input
              id="password"
              name="password"
              type="password"
              className="input"
              autoComplete="current-password"
              required
              value={password}
              onChange={(event) => setPassword(event.target.value)}
            />
          </div>
          {login.isError && <Alert tone="danger">{loginErrorMessage(login.error)}</Alert>}
          <Button type="submit" variant="primary" className="login__submit" disabled={login.isPending}>
            {login.isPending ? 'Giriş yapılıyor…' : 'Giriş yap'}
          </Button>
        </form>

        <section className="login__demo" aria-labelledby="demo-accounts">
          <h2 id="demo-accounts">Deneme hesapları</h2>
          <ul>
            {DEMO_ACCOUNTS.map((account) => (
              <li key={account.username}>
                <button
                  type="button"
                  className="login__demo-account"
                  onClick={() => {
                    setUsername(account.username);
                    setPassword(account.password);
                  }}
                >
                  Kullanıcı adı: <code>{account.username}</code> · Şifre: <code>{account.password}</code>
                </button>
              </li>
            ))}
          </ul>
        </section>
      </Card>
    </main>
  );
}
