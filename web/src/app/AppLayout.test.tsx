import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { Route, Routes, useLocation } from 'react-router';
import { LoginPage } from '../features/auth/LoginPage';
import { session } from '../lib/auth';
import { renderWithProviders } from '../test/render';
import { AppLayout } from './AppLayout';

function Where() {
  const location = useLocation();
  return <p data-testid="where">{location.pathname + location.search}</p>;
}

describe('AppLayout', () => {
  const fetchMock = vi.fn<typeof fetch>();

  beforeEach(() => {
    vi.stubGlobal('fetch', fetchMock);
    fetchMock.mockReset();
  });
  afterEach(() => {
    vi.unstubAllGlobals();
    session.end();
  });

  it('sends the next user to the start page after an explicit logout, not to the previous user page', async () => {
    session.start({ token: 'jwt-1', username: 'user1' });
    fetchMock.mockResolvedValue(Response.json({ accessToken: 'jwt-2', tokenType: 'Bearer', expiresIn: 3600 }));
    const user = userEvent.setup();
    renderWithProviders(
      <Routes>
        <Route path="/login" element={<LoginPage />} />
        <Route element={<AppLayout />}>
          <Route path="*" element={<Where />} />
        </Route>
      </Routes>,
      undefined,
      ['/imports/123'],
    );

    await user.click(screen.getByRole('button', { name: /Çıkış/ }));
    await user.type(await screen.findByLabelText('Kullanıcı adı'), 'user2');
    await user.type(screen.getByLabelText('Parola'), 'user2{Enter}');

    expect(await screen.findByTestId('where')).toHaveTextContent(/^\/$/);
  });
});
