import { useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import toast from 'react-hot-toast';
import { CheckCircle2, Download, FileSpreadsheet, Upload, XCircle, AlertTriangle } from 'lucide-react';
import { Badge, Card, CardHeader } from '../../components/ui/Card';
import { Button } from '../../components/ui/Button';
import { Table, type Column } from '../../components/ui/Table';
import {
  downloadGroupImportTemplate,
  useGroupImportCommit,
  useGroupImportPreview,
} from '../../hooks/useGroupImport';
import { getErrorMessage } from '../../lib/api';
import { formatCurrency, formatDate } from '../../lib/utils';
import type { GroupImportPreview, GroupImportResult, ImportMemberRowResult } from '../../lib/types';

const MAX_BYTES = 1024 * 1024;

const rowTone = { ok: 'success', warning: 'warning', error: 'danger' } as const;
const rowLabel = { ok: 'سليم', warning: 'تنبيه', error: 'خطأ' } as const;

export default function AdminGroupImportPage() {
  const inputRef = useRef<HTMLInputElement>(null);
  const [file, setFile] = useState<File | null>(null);
  const [preview, setPreview] = useState<GroupImportPreview | null>(null);
  const [result, setResult] = useState<GroupImportResult | null>(null);
  const [fileError, setFileError] = useState<string | null>(null);

  const previewMutation = useGroupImportPreview();
  const commitMutation = useGroupImportCommit();

  function reset() {
    setFile(null);
    setPreview(null);
    setResult(null);
    setFileError(null);
    if (inputRef.current) inputRef.current.value = '';
  }

  function handlePick(e: React.ChangeEvent<HTMLInputElement>) {
    const picked = e.target.files?.[0] ?? null;
    setPreview(null);
    setResult(null);
    setFileError(null);

    if (!picked) {
      setFile(null);
      return;
    }
    if (!picked.name.toLowerCase().endsWith('.xlsx')) {
      setFile(null);
      setFileError('الملف لازم يكون بصيغة .xlsx (Excel). حمّل القالب واستخدمه.');
      return;
    }
    if (picked.size > MAX_BYTES) {
      setFile(null);
      setFileError('حجم الملف أكبر من 1 ميجا.');
      return;
    }

    setFile(picked);
    previewMutation.mutate(picked, {
      onSuccess: setPreview,
      onError: (err) => toast.error(getErrorMessage(err)),
    });
  }

  function handleCommit() {
    if (!file) return;
    commitMutation.mutate(file, {
      onSuccess: (r) => {
        setResult(r);
        setPreview(null);
        toast.success(`تم إنشاء "${r.groupName}" وإرسال ${r.invited} دعوة`);
      },
      // Most likely something changed since the preview (an account got
      // deactivated, a duplicate appeared) - show why and re-run the preview.
      onError: (err) => {
        toast.error(getErrorMessage(err));
        previewMutation.mutate(file, { onSuccess: setPreview });
      },
    });
  }

  async function handleTemplate() {
    try {
      await downloadGroupImportTemplate();
    } catch (err) {
      toast.error(getErrorMessage(err));
    }
  }

  const columns: Column<ImportMemberRowResult>[] = [
    { header: 'الصف', cell: (r) => <span dir="ltr">{r.row}</span> },
    { header: 'الإيميل', cell: (r) => <span dir="ltr">{r.email}</span> },
    { header: 'الاسم', cell: (r) => r.fullName ?? '—' },
    { header: 'الحالة', cell: (r) => <Badge tone={rowTone[r.status]}>{rowLabel[r.status]}</Badge> },
    { header: 'ملاحظة', cell: (r) => r.message ?? '' },
  ];

  const g = preview?.group;

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="font-display text-xl font-extrabold text-nile-950 dark:text-sand-50">استيراد جمعية من Excel</h2>
          <p className="mt-1 text-sm text-nile-700/60 dark:text-sand-200/60">
            أنشئ جمعية وادعُ أعضاءها دفعة واحدة. كل عضو بيوصله دعوة ويوافق عليها بنفسه، والجمعية بتتعمل كمسودة.
          </p>
        </div>
        <Button variant="outline" onClick={handleTemplate} icon={<Download className="size-4" />}>
          تحميل القالب
        </Button>
      </div>

      {result ? (
        <Card className="space-y-3 p-5">
          <div className="flex items-center gap-2 text-success-700">
            <CheckCircle2 className="size-6" />
            <p className="text-lg font-bold">تم إنشاء الجمعية</p>
          </div>
          <p className="text-sm">
            «{result.groupName}» — تم إرسال {result.invited} دعوة. الجمعية الآن في حالة مسودة.
          </p>
          <div className="flex gap-2">
            <Link to={`/groups/${result.groupId}`}>
              <Button>فتح الجمعية</Button>
            </Link>
            <Button variant="outline" onClick={reset}>
              استيراد ملف آخر
            </Button>
          </div>
        </Card>
      ) : (
        <>
          <Card className="p-5">
            <label className="flex cursor-pointer flex-col items-center gap-2 rounded-xl border-2 border-dashed border-nile-200 p-8 text-center hover:border-nile-400 dark:border-nile-700">
              <FileSpreadsheet className="size-8 text-nile-500" />
              <span className="text-sm font-semibold">
                {file ? file.name : 'اضغط لاختيار ملف Excel (.xlsx)'}
              </span>
              <span className="text-xs text-nile-700/60 dark:text-sand-200/60">حتى 1 ميجا · 200 عضو</span>
              <input ref={inputRef} type="file" accept=".xlsx" className="sr-only" onChange={handlePick} />
              <span className="mt-1 inline-flex items-center gap-1 rounded-lg bg-nile-50 px-3 py-1.5 text-xs font-medium dark:bg-nile-800">
                <Upload className="size-3.5" /> اختيار ملف
              </span>
            </label>
            {fileError && <p className="mt-3 text-sm font-semibold text-danger-600">{fileError}</p>}
            {previewMutation.isPending && <p className="mt-3 text-sm">جاري فحص الملف...</p>}
          </Card>

          {preview && (
            <>
              {preview.errors.length > 0 && (
                <Card className="space-y-2 border-danger-200 bg-danger-50 p-4 text-danger-700">
                  <p className="flex items-center gap-2 font-bold">
                    <XCircle className="size-5" /> لازم تصلّح الآتي قبل الإنشاء
                  </p>
                  <ul className="list-disc space-y-1 pr-5 text-sm">
                    {preview.errors.map((e) => (
                      <li key={e}>{e}</li>
                    ))}
                  </ul>
                </Card>
              )}

              {g && (
                <Card>
                  <CardHeader title={g.name} subtitle="بيانات الجمعية كما ستُنشأ" />
                  <dl className="grid grid-cols-2 gap-3 p-4 text-sm sm:grid-cols-4">
                    <div>
                      <dt className="text-xs text-nile-700/70 dark:text-sand-200/70">المساهمة</dt>
                      <dd className="font-semibold">{formatCurrency(g.contributionAmount, g.currency)}</dd>
                    </div>
                    <div>
                      <dt className="text-xs text-nile-700/70 dark:text-sand-200/70">التكرار</dt>
                      <dd className="font-semibold">{g.frequency}</dd>
                    </div>
                    <div>
                      <dt className="text-xs text-nile-700/70 dark:text-sand-200/70">البداية</dt>
                      <dd className="font-semibold">{formatDate(g.startDate)}</dd>
                    </div>
                    <div>
                      <dt className="text-xs text-nile-700/70 dark:text-sand-200/70">المالك</dt>
                      <dd className="font-semibold">{g.ownerName}</dd>
                      <dd className="text-xs" dir="ltr">
                        {g.ownerEmail}
                      </dd>
                    </div>
                  </dl>
                </Card>
              )}

              {preview.members.length > 0 && (
                <Card>
                  <CardHeader title="الأعضاء" subtitle={`${preview.inviteCount} دعوة سيتم إرسالها`} />
                  <Table columns={columns} rows={preview.members} keyExtractor={(r) => String(r.row)} />
                </Card>
              )}

              {preview.canCommit ? (
                <div className="flex flex-wrap items-center gap-3">
                  <Button loading={commitMutation.isPending} onClick={handleCommit} icon={<CheckCircle2 className="size-4" />}>
                    إنشاء الجمعية وإرسال {preview.inviteCount} دعوة
                  </Button>
                  <Button variant="ghost" onClick={reset}>
                    إلغاء
                  </Button>
                </div>
              ) : (
                <p className="flex items-center gap-2 text-sm text-warning-700">
                  <AlertTriangle className="size-4" /> صحّح الملف وارفعه مرة أخرى - لن يتم إنشاء أي شيء قبل أن يكون سليمًا بالكامل.
                </p>
              )}
            </>
          )}
        </>
      )}
    </div>
  );
}
