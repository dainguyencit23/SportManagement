import { useState, type FormEvent } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { usersApi, authApi } from '../../api/endpoints';
import type { RegisterRole } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { savePendingOwner } from '../../auth/pendingOwner';
import AuthShell from '../../components/AuthShell';
import { FormAlert, TextField, passwordProblem, primaryButton } from '../../components/Form';
import Icon from '../../components/Icon';
import { useAvailability } from '../../lib/useAvailability';

const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

const ROLES: { value: RegisterRole; title: string; description: string; icon: string }[] = [
  { value: 'Player', title: 'Player', description: 'Book fields right away', icon: 'directions_run' },
  { value: 'Owner', title: 'Owner', description: 'Requires Admin approval', icon: 'stadium' },
];

/** Stitch screen "sign_up". */
export default function SignUpPage() {
  const { signIn } = useAuth();
  const navigate = useNavigate();
  const [role, setRole] = useState<RegisterRole>('Player');
  const [name, setName] = useState('');
  const [email, setEmail] = useState('');
  const [phone, setPhone] = useState('');
  const [password, setPassword] = useState('');
  const [confirm, setConfirm] = useState('');
  const [touched, setTouched] = useState<Record<string, boolean>>({});
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const trimmedEmail = email.trim();
  const trimmedPhone = phone.replace(/\s+/g, '');
  const emailValid = EMAIL_PATTERN.test(trimmedEmail);
  const emailCheck = useAvailability(trimmedEmail, emailValid, (value, signal) =>
    usersApi.emailAvailable(value, signal).then((r) => r.available),
  );
  const phoneCheck = useAvailability(trimmedPhone, trimmedPhone.length >= 9, (value, signal) =>
    usersApi.phoneAvailable(value, signal).then((r) => r.available),
  );

  const nameError = touched.name && !name.trim() ? 'Enter your full name.' : null;
  const emailError =
    touched.email && trimmedEmail && !emailValid
      ? 'Enter a valid email address.'
      : emailCheck.state === 'taken'
        ? 'This email is already registered'
        : emailCheck.state === 'invalid'
          ? emailCheck.message
          : null;
  const phoneError =
    phoneCheck.state === 'taken'
      ? 'This phone number is already registered'
      : phoneCheck.state === 'invalid'
        ? phoneCheck.message
        : touched.phone && trimmedPhone && trimmedPhone.length < 9
          ? 'Enter a valid phone number.'
          : null;
  const passwordError = touched.password && password ? passwordProblem(password) : null;
  const confirmError = touched.confirm && confirm && confirm !== password ? 'Passwords do not match.' : null;

  const canSubmit =
    !busy &&
    name.trim() !== '' &&
    emailValid &&
    emailCheck.state !== 'taken' &&
    phoneCheck.state !== 'taken' &&
    phoneCheck.state !== 'invalid' &&
    passwordProblem(password) === null &&
    confirm === password;

  const touch = (field: string) => () => setTouched((t) => ({ ...t, [field]: true }));

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setTouched({ name: true, email: true, phone: true, password: true, confirm: true });
    if (!canSubmit) return;
    setBusy(true);
    setError(null);
    try {
      const account = await authApi.register({
        name: name.trim(),
        email: trimmedEmail,
        phoneNumber: trimmedPhone || undefined,
        password,
        confirmPassword: confirm,
        role,
      });
      if (account.status === 'Pending') {
        savePendingOwner({ name: account.name, email: account.email, submittedAt: new Date().toISOString() });
        navigate('/awaiting-approval', { replace: true });
        return;
      }
      await signIn(trimmedEmail, password);
      navigate('/', { replace: true });
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }

  return (
    <AuthShell
      title="Create your account"
      subtitle="Join SportManagement as a Player or Sports Center Owner."
      footer={
        <>
          Already have an account?{' '}
          <Link to="/sign-in" className="font-label text-label-lg text-light-primary hover:underline">
            Sign in
          </Link>
        </>
      }
    >
      <fieldset className="flex flex-col gap-gutter-sm">
        <legend className="font-label text-label-md text-light-on-surface mb-1">Select your role</legend>
        <div className="grid grid-cols-1 gap-gutter-sm">
          {ROLES.map((option) => {
            const active = role === option.value;
            return (
              <button
                key={option.value}
                type="button"
                aria-pressed={active}
                onClick={() => setRole(option.value)}
                className={`text-left rounded-md p-gutter-md flex items-center gap-gutter-md transition-colors duration-state-change ${
                  active
                    ? 'border-2 border-light-primary bg-light-primary-container'
                    : 'border border-light-outline-variant bg-light-surface-container-lowest hover:border-light-primary'
                }`}
              >
                <span
                  className={`inline-flex items-center justify-center w-10 h-10 rounded shrink-0 ${
                    active ? 'bg-light-primary text-light-on-primary' : 'bg-light-surface-container-low text-light-on-surface'
                  }`}
                >
                  <Icon name={option.icon} className="text-title-lg" />
                </span>
                <div className="flex-1 min-w-0">
                  <div className={`font-title text-title-md ${active ? 'text-light-on-primary-container' : 'text-light-on-surface'}`}>{option.title}</div>
                  <div className={`font-body text-body-sm ${active ? 'text-light-on-primary-container' : 'text-light-on-surface-variant'}`}>
                    {option.description}
                  </div>
                </div>
                <Icon
                  name={active ? 'check_circle' : 'radio_button_unchecked'}
                  filled={active}
                  className={`text-title-lg ${active ? 'text-light-primary' : 'text-light-outline-variant'}`}
                />
              </button>
            );
          })}
        </div>
      </fieldset>

      <form onSubmit={handleSubmit} className="flex flex-col gap-gutter-md" noValidate>
        {error && <FormAlert>{error}</FormAlert>}
        <TextField
          label="Full name"
          autoComplete="name"
          placeholder="Enter your full name"
          maxLength={255}
          required
          value={name}
          onChange={(e) => setName(e.target.value)}
          onBlur={touch('name')}
          error={nameError}
        />
        <TextField
          label="Email"
          type="email"
          autoComplete="email"
          placeholder="you@example.com"
          required
          value={email}
          onChange={(e) => setEmail(e.target.value)}
          onBlur={touch('email')}
          error={emailError}
          ok={emailCheck.state === 'available' ? 'Email is available' : null}
          hint={emailCheck.state === 'checking' ? 'Checking…' : null}
        />
        <TextField
          label="Phone number (optional)"
          type="tel"
          inputMode="numeric"
          autoComplete="tel"
          placeholder="09xx xxx xxx"
          className="tabular-nums"
          value={phone}
          onChange={(e) => setPhone(e.target.value)}
          onBlur={touch('phone')}
          error={phoneError}
          ok={phoneCheck.state === 'available' ? 'Phone number is available' : null}
          hint={phoneCheck.state === 'checking' ? 'Checking…' : null}
        />
        <TextField
          label="Password"
          type="password"
          autoComplete="new-password"
          placeholder="Create a password"
          required
          value={password}
          onChange={(e) => setPassword(e.target.value)}
          onBlur={touch('password')}
          error={passwordError}
          hint="At least 8 characters, with a letter and a digit."
        />
        <TextField
          label="Confirm password"
          type="password"
          autoComplete="new-password"
          placeholder="Re-enter your password"
          required
          value={confirm}
          onChange={(e) => setConfirm(e.target.value)}
          onBlur={touch('confirm')}
          error={confirmError}
        />
        <button type="submit" disabled={!canSubmit} className={`w-full mt-1 ${primaryButton}`}>
          {busy ? 'Creating account…' : 'Create account'}
        </button>
      </form>
    </AuthShell>
  );
}
