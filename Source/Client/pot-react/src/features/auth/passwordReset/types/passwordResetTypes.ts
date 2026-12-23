import type { DisplayError } from '@/lib';

/**
 * Password reset dialog flow states
 */
type PasswordResetState =
  | 'username-input' // Enter username
  | 'check-email'; // Guidance to use the link sent by email

/**
 * Data collected throughout the password reset flow
 */
type PasswordResetData = {
  username: string;
};

/**
 * Props for the main password reset dialog
 */
type PasswordResetDialogProps = {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onError: (error: DisplayError | null) => void; // null to clear errors
};

export type {
  DisplayError,
  PasswordResetData,
  PasswordResetDialogProps,
  PasswordResetState,
};
