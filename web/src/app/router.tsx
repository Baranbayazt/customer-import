import { Navigate, createBrowserRouter } from 'react-router';
import { LoginPage } from '../features/auth/LoginPage';
import { ImportDetailPage } from '../features/imports/ImportDetailPage';
import { ImportsPage } from '../features/imports/ImportsPage';
import { AppLayout } from './AppLayout';

export const router = createBrowserRouter([
  { path: '/login', element: <LoginPage /> },
  {
    element: <AppLayout />,
    children: [
      { index: true, element: <ImportsPage /> },
      { path: 'imports/:id', element: <ImportDetailPage /> },
    ],
  },
  { path: '*', element: <Navigate to="/" replace /> },
]);
