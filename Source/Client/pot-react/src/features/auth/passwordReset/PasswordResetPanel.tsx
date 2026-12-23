import { useEffect } from 'react';

import { useRequestPasswordReset } from '@/api/hooks';
import {
  Card,
  CardContent,
  CardDescription,
  CardHeader,
  CardTitle,
} from '@/components/ui/card';
import { logger } from '@/concerns';

import { CheckEmailMessage } from '../shared';
import { PasswordResetForm } from './components';
import usePasswordResetFlow from './hooks/usePasswordResetFlow';
import type { PasswordResetPanelProps } from './types/passwordResetTypes';

const CHECK_EMAIL_DETAIL =
  'The link is valid for 15 minutes\nand can be used once.';

function PasswordResetPanel({ onBack, onError }: PasswordResetPanelProps) {
  const { sendPasswordReset, isPending: isSending } =
    useRequestPasswordReset();
  const { state, updateUsername, goToCheckEmail, reset } =
    usePasswordResetFlow();

  useEffect(() => {
    logger.info('PasswordResetPanel', 'Mounted');

    return () => {
      logger.info('PasswordResetPanel', 'Unmounted');
    };
  }, []);

  const handleBack = () => {
    onError(null);
    reset();
    onBack();
  };

  const handleUsernameSubmit = async (username: string) => {
    updateUsername(username);

    onError(null);

    const result = await sendPasswordReset(username);

    if (result.success) {
      goToCheckEmail();
    } else {
      logger.error(
        'PasswordResetPanel',
        'Password reset request failed',
        result.error,
      );
      onError({
        title: result.error.code,
        description: result.error.description,
      });
    }
  };

  const handleDone = () => {
    onError(null);
    reset();
    onBack();
  };

  const isCheckEmail = state === 'check-email';

  return (
    <Card>
      <CardHeader>
        <CardTitle className="text-lg font-bold tracking-tight text-primary">
          {isCheckEmail ? 'Check Your Email' : 'Reset Password'}
        </CardTitle>
        <CardDescription>
          {isCheckEmail
            ? 'We sent you an email with a link to reset your password.'
            : 'Enter your username to receive a password-reset link'}
        </CardDescription>
      </CardHeader>
      <CardContent>
        {isCheckEmail ? (
          <CheckEmailMessage
            detail={CHECK_EMAIL_DETAIL}
            onComplete={handleDone}
          />
        ) : (
          <>
            <PasswordResetForm
              onSubmit={handleUsernameSubmit}
              isLoading={isSending}
            />
            <div className="mt-4 text-center text-sm">
              <button
                type="button"
                onClick={handleBack}
                className="underline underline-offset-4 text-foreground hover:text-primary transition-colors"
              >
                Back to login
              </button>
            </div>
          </>
        )}
      </CardContent>
    </Card>
  );
}

export default PasswordResetPanel;
