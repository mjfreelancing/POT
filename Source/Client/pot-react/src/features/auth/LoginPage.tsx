import { useQueryClient } from '@tanstack/react-query';
import { Info } from 'lucide-react';
import { useState } from 'react';
import { useNavigate } from 'react-router';

import { AuthenticationError } from '@/api/errors/apiErrors';
import { useLogin } from '@/api/hooks/useAuth';
import type { LoginCredentials } from '@/api/types/auth';
import { ErrorSheet } from '@/components/feedback';
import { logger, useCacheInvalidation } from '@/concerns';
import { useAuthContext } from '@/features/auth/contexts';
import LoginForm from '@/features/auth/LoginForm';
import {
  clearSessionEndExpected,
  clearSessionNotice,
  readSessionNotice,
} from '@/features/auth/sessionNotice';
import type { DisplayError } from '@/lib';

const LOGIN_TIMEOUT_MS = 120000;

function LoginPage() {
  const [authError, setAuthError] = useState<DisplayError | null>(null);
  const [otherError, setOtherError] = useState<DisplayError | null>(null);
  const [notice, setNotice] = useState<{ title: string; message: string } | null>(
    null,
  );
  // A brief message supplied by whatever ended the previous session, such as the account-deletion block.
  const [sessionNotice] = useState(readSessionNotice);
  const navigate = useNavigate();
  const loginMutation = useLogin();
  const { login } = useAuthContext();
  const queryClient = useQueryClient();
  const invalidateCache = useCacheInvalidation(queryClient);

  const handleLogin = async (values: LoginCredentials) => {
    setAuthError(null);
    setOtherError(null);
    setNotice(null);
    const controller = new AbortController();
    try {
      const result = await loginMutation.mutateAsync({
        data: values,
        signal: controller.signal,
        timeoutMs: LOGIN_TIMEOUT_MS,
      });

      if (result.success) {
        const response = result.value;

        if (response.status === 'Approval') {
          logger.info('Auth', 'Account pending approval');
          // Server always provides message for Approval status
          setNotice({
            title: 'Account Pending Approval',
            message: response.message,
          });
          return;
        }

        if (response.status === 'InvitationLink') {
          logger.info('Auth', 'Account has no password and a live invitation');
          setNotice({
            title: 'Use Your Invitation Link',
            message: response.message,
          });
          return;
        }

        if (response.status === 'InvitationExpired') {
          logger.info('Auth', 'Account invitation has lapsed');
          setNotice({
            title: 'Invitation Lapsed',
            message: response.message,
          });
          return;
        }

        if (response.status === 'Success') {
          logger.info('Auth', 'Login successful');

          // The sign-out notice has served its purpose once the person signs in.
          clearSessionNotice();
          clearSessionEndExpected();

          // First set the tokens to enable authenticated API calls
          // Note: refreshToken is now in HTTP-only cookie
          login(response.accessToken);

          // Force an immediate me query to get user info and permissions
          invalidateCache(['me']);

          navigate('/');
          return;
        }

        // Exhaustive check - TypeScript ensures we've handled all cases
        const _exhaustive: never = response;
        logger.error('Auth', 'Unexpected login response', _exhaustive);
      } else {
        logger.warn('Auth', 'Login request failed', result.error);

        if (result.error instanceof AuthenticationError) {
          setAuthError({
            title: result.error.code,
            description: result.error.description,
          });
        } else {
          setOtherError({
            title: result.error.code,
            description: result.error.description,
          });
        }
      }
    } finally {
      controller.abort();
    }
  };

  return (
    <div className="flex min-h-screen w-full items-center justify-center p-6 md:p-10">
      <div className="w-full max-w-sm">
        {sessionNotice && (
          <div
            role="status"
            className="mb-4 flex items-start gap-3 rounded-lg border border-amber-500/50 bg-amber-50 p-4 text-amber-900 dark:border-amber-400/50 dark:bg-amber-950/40 dark:text-amber-200"
          >
            <Info className="mt-0.5 h-5 w-5 shrink-0 text-amber-600 dark:text-amber-400" />
            <p className="text-sm font-medium">{sessionNotice}</p>
          </div>
        )}
        <LoginForm
          onSubmit={handleLogin}
          error={authError ? authError.description : undefined}
          notice={notice ?? undefined}
          onPasswordResetError={setOtherError}
          onSignupError={setOtherError}
        />
        {otherError && (
          <ErrorSheet
            title={otherError.title}
            description={otherError.description}
            onDismiss={() => setOtherError(null)}
          />
        )}
      </div>
    </div>
  );
}

export default LoginPage;
