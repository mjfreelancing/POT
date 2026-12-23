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
 * Props for the password reset panel shown in place of the login card
 */
type PasswordResetPanelProps = {
  onBack: () => void;
  onError: (error: DisplayError | null) => void; // null to clear errors
};

export type {
  DisplayError,
  PasswordResetData,
  PasswordResetPanelProps,
  PasswordResetState,
};
