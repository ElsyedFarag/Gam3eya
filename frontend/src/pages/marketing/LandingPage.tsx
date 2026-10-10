import { useState } from "react";
import { Link, Navigate } from "react-router-dom";
import {
  Coins,
  Users2,
  Banknote,
  CreditCard,
  Bell,
  ShieldCheck,
  BarChart3,
  ArrowLeft,
  Menu,
  X,
  CheckCircle2,
  Sparkles,
  Zap,
  Crown,
} from "lucide-react";
import { Button } from "../../components/ui/Button";
import { Card } from "../../components/ui/Card";
import { Spinner, ErrorState } from "../../components/ui/Feedback";
import { usePlans } from "../../hooks/useSubscription";
import { useAuthStore } from "../../store/authStore";
import { formatCurrency, cx } from "../../lib/utils";
import type { BillingCycle, PlanResponse } from "../../lib/types";

const features = [
  {
    icon: Users2,
    title: "إدارة الأعضاء وترتيب القبض",
    desc: "أضف أعضاء جمعيتك، حدد ترتيب القبض، وتابع حالة كل عضو من مكان واحد.",
  },
  {
    icon: Banknote,
    title: "تتبع الأقساط أول بأول",
    desc: "تسجيل تلقائي للأقساط المستحقة والمتأخرة، مع تذكيرات قبل الموعد بوقت كافٍ.",
  },
  {
    icon: CreditCard,
    title: "دفع إلكتروني آمن",
    desc: "خلّي أعضاء جمعيتك يدفعوا اشتراكهم أونلاين بالبطاقة أو المحفظة الإلكترونية مباشرة.",
  },
  {
    icon: Bell,
    title: "إشعارات فورية",
    desc: "تنبيهات عبر التطبيق والواتساب والـ SMS لكل حدث مهم - قسط، دفعة، أو دور قبض.",
  },
  {
    icon: ShieldCheck,
    title: "سجل تدقيق كامل",
    desc: "كل عملية مالية موثّقة ومؤرشفة - شفافية كاملة لك ولكل أعضاء الجمعية.",
  },
  {
    icon: BarChart3,
    title: "تقارير ورؤية واضحة",
    desc: "لوحة تحكم تلخّصلك حالة كل جمعياتك: المحصّل، المتبقي، والمستحق قريبًا.",
  },
];

const steps = [
  {
    title: "أنشئ جمعيتك في دقائق",
    desc: "حدد عدد الأعضاء، قيمة القسط، ومدة الجمعية - والنظام يرتب الباقي.",
  },
  {
    title: "ادعُ الأعضاء برابط واحد",
    desc: "شارك رابط الدعوة، والأعضاء ينضموا ويأكدوا مكانهم في الدور بنفسهم.",
  },
  {
    title: "تابع التحصيل والتوزيع تلقائيًا",
    desc: "النظام يتابع الأقساط ويذكّرك ويذكّر الأعضاء، وانت بس بتراجع وتعتمد.",
  },
];

const faqs = [
  {
    q: "هل بياناتي المالية آمنة؟",
    a: "كل عملية مالية بتتسجل في سجل تدقيق كامل، والدفع الإلكتروني بيمر عبر بوابة دفع معتمدة - إحنا مش بنخزن بيانات بطاقتك أبدًا.",
  },
  {
    q: "هل أقدر أستخدم المنصة مجانًا؟",
    a: "أيوه، الباقة المجانية متاحة لإدارة جمعية واحدة بعدد أعضاء محدود، من غير أي بطاقة ائتمان.",
  },
  {
    q: "إيه اللي بيحصل لو مجدّدتش اشتراكي؟",
    a: "هتفضل تقدر تستخدم باقتك المدفوعة لحد آخر يوم فيها، وبعدها هيرجع حسابك تلقائيًا للباقة المجانية من غير ما تفقد أي بيانات.",
  },
  {
    q: "هل أعضاء الجمعية محتاجين يسجّلوا حساب؟",
    a: "أيوه، كل عضو بيعمل حساب بسيط عشان يقدر يتابع دوره وأقساطه ويدفع أونلاين لو حاب.",
  },
];

const planIcons = [Sparkles, Zap, Crown];

