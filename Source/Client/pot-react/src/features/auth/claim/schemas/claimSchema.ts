import * as z from 'zod';

const claimSchema = z
  .object({
    password: z
      .string()
      .min(1, 'Password is required')
      .regex(/[A-Z]/, 'Password must contain at least one uppercase letter')
      .regex(/[a-z]/, 'Password must contain at least one lowercase letter')
      .regex(/\d/, 'Password must contain at least one digit')
      .regex(
        /[^a-zA-Z0-9\s]/,
        'Password must contain at least one special character',
      ),
    confirmPassword: z.string().min(1, 'Please confirm your password'),
  })
  .refine(data => data.password === data.confirmPassword, {
    message: 'Passwords do not match',
    path: ['confirmPassword'],
  });

type ClaimFields = z.infer<typeof claimSchema>;

export type { ClaimFields };
export { claimSchema };
