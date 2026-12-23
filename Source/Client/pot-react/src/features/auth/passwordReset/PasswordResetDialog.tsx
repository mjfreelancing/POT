import { useEffect } from 'react';

import { useRequestPasswordReset } from '@/api/hooks';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { logger } from '@/concerns';

import { CheckEmailMessage } from '../shared';
import { PasswordResetForm } from './components';
import usePasswordResetFlow from './hooks/usePasswordResetFlow';
import type { PasswordResetDialogProps } from './types/passwordResetTypes';

const CHECK_EMAIL_DETAIL =
  'The link is valid for 15 minutes\nand can be used once.';

function PasswordResetDialog({
  open,
  onOpenChange,
  onError,
}: PasswordResetDialogProps) {
  const { sendPasswordReset, isPending: isSending } = useRequestPasswordReset();
  const { state, updateUsername, goToCheckEmail, reset } =
    usePasswordResetFlow();

  // Log dialog mount/unmount for analytics (no state changes, so no effect lint).
  useEffect(() => {
    if (open) {
      logger.info('PasswordResetDialog', 'Mounted');
    }

    return () => {
      if (open) {
        logger.info('PasswordResetDialog', 'Unmounted');
      }
    };
  }, [open]);

  // Reset when the user closes the dialog (Escape/backdrop/✕). Kept in the close
  // handler rather than an effect because it also runs flow/parent side effects
  // (reset(), onError(null)); the react-hooks rules discourage setState in effects.
  const handleOpenChange = (nextOpen: boolean) => {
    if (!nextOpen) {
      onError(null);
      reset();
    }

    onOpenChange(nextOpen);
  };

  const handleUsernameSubmit = async (username: string) => {
    updateUsername(username);

    // Clear any previous errors when user tries again
    onError(null);

    const result = await sendPasswordReset(username);

    if (result.success) {
      goToCheckEmail();
    } else {
      logger.error(
        'PasswordResetDialog',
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
    // Clear any errors - flow completed successfully
    onError(null);
    reset();
    onOpenChange(false);
  };

  const getDialogTitle = () => {
    switch (state) {
      case 'username-input':
        return 'Reset Password';
      case 'check-email':
        return 'Check Your Email';
      default:
        return 'Reset Password';
    }
  };

  const getDialogDescription = () => {
    switch (state) {
      case 'username-input':
        return 'Enter your username to receive a password-reset link';
      case 'check-email':
        return 'We sent you an email with a link to reset your password.';
      default:
        return '';
    }
  };

  const renderCurrentPhase = () => {
    switch (state) {
      case 'username-input':
        return (
          <PasswordResetForm
            onSubmit={handleUsernameSubmit}
            isLoading={isSending}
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

export default PasswordResetDialog;