function NavLink({
  href,
  children,
}: {
  href: string;
  children: React.ReactNode;
}) {
  return (
    <a
      href={href}
      className="text-sm font-medium text-nile-800/80 transition-colors hover:text-nile-950 dark:text-sand-100/80 dark:hover:text-sand-50"
    >
      {children}
    </a>
  );
}

function FeatureCard({
  icon: Icon,
  title,
  desc,
}: {
  icon: typeof Users2;
  title: string;
  desc: string;
}) {
  return (
    <Card className="p-5">
      <div className="flex size-11 items-center justify-center rounded-xl bg-nile-50 dark:bg-nile-800 text-nile-800 dark:text-sand-100">
        <Icon className="size-5" />
      </div>
      <h3 className="mt-4 font-display text-base font-bold text-nile-950 dark:text-sand-50">
        {title}
      </h3>
      <p className="mt-1.5 text-sm leading-relaxed text-nile-700/70 dark:text-sand-200/70">{desc}</p>
    </Card>
  );
}

function PricingPlanCard({
  plan,
  billingCycle,
  index,
}: {
  plan: PlanResponse;
  billingCycle: BillingCycle;
  index: number;
}) {
  const Icon = planIcons[index % planIcons.length];
  const price =
    billingCycle === "Monthly" ? plan.monthlyPrice : plan.yearlyPrice;
  const popular = index === 1;

  return (
    <Card
      className={cx(
        "relative flex flex-col p-5",
        popular && "ring-2 ring-nile-800",
      )}
    >
      {popular && (
        <span className="absolute -top-3 right-5 rounded-full bg-nile-900 px-3 py-1 text-xs font-semibold text-white">
          الأكثر اختيارًا
        </span>
      )}

      <div className="flex items-center gap-2.5">
        <div className="flex size-9 items-center justify-center rounded-lg bg-nile-50 dark:bg-nile-800 text-nile-800 dark:text-sand-100">
          <Icon className="size-[18px]" />
        </div>
        <h3 className="font-display text-base font-bold text-nile-950 dark:text-sand-50">
          {plan.name}
        </h3>
      </div>

      {plan.description && (
        <p className="mt-2 text-sm text-nile-700/70 dark:text-sand-200/70">{plan.description}</p>
      )}

      <p className="mt-4">
        <span className="font-display text-3xl font-extrabold text-nile-950 dark:text-sand-50">
          {plan.isDefault ? "مجانية" : formatCurrency(price, plan.currency)}
        </span>
        {!plan.isDefault && (
          <span className="text-sm text-nile-700/60 dark:text-sand-200/60">
            {" "}
            / {billingCycle === "Monthly" ? "شهريًا" : "سنويًا"}
          </span>
        )}
      </p>

      <ul className="mt-5 space-y-2.5 text-sm text-nile-800 dark:text-sand-100">
        <li className="flex items-center gap-2">
          <CheckCircle2 className="size-4 shrink-0 text-success-600" />
          {plan.maxActiveGroups === null
            ? "عدد جمعيات غير محدود"
            : `حتى ${plan.maxActiveGroups} جمعية نشطة`}
        </li>
        <li className="flex items-center gap-2">
          <CheckCircle2 className="size-4 shrink-0 text-success-600" />
          {plan.maxMembersPerGroup === null
            ? "عدد أعضاء غير محدود"
            : `حتى ${plan.maxMembersPerGroup} عضو لكل جمعية`}
        </li>
        {plan.allowOnlinePayments && (
          <li className="flex items-center gap-2">
            <CheckCircle2 className="size-4 shrink-0 text-success-600" />
            الدفع الإلكتروني للأعضاء
          </li>
        )}
        {plan.allowExternalNotifications && (
          <li className="flex items-center gap-2">
            <CheckCircle2 className="size-4 shrink-0 text-success-600" />
            إشعارات SMS / واتساب
          </li>
        )}
      </ul>

      <Link to="/register" className="mt-6">
        <Button
          variant={popular ? "primary" : "outline"}
          size="sm"
          className="w-full"
        >
          ابدأ الآن
        </Button>
      </Link>
    </Card>
  );
}

