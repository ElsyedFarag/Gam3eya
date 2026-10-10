import { Link } from 'react-router-dom';
import { AlertTriangle, ArrowRight, Coins } from 'lucide-react';
import { LegalDocuments } from '../../lib/legalDocuments';
import { isAnalyticsConfigured } from '../../lib/analytics';
import { AnalyticsPreference } from '../../components/settings/AnalyticsPreference';

function Section({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <section className="space-y-2">
      <h2 className="font-display text-lg font-bold text-nile-950 dark:text-sand-50">{title}</h2>
      <div className="space-y-2 text-sm leading-relaxed text-nile-800/90 dark:text-sand-100/90">{children}</div>
    </section>
  );
}

/**
 * Standalone Terms of Service / Privacy Policy page - reachable while
 * logged out (registration links here) or logged in (the terms-gate
 * modal links here, and the footer of settings pages could too).
 *
 * IMPORTANT: the text below is a starting-point template, not vetted
 * legal copy. This is a financial product (a ROSCA/gam3eya app that
 * handles member contributions and payouts), and the actual legal
 * obligations depend on the operating jurisdiction's consumer-protection,
 * payments, and data-protection law - none of which a generic template
 * can substitute for. This must be reviewed and adapted by a qualified
 * lawyer licensed in the relevant jurisdiction before this app is used
 * with real money. See the visible banner below - it's deliberately not
 * hidden in a code comment only, since whoever deploys this needs to see
 * it too, not just whoever reads the source.
 */
