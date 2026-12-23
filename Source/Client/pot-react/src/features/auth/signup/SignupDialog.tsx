import { useEffect, useState } from 'react';

import { useRequestSignup } from '@/api/hooks';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { logger } from '@/concerns';

import { CheckEmailMessage } from '../shared';
import { SignupForm } from './components';
import useSignupFlow from './hooks/useSignupFlow';
import type { SignupDialogProps } from './types/signupTypes';

const CHECK_EMAIL_DETAIL =
  'The link is valid for 15 minutes\nand can be used once.';

function SignupDialog({ open, onOpenChange, onError }: SignupDialogProps) {
  const { sendSignup, isPending: isSending } = useRequestSignup();
  const [signupErrorMessage, setSignupErrorMessage] = useState('');
  const { state, updateUsername, updateEmail, goToCheckEmail, reset } =
    useSignupFlow();

  // Log dialog mount/unmount for analytics (no state changes, so no effect lint).
  useEffect(() => {
    if (open) {
      logger.info('SignupDialog', 'Mounted');
    }

    return () => {
      if (open) {
        logger.info('SignupDialog', 'Unmounted');
      }
    };
  }, [open]);

  // Reset when the user closes the dialog (Escape/backdrop/✕). Kept in the close
  // handler rather than an effect because it also runs flow/parent side effects
  // (reset(), onError(null)); the react-hooks rules discourage setState in effects.
  const handleOpenChange = (nextOpen: boolean) => {
    if (!nextOpen) {
      setSignupErrorMessage('');
      onError(null);
      reset();
    }

    onOpenChange(nextOpen);
  };

  const handleSignupSubmit = async (username: string, email: string) => {
    updateUsername(username);
    updateEmail(email);

    // Clear any previous errors when user tries again
    setSignupErrorMessage('');
    onError(null);

    const result = await sendSignup(username, email);

    if (result.success) {
      if (result.value.status === 'Success') {
        goToCheckEmail();
      } else if (result.value.status === 'UsernameTaken') {
        // Show username taken error inline in the form
        setSignupErrorMessage(result.value.message);
      }
    } else {
      logger.error('SignupDialog', 'Signup request failed', result.error);
      onError({
        title: result.error.code,
        description: result.error.description,
      });
    }
  };

  const handleDone = () => {
    // Clear any errors - flow completed successfully
    onError(null);
    reset();
    onOpenChange(false);
  };

  const getDialogTitle = () => {
    switch (state) {
      case 'user-input':
        return 'Create Account';
      case 'check-email':
        return 'Check Your Email';
      default:
        return 'Sign Up';
    }
  };

  const getDialogDescription = () => {
    switch (state) {
      case 'user-input':
        return 'Enter your username and email to get started.';
      case 'check-email':
        return 'We sent you an email with a link to choose your password.';
      default:
        return '';
    }
  };

  const renderCurrentPhase = () => {
    switch (state) {
      case 'user-input':
        return (
          <SignupForm
            onSubmit={handleSignupSubmit}
            isLoading={isSending}
            errorMessage={signupErrorMessage}
          />
        );
      case 'check-email':
        return (
          <CheckEmailMessage
            detail={CHECK_EMAIL_DETAIL}
            onComplete={handleDone}
          />
        );
      default:
        return null;
    }
  };

  return (
    <Dialog open={open} onOpenChange={handleOpenChange}>
      <DialogContent className="sm:max-w-sm top-[30%] translate-y-[-30%] left-[60%] translate-x-[-40%] flex flex-col">
        <DialogHeader>
          <DialogTitle>{getDialogTitle()}</DialogTitle>
          <DialogDescription>{getDialogDescription()}</DialogDescription>
        </DialogHeader>

        <div className="mt-6">{renderCurrentPhase()}</div>
      </DialogContent>
    </Dialog>
  );
}

export default SignupDialog;
