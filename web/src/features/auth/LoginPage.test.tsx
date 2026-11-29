import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { session } from '../../lib/auth';
import { Route, Routes, useLocation } from 'react-router';
import { renderWithProviders } from '../../test/render';
import { LoginPage } from './LoginPage';

function Where() {
  const location = useLocation();
  return <p data-testid="where">{location.pathname + location.search}</p>;
}

describe('LoginPage', () => {
  const fetchMock = vi.fn<typeof fetch>();

  beforeEach(() => {
    vi.stubGlobal('fetch', fetchMock);
    fetchMock.mockReset();
    session.end();
  });
  afterEach(() => vi.unstubAllGlobals());

  async function submit(username: string, password: string) {
    const user = userEvent.setup();
    renderWithProviders(<LoginPage />);
    await user.type(screen.getByLabelText('Kullanıcı adı'), username);
    await user.type(screen.getByLabelText('Parola'), `${password}{Enter}`);
  }

  it('says credentials are wrong on 401 without revealing which one', async () => {
    fetchMock.mockResolvedValue(
      new Response(JSON.stringify({ status: 401 }), {
        status: 401,
        headers: { 'Content-Type': 'application/problem+json' },
      }),
    );
    await submit('operator', 'yanlis');

    expect(await screen.findByRole('alert')).toHaveTextContent('Kullanıcı adı ya da parola hatalı');
    expect(session.get()).toBeNull();
  });

  it('disables the button while signing in', async () => {
    fetchMock.mockReturnValue(new Promise(() => {}));
    await submit('operator', 'parola');

    expect(screen.getByRole('button', { name: 'Giriş yapılıyor…' })).toBeDisabled();
  });

  it('starts a session on success', async () => {
    fetchMock.mockResolvedValue(Response.json({ accessToken: 'jwt-1', tokenType: 'Bearer', expiresIn: 3600 }));
    await submit('operator', 'parola');

    await vi.waitFor(() => expect(session.get()).toEqual({ token: 'jwt-1', username: 'operator' }));
  });

  it('lists the demo accounts with their default passwords and fills the form when one is picked', async () => {
    const user = userEvent.setup();
    renderWithProviders(<LoginPage />);

    const note = screen.getByRole('region', { name: 'Deneme hesapları' });
    expect(note).toHaveTextContent('Kullanıcı adı: user2');
    expect(note).toHaveTextContent('Şifre: user2');
    expect(note).not.toHaveTextContent('görür');

    await user.click(screen.getByRole('button', { name: /user2/ }));

    expect(screen.getByLabelText('Kullanıcı adı')).toHaveValue('user2');
    expect(screen.getByLabelText('Parola')).toHaveValue('user2');
  });

  it('tells a disabled account that it is disabled, not that the password is wrong', async () => {
    fetchMock.mockResolvedValue(
      new Response(JSON.stringify({ status: 401, code: 'ACCOUNT_DISABLED', detail: 'Hesap pasif durumda.' }), {
        status: 401,
        headers: { 'Content-Type': 'application/problem+json' },
      }),
    );
    await submit('user2', 'user2');

    expect(await screen.findByRole('alert')).toHaveTextContent('Hesabınız pasif');
  });

  it('returns to the page the user was sent away from', async () => {
    fetchMock.mockResolvedValue(Response.json({ accessToken: 'jwt-1', tokenType: 'Bearer', expiresIn: 3600 }));
    const user = userEvent.setup();
    renderWithProviders(
      <Routes>
        <Route path="/login" element={<LoginPage />} />
        <Route path="*" element={<Where />} />
      </Routes>,
      undefined,
      [{ pathname: '/login', state: { from: '/?status=Completed&page=2' } }],
    );
    await user.type(screen.getByLabelText('Kullanıcı adı'), 'user1');
    await user.type(screen.getByLabelText('Parola'), 'user1{Enter}');

    expect(await screen.findByTestId('where')).toHaveTextContent('/?status=Completed&page=2');
  });

  it('sends a different user to the home page after someone else\'s session expired', async () => {
    session.start({ token: 'old', username: 'user2' });
    session.end(true);
    fetchMock.mockResolvedValue(Response.json({ accessToken: 'jwt-1', tokenType: 'Bearer', expiresIn: 3600 }));
    const user = userEvent.setup();
    renderWithProviders(
      <Routes>
        <Route path="/login" element={<LoginPage />} />
        <Route path="*" element={<Where />} />
      </Routes>,
      undefined,
      [{ pathname: '/login', state: { from: '/imports/of-user2' } }],
    );
    await user.type(screen.getByLabelText('Kullanıcı adı'), 'user1');
    await user.type(screen.getByLabelText('Parola'), 'user1{Enter}');

    expect(await screen.findByTestId('where')).toHaveTextContent(/^\/$/);
  });
});