export default function LandingPage() {
  const isAuthenticated = useAuthStore((s) => s.isAuthenticated);
  const [mobileNavOpen, setMobileNavOpen] = useState(false);
  const [billingCycle, setBillingCycle] = useState<BillingCycle>("Monthly");

  const {
    data: plans,
    isLoading: plansLoading,
    isError: plansError,
  } = usePlans();

  // Logged-in visitors land on their dashboard, not the marketing page.
  if (isAuthenticated) {
    return <Navigate to="/dashboard" replace />;
  }

  return (
    <div className="min-h-screen bg-sand-50 dark:bg-nile-950">
      {/* Header */}
      <header className="sticky top-0 z-30 border-b border-nile-100 dark:border-nile-800 bg-sand-50 dark:bg-nile-950/90 backdrop-blur">
        <div className="mx-auto flex max-w-6xl items-center justify-between px-4 py-3.5 lg:px-8">
          <a href="#top" className="flex items-center gap-2.5">
            <div className="flex size-9 items-center justify-center rounded-xl bg-gold-600 text-nile-950 dark:text-sand-50">
              <Coins className="size-[18px]" />
            </div>
            <span className="font-display text-lg font-extrabold text-nile-950 dark:text-sand-50">
              جمعية
            </span>
          </a>

          <nav className="hidden items-center gap-7 md:flex">
            <NavLink href="#features">المميزات</NavLink>
            <NavLink href="#how-it-works">كيف تعمل</NavLink>
            <NavLink href="#pricing">الأسعار</NavLink>
            <NavLink href="#faq">الأسئلة الشائعة</NavLink>
          </nav>

          <div className="hidden items-center gap-2.5 md:flex">
            <Link to="/login">
              <Button variant="ghost" size="sm">
                تسجيل الدخول
              </Button>
            </Link>
            <Link to="/register">
              <Button variant="gold" size="sm">
                ابدأ مجانًا
              </Button>
            </Link>
          </div>

          <button
            className="rounded-lg p-2 text-nile-800 dark:text-sand-100 md:hidden"
            onClick={() => setMobileNavOpen((v) => !v)}
            aria-label="القائمة"
          >
            {mobileNavOpen ? (
              <X className="size-5" />
            ) : (
              <Menu className="size-5" />
            )}
          </button>
        </div>

        {mobileNavOpen && (
          <div className="border-t border-nile-100 dark:border-nile-800 bg-white dark:bg-nile-900 px-4 py-4 md:hidden">
            <div className="flex flex-col gap-3.5">
              <NavLink href="#features">المميزات</NavLink>
              <NavLink href="#how-it-works">كيف تعمل</NavLink>
              <NavLink href="#pricing">الأسعار</NavLink>
              <NavLink href="#faq">الأسئلة الشائعة</NavLink>
              <div className="mt-2 flex items-center gap-2.5 border-t border-nile-100 dark:border-nile-800 pt-4">
                <Link to="/login" className="flex-1">
                  <Button variant="outline" size="sm" className="w-full">
                    تسجيل الدخول
                  </Button>
                </Link>
                <Link to="/register" className="flex-1">
                  <Button variant="gold" size="sm" className="w-full">
                    ابدأ مجانًا
                  </Button>
                </Link>
              </div>
            </div>
          </div>
        )}
      </header>

      {/* Hero */}
      <section id="top" className="pattern-weave bg-nile-950 text-white">
        <div className="mx-auto max-w-6xl px-4 py-16 text-center lg:px-8 lg:py-24">
          <span className="inline-flex items-center gap-1.5 rounded-full bg-white dark:bg-nile-900/10 px-3.5 py-1.5 text-xs font-semibold text-gold-400">
            منصة إدارة الجمعيات المالية
          </span>

          <h1 className="mx-auto mt-6 max-w-2xl font-display text-3xl font-extrabold leading-[1.3] sm:text-4xl lg:text-5xl">
            دير جمعياتك المالية <br />
            <span className="text-gold-400">بثقة وشفافية كاملة</span>
          </h1>

          <p className="mx-auto mt-5 max-w-xl text-base leading-relaxed text-nile-100/70">
            منصة واحدة لإدارة الأعضاء، تحصيل الأقساط، الدفع الإلكتروني،
            والتقارير - من غير ما تحتاج ورقة وقلم تاني.
          </p>

          <div className="mt-8 flex flex-col items-center justify-center gap-3 sm:flex-row">
            <Link to="/register">
              <Button
                variant="gold"
                size="lg"
                icon={<ArrowLeft className="size-4" />}
              >
                ابدأ مجانًا الآن
              </Button>
            </Link>
            <a href="#how-it-works">
              <Button
                variant="outline"
                size="lg"
                className="!border-white/20 !bg-transparent !text-white hover:!bg-white hover:!text-nile-950"
              >
                شاهد كيف تعمل
              </Button>
            </a>
          </div>

          <p className="mt-5 text-xs text-nile-200/50">
            مجانية للتجربة • بدون بطاقة ائتمان • إلغاء في أي وقت
          </p>
        </div>
      </section>

      {/* Features */}
      <section
        id="features"
        className="mx-auto max-w-6xl px-4 py-16 lg:px-8 lg:py-24"
      >
        <div className="mx-auto max-w-xl text-center">
          <span className="text-sm font-semibold text-nile-600">المميزات</span>
          <h2 className="mt-2 font-display text-2xl font-extrabold text-nile-950 dark:text-sand-50 sm:text-3xl">
            كل اللي محتاجه لإدارة جمعياتك في مكان واحد
          </h2>
        </div>

        <div className="mt-10 grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          {features.map((f) => (
            <FeatureCard key={f.title} {...f} />
          ))}
        </div>
      </section>

      {/* How it works */}
      <section id="how-it-works" className="bg-sand-100/60 dark:bg-nile-900/40">
        <div className="mx-auto max-w-6xl px-4 py-16 lg:px-8 lg:py-24">
          <div className="mx-auto max-w-xl text-center">
            <span className="text-sm font-semibold text-nile-600">
              كيف تعمل
            </span>
            <h2 className="mt-2 font-display text-2xl font-extrabold text-nile-950 dark:text-sand-50 sm:text-3xl">
              تبدأ في 3 خطوات بسيطة
            </h2>
          </div>

          <div className="mt-10 grid gap-6 sm:grid-cols-3">
            {steps.map((s, i) => (
              <div key={s.title} className="relative text-center">
                <div className="mx-auto flex size-11 items-center justify-center rounded-full bg-nile-900 font-display text-lg font-bold text-gold-400">
                  {i + 1}
                </div>
                <h3 className="mt-4 font-display text-base font-bold text-nile-950 dark:text-sand-50">
                  {s.title}
                </h3>
                <p className="mt-1.5 text-sm leading-relaxed text-nile-700/70 dark:text-sand-200/70">
                  {s.desc}
                </p>
              </div>
            ))}
          </div>
        </div>
      </section>

      {/* Pricing */}
      <section
        id="pricing"
        className="mx-auto max-w-6xl px-4 py-16 lg:px-8 lg:py-24"
      >
        <div className="mx-auto max-w-xl text-center">
          <span className="text-sm font-semibold text-nile-600">الأسعار</span>
          <h2 className="mt-2 font-display text-2xl font-extrabold text-nile-950 dark:text-sand-50 sm:text-3xl">
            باقة تناسب حجم جمعياتك
          </h2>
          <p className="mt-2 text-sm text-nile-700/70 dark:text-sand-200/70">
            ابدأ مجانًا، ورقّي باقتك وقت ما تحتاج.
          </p>
        </div>

        <div className="mt-7 flex justify-center">
          <div className="inline-flex rounded-xl border border-nile-200 dark:border-nile-700 bg-white dark:bg-nile-900 p-1">
            {(["Monthly", "Yearly"] as const).map((cycle) => (
              <button
                key={cycle}
                onClick={() => setBillingCycle(cycle)}
                className={cx(
                  "rounded-lg px-4 py-1.5 text-sm font-medium transition-colors",
                  billingCycle === cycle
                    ? "bg-nile-900 text-white"
                    : "text-nile-700 dark:text-sand-200 hover:bg-nile-50 dark:hover:bg-nile-800",
                )}
              >
                {cycle === "Monthly" ? "شهري" : "سنوي (وفّر أكتر)"}
              </button>
            ))}
          </div>
        </div>

        <div className="mt-8">
          {plansLoading ? (
            <Card>
              <Spinner label="جاري تحميل الباقات..." />
            </Card>
          ) : plansError || !plans ? (
            <Card>
              <ErrorState message="تعذّر تحميل الباقات الآن. حاول تحديث الصفحة." />
            </Card>
          ) : (
            <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
              {plans.map((plan, index) => (
                <PricingPlanCard
                  key={plan.id}
                  plan={plan}
                  billingCycle={billingCycle}
                  index={index}
                />
              ))}
            </div>
          )}
        </div>
      </section>

      {/* FAQ */}
      <section id="faq" className="bg-sand-100/60 dark:bg-nile-900/40">
        <div className="mx-auto max-w-3xl px-4 py-16 lg:px-8 lg:py-24">
          <div className="text-center">
            <span className="text-sm font-semibold text-nile-600">
              الأسئلة الشائعة
            </span>
            <h2 className="mt-2 font-display text-2xl font-extrabold text-nile-950 dark:text-sand-50 sm:text-3xl">
              عندك سؤال؟
            </h2>
          </div>

          <div className="mt-8 space-y-3">
            {faqs.map((item) => (
              <details
                key={item.q}
                className="group rounded-xl border border-nile-100 dark:border-nile-800 bg-white dark:bg-nile-900 px-5 py-4"
              >
                <summary className="flex cursor-pointer list-none items-center justify-between gap-3 font-display text-sm font-bold text-nile-950 dark:text-sand-50 marker:content-none">
                  {item.q}
                  <span className="shrink-0 text-nile-400 transition-transform group-open:rotate-45">
                    <svg viewBox="0 0 24 24" fill="none" className="size-4">
                      <path
                        d="M12 5v14M5 12h14"
                        stroke="currentColor"
                        strokeWidth="2"
                        strokeLinecap="round"
                      />
                    </svg>
                  </span>
                </summary>
                <p className="mt-2.5 text-sm leading-relaxed text-nile-700/70 dark:text-sand-200/70">
                  {item.a}
                </p>
              </details>
            ))}
          </div>
        </div>
      </section>

      {/* Final CTA */}
      <section className="pattern-weave bg-nile-950 text-white">
        <div className="mx-auto max-w-3xl px-4 py-16 text-center lg:px-8">
          <h2 className="font-display text-2xl font-extrabold sm:text-3xl">
            جاهز تنظّم جمعيتك المالية؟
          </h2>
          <p className="mt-3 text-sm text-nile-100/70">
            ابدأ مجانًا دلوقتي - من غير بطاقة ائتمان، ومن غير أي التزام.
          </p>
          <Link to="/register" className="mt-6 inline-block">
            <Button
              variant="gold"
              size="lg"
              icon={<ArrowLeft className="size-4" />}
            >
              ابدأ مجانًا الآن
            </Button>
          </Link>
        </div>
      </section>

      {/* Footer */}
      <footer className="border-t border-nile-100 dark:border-nile-800 bg-sand-50 dark:bg-nile-950">
        <div className="mx-auto max-w-6xl px-4 py-10 lg:px-8">
          <div className="flex flex-col items-center justify-between gap-6 sm:flex-row">
            <div className="flex items-center gap-2.5">
              <div className="flex size-8 items-center justify-center rounded-lg bg-nile-900 text-gold-400">
                <Coins className="size-4" />
              </div>
              <span className="font-display text-base font-extrabold text-nile-950 dark:text-sand-50">
                جمعية
              </span>
            </div>

            <div className="flex items-center gap-6 text-sm text-nile-700/70 dark:text-sand-200/70">
              <NavLink href="#features">المميزات</NavLink>
              <NavLink href="#pricing">الأسعار</NavLink>
              <Link to="/terms" className="hover:text-nile-950 dark:hover:text-sand-50">
                الشروط والأحكام
              </Link>
              <Link to="/status" className="hover:text-nile-950 dark:hover:text-sand-50">
                حالة الخدمة
              </Link>
            </div>
          </div>

          <p className="mt-6 text-center text-xs text-nile-700/50 dark:text-sand-200/50 sm:text-right">
            © {new Date().getFullYear()} جمعية. جميع الحقوق محفوظة.
          </p>
        </div>
      </footer>
    </div>
  );
}
