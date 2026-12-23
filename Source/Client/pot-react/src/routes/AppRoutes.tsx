import { lazy, Suspense } from 'react';
import { Navigate, Outlet, Route, Routes } from 'react-router';

import { logoutManager } from '@/concerns';
import { useAuthContext } from '@/features/auth/contexts';
import LoginPage from '@/features/auth/LoginPage';

// Lazy load page components to enable code splitting and reduce the initial bundle size
const AccountsPage = lazy(() => import('../features/accounts/AccountsPage'));
const ClaimPage = lazy(() => import('../features/auth/claim/ClaimPage'));
const DashboardPage = lazy(() => import('../features/dashboard/DashboardPage'));
const IncomesPage = lazy(() => import('../features/incomes/IncomesPage'));
const ExpensesPage = lazy(() => import('../features/expenses/ExpensesPage'));

const PendingApprovalsPage = lazy(
  () => import('../features/approvals/pages/PendingApprovalsPage'),
);

const ProjectionsPage = lazy(
  () => import('../features/projections/ProjectionsPage'),
);

const UsersPage = lazy(() => import('../features/users/UsersPage'));

const CreateAccountSheet = lazy(
  () => import('../features/accounts/create/CreateAccountSheet'),
);

const EditAccountSheet = lazy(
  () => import('../features/accounts/edit/EditAccountSheet'),
);

const CreateIncomeSheet = lazy(
  () => import('../features/incomes/create/CreateIncomeSheet'),
);

const EditIncomeSheet = lazy(
  () => import('../features/incomes/edit/EditIncomeSheet'),
);

const CreateExpenseSheet = lazy(
  () => import('../features/expenses/create/CreateExpenseSheet'),
);

const EditExpenseSheet = lazy(
  () => import('../features/expenses/edit/EditExpenseSheet'),
);

const InviteUserSheet = lazy(
  () => import('../features/users/components/InviteUserSheet'),
);

// ProtectedRoute component for protecting routes
function ProtectedRoute() {
  const { isAuthenticated, isInitialized } = useAuthContext();

  // Show nothing while checking for HTTP-only cookie refresh
  if (!isInitialized) {
    return null;
  }

  if (!isAuthenticated) {
    return <Navigate to="/login" replace />;
  }

  return <Outlet />;
}

// LogoutRoute component for handling forced logout
function LogoutRoute() {
  // Use the global logout manager to trigger logout - same as other parts of the app
  logoutManager.logout();

  // Always redirect to login after logout attempt
  return <Navigate to="/login" replace />;
}

function AppRoutes() {
  return (
    <Suspense>
      <Routes>
        <Route path="/login" element={<LoginPage />} />
        <Route path="/logout" element={<LogoutRoute />} />
        <Route path="/signup/claim" element={<ClaimPage flow="signup" />} />
        <Route
          path="/password-reset/claim"
          element={<ClaimPage flow="password-reset" />}
        />
        <Route
          path="/invitation/claim"
          element={<ClaimPage flow="invitation" />}
        />
        <Route element={<ProtectedRoute />}>
          <Route path="/" element={<Navigate replace to="dashboard" />} />
          <Route path="/dashboard" element={<DashboardPage />} />
          <Route path="/projections" element={<ProjectionsPage />} />
          <Route path="/accounts" element={<AccountsPage />}>
            <Route path="create" element={<CreateAccountSheet />} />
            <Route path="edit/:id" element={<EditAccountSheet />} />
          </Route>
          <Route path="/incomes" element={<IncomesPage />}>
            <Route path="create" element={<CreateIncomeSheet />} />
            <Route path="edit/:id" element={<EditIncomeSheet />} />
          </Route>
          <Route path="/expenses" element={<ExpensesPage />}>
            <Route path="create" element={<CreateExpenseSheet />} />
            <Route path="edit/:id" element={<EditExpenseSheet />} />
          </Route>
          <Route path="/users" element={<UsersPage />}>
            <Route path="invite" element={<InviteUserSheet />} />
          </Route>
          <Route path="/approvals/pending" element={<PendingApprovalsPage />} />
          {/* Catch-all route: redirect unknown paths to dashboard */}
          <Route path="*" element={<Navigate replace to="/dashboard" />} />
        </Route>
      </Routes>
    </Suspense>
  );
}

export { AppRoutes };
