import { Coins, ShieldCheck, TrendingUp, Users } from 'lucide-react';

export function AuthLayout({
  title,
  subtitle,
  children,
}: {
  title: string;
  subtitle: string;
  children: React.ReactNode;
}) {
  return (
    <div className="flex min-h-screen bg-sand-50 dark:bg-nile-950">
      <div className="hidden w-[42%] flex-col justify-between bg-nile-950 p-10 text-white lg:flex pattern-weave">
        <div className="flex items-center gap-2.5">
          <div className="flex size-10 items-center justify-center rounded-xl bg-gold-600 text-nile-950 dark:text-sand-50">
            <Coins className="size-5" />
          </div>
          <span className="font-display text-xl font-extrabold">جمعية</span>
        </div>

        <div>
          <h2 className="font-display text-3xl font-extrabold leading-[1.3]">
            دير جمعياتك المالية
            <br />
            <span className="text-gold-400">بثقة وشفافية كاملة</span>
          </h2>
          <p className="mt-4 max-w-sm text-sm leading-relaxed text-nile-100/70">
            منصة واحدة لإدارة الأعضاء، الأقساط، الدفعات، والتقارير — من غير ما تحتاج ورقة وقلم تاني.
          </p>

          <div className="mt-8 space-y-4">
            {[
              { icon: Users, text: 'إدارة أعضاء الجمعية وترتيب القبض' },
              { icon: TrendingUp, text: 'تتبع الأقساط والدفعات أول بأول' },
              { icon: ShieldCheck, text: 'سجل تدقيق كامل لكل عملية مالية' },
            ].map((f, i) => (
              <div key={i} className="flex items-center gap-3">
                <div className="flex size-9 items-center justify-center rounded-lg bg-white dark:bg-nile-900/10">
                  <f.icon className="size-4 text-gold-400" />
                </div>
                <span className="text-sm text-nile-50/85">{f.text}</span>
              </div>
            ))}
          </div>
        </div>

        <p className="text-xs text-nile-200/40">© 2026 جمعية. جميع الحقوق محفوظة.</p>
      </div>

      <div className="flex flex-1 items-center justify-center px-4 py-10 sm:px-8">
        <div className="w-full max-w-sm">
          <div className="mb-8 flex items-center gap-2.5 lg:hidden">
            <div className="flex size-9 items-center justify-center rounded-xl bg-nile-900 text-gold-400">
              <Coins className="size-4" />
            </div>
            <span className="font-display text-lg font-extrabold text-nile-950 dark:text-sand-50">جمعية</span>
          </div>
          <h1 className="font-display text-2xl font-extrabold text-nile-950 dark:text-sand-50">{title}</h1>
          <p className="mt-1.5 text-sm text-nile-700/60 dark:text-sand-200/60">{subtitle}</p>
          <div className="mt-7">{children}</div>
        </div>
      </div>
    </div>
  );
}
