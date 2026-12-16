import type { ReactNode } from 'react';
import { useForm } from 'react-hook-form';
import { Button } from '@/shared/ui/Button';
import { Card } from '@/shared/ui/Card';
import { ErrorState } from '@/shared/ui/ErrorState';
import { Input } from '@/shared/ui/Input';
import { Spinner } from '@/shared/ui/Spinner';
import { useCreateEvent } from '../hooks/useCreateEvent';
import { MACHINE_IDS, SEVERITIES, type Severity } from '../types';

type CreateEventFormValues = {
  machineId: string;
  severity: Severity;
  code: string;
  message: string;
};

const selectClass = 'h-11 rounded-lg border border-border bg-bg px-3 text-[15px] text-text';

function Field({ label, error, children }: { label: string; error?: string; children: ReactNode }) {
  return (
    <label className="flex min-w-0 flex-col gap-1 text-sm text-muted">
      {label}
      {children}
      {error && <span className="text-danger">{error}</span>}
    </label>
  );
}

type CreateEventFormProps = {
  onClose: () => void;
};

export function CreateEventForm({ onClose }: CreateEventFormProps) {
  const createEvent = useCreateEvent();
  const {
    register,
    handleSubmit,
    reset,
    formState: { errors },
  } = useForm<CreateEventFormValues>({
    defaultValues: { machineId: MACHINE_IDS[0], severity: 'INFO', code: '', message: '' },
  });

  const onSubmit = handleSubmit((values) => {
    createEvent.mutate(
      {
        ...values,
        code: values.code.trim(),
        message: values.message.trim(),
        timestamp: new Date().toISOString(),
      },
      {
        onSuccess: () => {
          reset();
          onClose();
        },
      },
    );
  });

  const notBlank = (value: string) => value.trim() !== '' || 'Required';

  return (
    <Card>
      <form aria-label="New event" noValidate onSubmit={onSubmit} className="flex flex-col gap-4">
        <div className="grid gap-4 sm:grid-cols-2">
          <Field label="Machine" error={errors.machineId?.message}>
            <select className={selectClass} {...register('machineId', { required: 'Required' })}>
              {MACHINE_IDS.map((machine) => (
                <option key={machine} value={machine}>
                  {machine}
                </option>
              ))}
            </select>
          </Field>
          <Field label="Level" error={errors.severity?.message}>
            <select className={selectClass} {...register('severity', { required: 'Required' })}>
              {SEVERITIES.map((severity) => (
                <option key={severity} value={severity}>
                  {severity}
                </option>
              ))}
            </select>
          </Field>
          <Field label="Code" error={errors.code?.message}>
            <Input
              placeholder="e.g. TEMP_HIGH"
              aria-invalid={errors.code ? true : undefined}
              {...register('code', {
                validate: notBlank,
                maxLength: { value: 100, message: 'At most 100 characters' },
              })}
            />
          </Field>
          <Field label="Message" error={errors.message?.message}>
            <Input
              placeholder="What happened?"
              aria-invalid={errors.message ? true : undefined}
              {...register('message', {
                validate: notBlank,
                maxLength: { value: 500, message: 'At most 500 characters' },
              })}
            />
          </Field>
        </div>
        {createEvent.error && <ErrorState error={createEvent.error} />}
        <div className="flex flex-wrap gap-2">
          <Button type="submit" variant="primary" disabled={createEvent.isPending}>
            {createEvent.isPending && (
              <Spinner role="presentation" aria-hidden="true" className="text-current" />
            )}
            {createEvent.isPending ? 'Saving...' : 'Create event'}
          </Button>
          <Button onClick={onClose} disabled={createEvent.isPending}>
            Cancel
          </Button>
        </div>
      </form>
    </Card>
  );
}
