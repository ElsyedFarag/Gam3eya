import PhoneInputBase, { type Value } from 'react-phone-number-input';
import ar from 'react-phone-number-input/locale/ar.json';
import 'react-phone-number-input/style.css';
import './phone-input.css';

interface PhoneInputProps {
  label?: string;
  required?: boolean;
  error?: string;
  hint?: string;
  /** الرقم الكامل مع كود الدولة، مثال: +201012345678 */
  value: string;
  onChange: (fullNumber: string) => void;
  disabled?: boolean;
  /** autocomplete للمتصفح، الافتراضي "tel" */
  autoComplete?: string;
  autoFocus?: boolean;
  name?: string;
}

export function PhoneInput({
  label,
  required,
  error,
  hint,
  value,
  onChange,
  disabled,
  autoComplete = 'tel',
  autoFocus,
  name,
}: PhoneInputProps) {
  return (
    <label className="block">
      {label && (
        <span className="mb-1.5 block text-sm font-medium text-nile-900 dark:text-sand-100">
          {label}
          {required && <span className="text-danger-600 mr-1">*</span>}
        </span>
      )}
      <div dir="ltr" className={error ? 'gam3eya-phone-input has-error' : 'gam3eya-phone-input'}>
        <PhoneInputBase
          international
          defaultCountry="EG"
          labels={ar}
          countryCallingCodeEditable={false}
          disabled={disabled}
          autoComplete={autoComplete}
          autoFocus={autoFocus}
          name={name}
          inputMode="tel"
          placeholder="1012345678"
          value={(value || undefined) as Value | undefined}
          onChange={(next) => onChange(next ?? '')}
        />
      </div>
      {error ? (
        <span className="mt-1 block text-xs font-medium text-danger-600">{error}</span>
      ) : hint ? (
        <span className="mt-1 block text-xs text-nile-700/60 dark:text-sand-200/60">{hint}</span>
      ) : null}
    </label>
  );
}
