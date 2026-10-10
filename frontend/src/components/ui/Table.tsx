import { cx } from '../../lib/utils';

export interface Column<T> {
  header: string;
  cell: (row: T) => React.ReactNode;
  className?: string;
  headerClassName?: string;
}

export function Table<T>({
  columns,
  rows,
  keyExtractor,
  onRowClick,
}: {
  columns: Column<T>[];
  rows: T[];
  keyExtractor: (row: T) => string;
  onRowClick?: (row: T) => void;
}) {
  // A wide multi-column table just doesn't fit a phone screen - scrolling
  // it sideways works but doesn't feel "responsive". Below `sm` we render
  // the same rows/columns as stacked cards instead: the first column
  // (normally the row's "identity", e.g. a name) becomes the card title,
  // any trailing columns with no header (normally action buttons) become
  // a footer row of actions, and everything in between becomes a
  // label/value list. The real <table> still renders unchanged from `sm`
  // up, so nothing changes on tablet/desktop.
  const [titleColumn, ...restColumns] = columns;
  const actionColumns = restColumns.filter((col) => !col.header);
  const detailColumns = restColumns.filter((col) => col.header);

  return (
    <>
      <div className="hidden overflow-x-auto sm:block">
        <table className="w-full text-sm">
          <thead>
            <tr className="border-b border-nile-100 bg-sand-50/60 dark:border-nile-800 dark:bg-nile-900/60">
              {columns.map((col, i) => (
                <th
                  key={i}
                  className={cx('px-5 py-3 text-right font-semibold text-nile-700/70 text-xs whitespace-nowrap dark:text-sand-200/70', col.headerClassName)}
                >
                  {col.header}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {rows.map((row) => (
              <tr
                key={keyExtractor(row)}
                onClick={() => onRowClick?.(row)}
                className={cx(
                  'border-b border-nile-50 last:border-0 transition-colors dark:border-nile-800/60',
                  onRowClick && 'cursor-pointer hover:bg-nile-50/60 dark:hover:bg-nile-800/40',
                )}
              >
                {columns.map((col, i) => (
                  <td key={i} className={cx('px-5 py-3.5 align-middle text-nile-900 dark:text-sand-100', col.className)}>
                    {col.cell(row)}
                  </td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <div className="divide-y divide-nile-50 sm:hidden dark:divide-nile-800">
        {rows.map((row) => (
          <div
            key={keyExtractor(row)}
            onClick={() => onRowClick?.(row)}
            className={cx('space-y-2 px-4 py-3.5', onRowClick && 'cursor-pointer active:bg-nile-50/60 dark:active:bg-nile-800/40')}
          >
            {titleColumn && <div className="font-medium text-nile-950 dark:text-sand-50">{titleColumn.cell(row)}</div>}

            {detailColumns.length > 0 && (
              <div className="space-y-1.5">
                {detailColumns.map((col, i) => (
                  <div key={i} className="flex items-start justify-between gap-3 text-sm">
                    <span className="shrink-0 text-xs font-medium text-nile-700/50 dark:text-sand-200/50">{col.header}</span>
                    <span className="text-left text-nile-900 dark:text-sand-100">{col.cell(row)}</span>
                  </div>
                ))}
              </div>
            )}

            {actionColumns.length > 0 && (
              <div
                className="flex flex-wrap gap-2 pt-1"
                // Row actions (buttons/links) shouldn't also trigger the
                // card's own onRowClick navigation behind them.
                onClick={(e) => e.stopPropagation()}
              >
                {actionColumns.map((col, i) => (
                  <div key={i}>{col.cell(row)}</div>
                ))}
              </div>
            )}
          </div>
        ))}
      </div>
    </>
  );
}
