import type { DisplayError } from '@/lib';

/**
 * Signup dialog flow states
 */
type SignupState =
  | 'user-input' // Enter username and email
  | 'check-email'; // Guidance to use the link sent by email

/**
 * Data collected throughout the signup flow
 */
type SignupData = {
  username: string;
  email: string;
};

/**
 * Props for the main signup dialog
 */
type SignupDialogProps = {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onError: (error: DisplayError | null) => void; // null to clear errors
};

export type { DisplayError, SignupData, SignupDialogProps, SignupState };
