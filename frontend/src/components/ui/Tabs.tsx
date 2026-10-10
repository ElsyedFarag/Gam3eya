import { cx } from '../../lib/utils';

export interface TabItem {
  key: string;
  label: string;
  icon?: React.ReactNode;
  count?: number;
}

export function Tabs({
  items,
  active,
  onChange,
}: {
  items: TabItem[];
  active: string;
  onChange: (key: string) => void;
}) {
  return (
    <div className="flex items-center gap-1 overflow-x-auto border-b border-nile-100 px-2 dark:border-nile-800">
      {items.map((item) => {
        const isActive = item.key === active;
        return (
          <button
            key={item.key}
            onClick={() => onChange(item.key)}
            className={cx(
              'relative flex items-center gap-2 whitespace-nowrap px-4 py-3 text-sm font-medium transition-colors',
              isActive ? 'text-nile-900 dark:text-sand-50' : 'text-nile-700/55 hover:text-nile-800 dark:text-sand-200/55 dark:hover:text-sand-50',
            )}
          >
            {item.icon}
            {item.label}
            {typeof item.count === 'number' && (
              <span
                className={cx(
                  'rounded-full px-1.5 py-0.5 text-xs font-semibold',
                  isActive ? 'bg-nile-800 text-white' : 'bg-nile-100 text-nile-700 dark:bg-nile-800 dark:text-sand-200',
                )}
              >
                {item.count}
              </span>
            )}
            {isActive && <span className="absolute inset-x-3 -bottom-px h-0.5 rounded-full bg-gold-600" />}
          </button>
        );
      })}
    </div>
  );
}