export default function TermsPage() {
  return (
    <div className="min-h-screen bg-sand-50 dark:bg-nile-950 pb-16">
      <header className="border-b border-nile-100 dark:border-nile-800 bg-white dark:bg-nile-900">
        <div className="mx-auto flex max-w-3xl items-center gap-2.5 px-4 py-4">
          <Link to="/" className="flex items-center gap-2.5">
            <div className="flex size-8 items-center justify-center rounded-lg bg-gold-600 text-nile-950 dark:text-sand-50">
              <Coins className="size-4" />
            </div>
            <span className="font-display text-lg font-extrabold text-nile-950 dark:text-sand-50">جمعية</span>
          </Link>
        </div>
      </header>

      <main className="mx-auto max-w-3xl space-y-6 px-4 py-8">
        <div>
          <Link to="/" className="mb-4 inline-flex items-center gap-1 text-sm text-nile-700 dark:text-sand-200 hover:text-nile-950 dark:hover:text-sand-50">
            <ArrowRight className="size-4" />
            العودة للرئيسية
          </Link>
          <h1 className="font-display text-2xl font-extrabold text-nile-950 dark:text-sand-50">الشروط والأحكام وسياسة الخصوصية</h1>
          <p className="mt-1 text-sm text-nile-700/60 dark:text-sand-200/60">
            النسخة {LegalDocuments.currentTermsVersion} — آخر تحديث: سبتمبر ٢٠٢٦
          </p>
        </div>

        <div className="flex gap-3 rounded-card border border-warning-100 bg-warning-100/60 p-4 text-sm text-warning-600 dark:border-warning-600/30 dark:bg-warning-600/10 dark:text-warning-100">
          <AlertTriangle className="size-5 shrink-0" />
          <p>
            <strong>تنبيه مهم:</strong> هذا النص نموذج أولي عام، وليس صياغة قانونية معتمدة. بما أن "جمعية" تطبيق
            يتعامل مع أموال حقيقية بين أعضاء (اشتراكات وصرفيات)، يجب مراجعة هذا المستند وتعديله من محامٍ مرخّص
            في بلد التشغيل قبل استخدامه فعليًا مع مستخدمين حقيقيين — الالتزامات القانونية الفعلية (حماية
            المستهلك، تنظيم المدفوعات، حماية البيانات) تختلف حسب البلد ولا يمكن لنموذج عام تغطيتها بدقة.
          </p>
        </div>

        <Section title="١. قبول الشروط">
          <p>
            باستخدامك لتطبيق "جمعية"، أو بإنشائك حسابًا فيه، فإنك توافق على الالتزام بهذه الشروط والأحكام وسياسة
            الخصوصية. إذا كنت لا توافق على أي جزء منها، يرجى عدم استخدام التطبيق.
          </p>
        </Section>

        <Section title="٢. طبيعة الخدمة">
          <p>
            "جمعية" منصة تقنية تساعد مجموعات من الأفراد على تنظيم وتتبّع "جمعية" مالية تقليدية (تجميع دوري
            لاشتراكات الأعضاء وصرفها بالتناوب). التطبيق أداة تنظيمية وتوثيقية فقط، وليس طرفًا في أي اتفاق مالي بين
            الأعضاء، ولا يضمن سداد أي عضو لالتزاماته، ولا يتحمّل أي مسؤولية عن نزاعات مالية بين الأعضاء أنفسهم.
          </p>
        </Section>

        <Section title="٣. الحساب والمسؤولية">
          <ul className="list-inside list-disc space-y-1">
            <li>أنت مسؤول عن دقة البيانات التي تُدخلها وعن سرية بيانات الدخول الخاصة بحسابك.</li>
            <li>يجب إخطارنا فورًا في حال الاشتباه بوصول غير مصرح به لحسابك.</li>
            <li>يحق لإدارة التطبيق تعليق أو إنهاء أي حساب يُستخدم بشكل مخالف لهذه الشروط أو للقانون.</li>
          </ul>
        </Section>

        <Section title="٤. الاشتراكات والصرفيات">
          <p>
            كل جمعية داخل التطبيق يُنشئها ويديرها أعضاؤها بأنفسهم (Owner/Manager). التطبيق يسجّل ويعرض حالة
            الاشتراكات والصرفيات بناءً على ما يُدخله الأعضاء أو مديرو الجمعية، ولا يقوم بتحويل الأموال فعليًا بين
            الأطراف إلا في حال استخدام بوابة دفع إلكترونية مدمجة صراحةً لذلك الغرض.
          </p>
        </Section>

        <Section title="٥. الخصوصية وبيانات المستخدم">
          <p>نجمع البيانات التالية بالحد الأدنى اللازم لتشغيل الخدمة:</p>
          <ul className="list-inside list-disc space-y-1">
            <li>بيانات الحساب: الاسم، البريد الإلكتروني، رقم الهاتف.</li>
            <li>بيانات الاستخدام: سجلات الدخول، الأجهزة، عنوان IP (لأغراض الأمان ومنع الاحتيال).</li>
            <li>بيانات الجمعيات: الاشتراكات، الصرفيات، الرسائل المتعلقة بها.</li>
          </ul>
          {isAnalyticsConfigured() && (
            <>
              <p>
                قياس الاستخدام (اختياري): إذا وافقت، نستخدم Mixpanel لمعرفة الصفحات المستخدمة بشكل مجمّع، بمعرّف عشوائي لا
                يرتبط بحسابك. لا نرسل اسمك أو بريدك أو هاتفك أو أي مبالغ مالية، ولا نرسل الروابط كاملة (فقط شكل المسار
                مثل /groups/:id). يمكنك تغيير اختيارك في أي وقت:
              </p>
              <AnalyticsPreference />
            </>
          )}
          <p>لا تُباع بياناتك لأطراف ثالثة. تُشارَك فقط مع مزوّدي خدمة ضروريين لتشغيل التطبيق (مثل بوابات الدفع وإرسال الرسائل النصية).</p>
        </Section>

        <Section title="٦. حدود المسؤولية">
          <p>
            يُقدَّم التطبيق "كما هو" دون أي ضمانات صريحة أو ضمنية. لا تتحمّل "جمعية" مسؤولية أي خسارة مالية ناتجة
            عن عدم التزام أحد الأعضاء بسداد اشتراكه، أو عن نزاع بين أعضاء الجمعية الواحدة.
          </p>
        </Section>

        <Section title="٧. التعديلات على هذه الشروط">
          <p>
            قد تُحدَّث هذه الشروط من وقت لآخر. عند إجراء تعديل جوهري، سيُطلب منك الموافقة على النسخة الجديدة عند
            تسجيل الدخول التالي قبل الاستمرار في استخدام التطبيق.
          </p>
        </Section>

        <Section title="٨. التواصل">
          <p>لأي استفسار بخصوص هذه الشروط أو سياسة الخصوصية، يمكن التواصل عبر بيانات الدعم المتاحة داخل التطبيق.</p>
        </Section>
      </main>
    </div>
  );
}
