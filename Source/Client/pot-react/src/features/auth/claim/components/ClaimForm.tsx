import { zodResolver } from '@hookform/resolvers/zod';
import { useForm } from 'react-hook-form';

import { Button } from '@/components/ui/button';
import {
  Form,
  FormControl,
  FormField,
  FormItem,
  FormLabel,
  FormMessage,
} from '@/components/ui/form';
import { Input } from '@/components/ui/input';

import type { ClaimFields } from '../schemas/claimSchema';
import { claimSchema } from '../schemas/claimSchema';

type ClaimFormProps = {
  onSubmit: (values: ClaimFields) => Promise<void>;
  isLoading?: boolean;
  submitLabel: string;
  errorMessage?: string;
};

function ClaimForm({
  onSubmit,
  isLoading = false,
  submitLabel,
  errorMessage,
}: ClaimFormProps) {
  const form = useForm<ClaimFields>({
    resolver: zodResolver(claimSchema),
    defaultValues: {
      password: '',
      confirmPassword: '',
    },
    mode: 'onSubmit',
  });

  return (
    <Form {...form}>
      <form
        onSubmit={form.handleSubmit(onSubmit)}
        className="space-y-6"
        noValidate
      >
        <FormField
          control={form.control}
          name="password"
          render={({ field }) => (
            <FormItem className="space-y-1">
              <FormLabel htmlFor="claim-password">New Password</FormLabel>
              <FormControl>
                <Input
                  {...field}
                  id="claim-password"
                  name="claim-password"
                  autoComplete="new-password"
                  type="password"
                  placeholder="Enter your new password"
                  disabled={isLoading}
                />
              </FormControl>
              <FormMessage />
            </FormItem>
          )}
        />
        <FormField
          control={form.control}
          name="confirmPassword"
          render={({ field }) => (
            <FormItem className="space-y-1">
              <FormLabel htmlFor="claim-confirm-password">
                Confirm New Password
              </FormLabel>
              <FormControl>
                <Input
                  {...field}
                  id="claim-confirm-password"
                  name="claim-confirm-password"
                  autoComplete="new-password"
                  type="password"
                  placeholder="Enter your new password again"
                  disabled={isLoading}
                />
              </FormControl>
              <FormMessage />
            </FormItem>
          )}
        />

        <div className="text-xs text-muted-foreground space-y-1 pt-2">
          <p>Password must contain:</p>
          <ul className="list-disc list-inside space-y-0.5 ml-2">
            <li>At least one uppercase letter</li>
            <li>At least one lowercase letter</li>
            <li>At least one digit</li>
            <li>At least one special character</li>
          </ul>
        </div>

        {errorMessage && (
          <div role="alert" className="text-red-600 text-sm">
            {errorMessage}
          </div>
        )}

        <Button type="submit" className="w-full" disabled={isLoading}>
          {isLoading ? 'Setting password...' : submitLabel}
        </Button>
      </form>
    </Form>
  );
}

export default ClaimForm;
