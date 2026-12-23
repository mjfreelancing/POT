import { useEffect, useState } from 'react';

import { useRequestSignup } from '@/api/hooks';
import {
  Card,
  CardContent,
  CardDescription,
  CardHeader,
  CardTitle,
} from '@/components/ui/card';
import { logger } from '@/concerns';

import { CheckEmailMessage } from '../shared';
import { SignupForm } from './components';
import useSignupFlow from './hooks/useSignupFlow';
import type { SignupPanelProps } from './types/signupTypes';

const CHECK_EMAIL_DETAIL =
  'The link is valid for 15 minutes\nand can be used once.';

function SignupPanel({ onBack, onError }: SignupPanelProps) {
  const { sendSignup, isPending: isSending } = useRequestSignup();
  const [signupErrorMessage, setSignupErrorMessage] = useState('');
  const { state, updateUsername, updateEmail, goToCheckEmail, reset } =
    useSignupFlow();

  useEffect(() => {
    logger.info('SignupPanel', 'Mounted');

    return () => {
      logger.info('SignupPanel', 'Unmounted');
    };
  }, []);

  const handleBack = () => {
    setSignupErrorMessage('');
    onError(null);
    reset();
    onBack();
  };

  const handleSignupSubmit = async (username: string, email: string) => {
    updateUsername(username);
    updateEmail(email);

    setSignupErrorMessage('');
    onError(null);

    const result = await sendSignup(username, email);

    if (result.success) {
      if (result.value.status === 'Success') {
        goToCheckEmail();
      } else if (result.value.status === 'UsernameTaken') {
        setSignupErrorMessage(result.value.message);
      }
    } else {
      logger.error('SignupPanel', 'Signup request failed', result.error);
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
          {isCheckEmail ? 'Check Your Email' : 'Create Account'}
        </CardTitle>
        <CardDescription>
          {isCheckEmail
            ? 'We sent you an email with a link to choose your password.'
            : 'Enter your username and email to get started.'}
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
            <SignupForm
              onSubmit={handleSignupSubmit}
              isLoading={isSending}
              errorMessage={signupErrorMessage}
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

export default SignupPanel;
